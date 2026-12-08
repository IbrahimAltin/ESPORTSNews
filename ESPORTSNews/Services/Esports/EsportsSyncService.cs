using ESPORTSNews.Data;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Services.Esports.Providers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ESPORTSNews.Services.Esports
{
    public class EsportsSyncOptions
    {
        public const string SectionName = "EsportsSync";

        public bool Enabled { get; set; } = true;

        /// <summary>Canlı/yaklaşan/biten maçların kaç dakikada bir çekileceği.</summary>
        public int MatchIntervalMinutes { get; set; } = 5;

        /// <summary>Takım kadrolarının (oyuncu/koç) kaç saatte bir yenileneceği.</summary>
        public int RosterRefreshHours { get; set; } = 12;
    }

    /// <summary>
    /// Sağlayıcıdan gelen veriyi yerel veritabanına yazar (upsert). Hangi sağlayıcıdan geldiğini
    /// sadece <see cref="ExternalId"/> kayıtlarından bilir; böylece kaynak değiştirilebilir.
    /// </summary>
    public class EsportsSyncService
    {
        private readonly AppDbContext _db;
        private readonly IEnumerable<IEsportsDataProvider> _providers;
        private readonly EsportsSyncOptions _options;
        private readonly ILogger<EsportsSyncService> _logger;

        public EsportsSyncService(AppDbContext db, IEnumerable<IEsportsDataProvider> providers,
            IOptions<EsportsSyncOptions> options, ILogger<EsportsSyncService> logger)
        {
            _db = db;
            _providers = providers;
            _options = options.Value;
            _logger = logger;
        }

        public async Task SyncAllAsync(CancellationToken ct)
        {
            var games = await _db.Games.OrderBy(g => g.DisplayOrder).ToListAsync(ct);
            foreach (var provider in _providers.Where(p => p.IsConfigured))
            {
                foreach (var game in games.Where(provider.SupportsGame))
                {
                    try
                    {
                        await SyncGameAsync(provider, game, ct);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        _logger.LogError(ex, "{Provider} senkronu {Game} için başarısız oldu.", provider.Provider, game.Name);
                        _db.ChangeTracker.Clear();
                    }
                }
            }
        }

        public async Task SyncGameAsync(IEsportsDataProvider provider, Game game, CancellationToken ct)
        {
            var seenTeamIds = new HashSet<string>();
            var matchCount = 0;

            foreach (var feed in new[] { MatchFeed.Live, MatchFeed.Upcoming, MatchFeed.Recent })
            {
                var matches = await provider.GetMatchesAsync(game, feed, ct);
                foreach (var pm in matches)
                {
                    await UpsertMatchAsync(provider.Provider, game, pm, ct);
                    foreach (var o in pm.Opponents) seenTeamIds.Add(o.Team.ExternalId);
                    matchCount++;
                }
                await _db.SaveChangesAsync(ct);
            }

            await RefreshTournamentStatusesAsync(game.Id, ct);
            await _db.SaveChangesAsync(ct);

            // Kadroları sadece süresi dolmuş takımlar için yenile (istek limitini korumak için).
            var dueBefore = DateTime.UtcNow.AddHours(-_options.RosterRefreshHours);
            var dueTeamKeys = await (from x in _db.ExternalIds
                                     join t in _db.Teams on x.EntityId equals t.Id
                                     where x.Provider == provider.Provider && x.EntityType == EntityType.Team
                                           && t.GameId == game.Id
                                           && (t.RosterSyncedAt == null || t.RosterSyncedAt < dueBefore)
                                     select x.ExternalKey).ToListAsync(ct);
            dueTeamKeys = dueTeamKeys.Where(seenTeamIds.Contains).ToList();

            if (dueTeamKeys.Count > 0)
            {
                var teams = await provider.GetTeamsAsync(game, dueTeamKeys, ct);
                foreach (var pt in teams)
                {
                    var team = await UpsertTeamAsync(provider.Provider, game, pt, ct);
                    if (pt.Roster != null)
                        await SyncRosterAsync(provider.Provider, team, pt.Roster, ct);
                }
                await _db.SaveChangesAsync(ct);
            }

            _logger.LogInformation("{Provider}: {Game} senkronlandı ({Matches} maç, {Rosters} kadro yenilendi).",
                provider.Provider, game.Name, matchCount, dueTeamKeys.Count);
        }

        // ---------- Upsert yardımcıları ----------

        private async Task<int?> FindLocalIdAsync(DataProvider provider, EntityType type, string key, CancellationToken ct)
        {
            var local = _db.ExternalIds.Local.FirstOrDefault(x => x.Provider == provider && x.EntityType == type && x.ExternalKey == key);
            if (local != null) return local.EntityId;
            return await _db.ExternalIds
                .Where(x => x.Provider == provider && x.EntityType == type && x.ExternalKey == key)
                .Select(x => (int?)x.EntityId)
                .FirstOrDefaultAsync(ct);
        }

        private void LinkExternal(DataProvider provider, EntityType type, int entityId, string key) =>
            _db.ExternalIds.Add(new ExternalId { Provider = provider, EntityType = type, EntityId = entityId, ExternalKey = key });

        private async Task<Tournament> UpsertTournamentAsync(DataProvider provider, Game game, ProviderTournament pt, CancellationToken ct)
        {
            var id = await FindLocalIdAsync(provider, EntityType.Tournament, pt.ExternalId, ct);
            var tournament = id == null ? null : await _db.Tournaments.FindAsync(new object[] { id.Value }, ct);
            if (tournament == null)
            {
                tournament = new Tournament { GameId = game.Id, Name = pt.Name };
                _db.Tournaments.Add(tournament);
                await _db.SaveChangesAsync(ct);
                LinkExternal(provider, EntityType.Tournament, tournament.Id, pt.ExternalId);
            }

            tournament.Name = pt.Name;
            tournament.LeagueName = pt.LeagueName ?? tournament.LeagueName;
            tournament.SerieName = pt.SerieName ?? tournament.SerieName;
            tournament.Tier = pt.Tier ?? tournament.Tier;
            tournament.Region = pt.Region ?? tournament.Region;
            tournament.ImageUrl = pt.ImageUrl ?? tournament.ImageUrl;
            tournament.BeginAt = pt.BeginAt ?? tournament.BeginAt;
            tournament.EndAt = pt.EndAt ?? tournament.EndAt;
            return tournament;
        }

        private async Task<Team> UpsertTeamAsync(DataProvider provider, Game game, ProviderTeam pt, CancellationToken ct)
        {
            var id = await FindLocalIdAsync(provider, EntityType.Team, pt.ExternalId, ct);
            Team? team = id == null ? null : await _db.Teams.FindAsync(new object[] { id.Value }, ct);

            if (team == null)
            {
                // Aynı oyunda aynı isimli (ör. başlangıç verisinden gelen) takım varsa onu bağla.
                var slug = Slug.From(pt.Name);
                team = _db.Teams.Local.FirstOrDefault(t => t.GameId == game.Id && t.Slug == slug)
                       ?? await _db.Teams.FirstOrDefaultAsync(t => t.GameId == game.Id && t.Slug == slug, ct);
                if (team != null && await _db.ExternalIds.AnyAsync(x => x.Provider == provider && x.EntityType == EntityType.Team && x.EntityId == team.Id, ct))
                {
                    // Bu isim başka bir harici takıma zaten bağlı: farklı takım, slug'ı ayır.
                    team = null;
                    slug = $"{slug}-{Slug.From(pt.ExternalId)}";
                }

                if (team == null)
                {
                    team = new Team
                    {
                        GameId = game.Id,
                        Slug = slug,
                        Name = pt.Name,
                        Organization = await FindOrCreateOrganizationAsync(pt.Name, pt.ImageUrl, ct)
                    };
                    _db.Teams.Add(team);
                }
                await _db.SaveChangesAsync(ct);
                LinkExternal(provider, EntityType.Team, team.Id, pt.ExternalId);
            }

            team.Name = pt.Name;
            team.Acronym = pt.Acronym ?? team.Acronym;
            team.Region = pt.Region ?? team.Region;
            if (!string.IsNullOrWhiteSpace(pt.ImageUrl)) team.LogoUrl = pt.ImageUrl;
            team.UpdatedAt = DateTime.UtcNow;
            return team;
        }

        private async Task<Organization> FindOrCreateOrganizationAsync(string name, string? logoUrl, CancellationToken ct)
        {
            // Basit yaklaşım: aynı isimli takımlar aynı organizasyon sayılır. Faz 3'te Liquipedia ile iyileştirilecek.
            var slug = Slug.From(name);
            var org = _db.Organizations.Local.FirstOrDefault(o => o.Slug == slug)
                      ?? await _db.Organizations.FirstOrDefaultAsync(o => o.Slug == slug, ct);
            if (org == null)
            {
                org = new Organization { Slug = slug, Name = name, LogoUrl = logoUrl };
                _db.Organizations.Add(org);
            }
            return org;
        }

        private async Task UpsertMatchAsync(DataProvider provider, Game game, ProviderMatch pm, CancellationToken ct)
        {
            var tournament = await UpsertTournamentAsync(provider, game, pm.Tournament, ct);

            var id = await FindLocalIdAsync(provider, EntityType.Match, pm.ExternalId, ct);
            var match = id == null
                ? null
                : await _db.Matches.Include(m => m.Opponents).Include(m => m.Streams).FirstOrDefaultAsync(m => m.Id == id.Value, ct);
            if (match == null)
            {
                match = new Match { Tournament = tournament };
                _db.Matches.Add(match);
                await _db.SaveChangesAsync(ct);
                LinkExternal(provider, EntityType.Match, match.Id, pm.ExternalId);
            }

            match.Tournament = tournament;
            match.Name = pm.Name;
            match.Status = pm.Status;
            match.BestOf = pm.BestOf;
            match.ScheduledAt = pm.ScheduledAt;
            match.BeginAt = pm.BeginAt;
            match.EndAt = pm.EndAt;
            match.UpdatedAt = DateTime.UtcNow;

            var position = 0;
            foreach (var po in pm.Opponents)
            {
                var team = await UpsertTeamAsync(provider, game, po.Team, ct);
                var opp = match.Opponents.FirstOrDefault(o => o.TeamId == team.Id && team.Id != 0)
                          ?? match.Opponents.FirstOrDefault(o => o.Team == team);
                if (opp == null)
                {
                    opp = new MatchOpponent { Team = team };
                    match.Opponents.Add(opp);
                }
                opp.Position = position++;
                opp.Score = po.Score;
                if (pm.WinnerExternalTeamId == po.Team.ExternalId)
                    match.WinnerTeamId = team.Id;
            }

            foreach (var ps in pm.Streams)
            {
                var stream = _db.Streams.Local.FirstOrDefault(s => s.Platform == ps.Platform && s.Channel == ps.Channel)
                             ?? await _db.Streams.FirstOrDefaultAsync(s => s.Platform == ps.Platform && s.Channel == ps.Channel, ct);
                if (stream == null)
                {
                    stream = new LiveStream { Platform = ps.Platform, Channel = ps.Channel };
                    _db.Streams.Add(stream);
                }
                stream.Url = ps.Url;
                stream.Language = ps.Language ?? stream.Language;
                stream.IsOfficial = ps.IsOfficial;
                // Bir kanal aynı anda tek maça bağlıdır: canlı maç her zaman önceliklidir,
                // kanal canlı bir maça bağlı değilse yaklaşan maça geçer.
                MatchStatus? currentStatus = stream.Match?.Status;
                if (currentStatus == null && stream.MatchId != null && stream.MatchId != match.Id)
                    currentStatus = await _db.Matches.Where(m => m.Id == stream.MatchId).Select(m => (MatchStatus?)m.Status).FirstOrDefaultAsync(ct);
                if (stream.MatchId == null && stream.Match == null
                    || pm.Status == MatchStatus.Live
                    || pm.Status == MatchStatus.Upcoming && currentStatus != MatchStatus.Live)
                {
                    stream.Match = match;
                    stream.LinkSource = StreamLinkSource.Provider;
                }
            }
        }

        private async Task SyncRosterAsync(DataProvider provider, Team team, IReadOnlyList<ProviderPerson> roster, CancellationToken ct)
        {
            // Kadrosu Liquipedia'dan gelen takımlarda (koç ve geçmiş dahil daha eksiksiz) kadroya dokunma.
            if (provider != DataProvider.Liquipedia &&
                await _db.RosterMemberships.AnyAsync(r => r.TeamId == team.Id && r.Source == DataProvider.Liquipedia, ct))
            {
                team.RosterSyncedAt = DateTime.UtcNow;
                return;
            }

            var current = await _db.RosterMemberships
                .Where(r => r.TeamId == team.Id && r.EndDate == null && r.Source == provider)
                .ToListAsync(ct);

            var keepIds = new HashSet<int>();
            foreach (var pp in roster)
            {
                var personId = await FindLocalIdAsync(provider, EntityType.Person, pp.ExternalId, ct);
                var person = personId == null ? null : await _db.People.FindAsync(new object[] { personId.Value }, ct);
                if (person == null)
                {
                    person = new Person();
                    _db.People.Add(person);
                    person.Nickname = pp.Nickname;
                    await _db.SaveChangesAsync(ct);
                    LinkExternal(provider, EntityType.Person, person.Id, pp.ExternalId);
                }
                person.Nickname = pp.Nickname;
                person.FirstName = pp.FirstName ?? person.FirstName;
                person.LastName = pp.LastName ?? person.LastName;
                person.Nationality = pp.Nationality ?? person.Nationality;
                person.ImageUrl = pp.ImageUrl ?? person.ImageUrl;
                person.UpdatedAt = DateTime.UtcNow;

                var membership = current.FirstOrDefault(r => r.PersonId == person.Id && r.Role == pp.Role);
                if (membership == null)
                {
                    membership = new RosterMembership
                    {
                        TeamId = team.Id,
                        PersonId = person.Id,
                        Role = pp.Role,
                        StartDate = DateTime.UtcNow,
                        Source = provider
                    };
                    _db.RosterMemberships.Add(membership);
                }
                else
                {
                    keepIds.Add(membership.Id);
                }
                membership.Position = pp.Position ?? membership.Position;
            }

            // Sağlayıcının listesinde artık olmayanlar kadrodan ayrılmış sayılır (geçmiş korunur).
            foreach (var old in current.Where(r => !keepIds.Contains(r.Id)))
                old.EndDate = DateTime.UtcNow;

            team.RosterSyncedAt = DateTime.UtcNow;
        }

        private async Task RefreshTournamentStatusesAsync(int gameId, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var tournaments = await _db.Tournaments
                .Where(t => t.GameId == gameId && t.Status != TournamentStatus.Finished || t.GameId == gameId && t.EndAt > now.AddDays(-2))
                .Select(t => new { Tournament = t, HasLive = t.Matches.Any(m => m.Status == MatchStatus.Live) })
                .ToListAsync(ct);

            foreach (var x in tournaments)
            {
                var t = x.Tournament;
                t.Status = x.HasLive ? TournamentStatus.Running
                    : t.EndAt != null && t.EndAt < now ? TournamentStatus.Finished
                    : t.BeginAt != null && t.BeginAt > now ? TournamentStatus.Upcoming
                    : TournamentStatus.Running;
            }
        }
    }
}
