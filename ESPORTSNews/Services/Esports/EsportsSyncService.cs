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

        /// <summary>Takım kataloğu (büyük turnuvalardaki tüm takımlar) kaç saatte bir yenilenir.</summary>
        public int CatalogIntervalHours { get; set; } = 24;

        /// <summary>Kataloğa alınacak turnuva seviyeleri (PandaScore tier: s, a, b, c, d).</summary>
        public List<string> CatalogTiers { get; set; } = new() { "s", "a" };

        /// <summary>Oyun başına katalog turunda en fazla işlenecek turnuva.</summary>
        public int MaxCatalogTournaments { get; set; } = 25;

        /// <summary>Oyun başına katalog turunda adıyla aranıp eşleştirilecek en fazla takım.</summary>
        public int MaxTeamLookups { get; set; } = 20;

        /// <summary>
        /// Maç ya da S/A turnuva üzerinden gelmese bile her katalog turunda özel olarak çekilecek takımlar.
        /// Biçim: "oyun-slug:Takım adı", ör. "cs2:Aurora Gaming".
        /// </summary>
        public List<string> PinnedTeams { get; set; } = new();

        /// <summary>Ağaç tahmini (Faz 11a-1): S/A turnuvaların eleme ağacı kaç dakikada bir yenilenir, turda en fazla kaç turnuva.</summary>
        public int BracketIntervalMinutes { get; set; } = 30;
        public int MaxBracketTournaments { get; set; } = 8;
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

        /// <summary>
        /// Takım kataloğu: S/A seviye devam eden ve yaklaşan turnuvalardaki tüm takımları kadrolarıyla ekler
        /// (son maçlarda görünmeyen büyük takımlar da gelsin diye) ve hiçbir kaynağa bağlı olmayan yerel
        /// takımları adıyla arayıp eşleştirir.
        /// </summary>
        public async Task SyncCatalogAsync(CancellationToken ct)
        {
            var games = await _db.Games.OrderBy(g => g.DisplayOrder).ToListAsync(ct);
            foreach (var provider in _providers.Where(p => p.IsConfigured))
            {
                foreach (var game in games.Where(provider.SupportsGame))
                {
                    try
                    {
                        await SyncGameCatalogAsync(provider, game, ct);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        _logger.LogError(ex, "{Provider} takım kataloğu {Game} için başarısız oldu.", provider.Provider, game.Name);
                        _db.ChangeTracker.Clear();
                    }
                }
            }
        }

        private async Task SyncGameCatalogAsync(IEsportsDataProvider provider, Game game, CancellationToken ct)
        {
            var tournaments = (await provider.GetActiveTournamentsAsync(game, _options.CatalogTiers, ct))
                .OrderBy(t => t.BeginAt ?? DateTime.MaxValue)
                .Take(Math.Max(0, _options.MaxCatalogTournaments))
                .ToList();

            var teamCount = 0;
            foreach (var pt in tournaments)
            {
                await UpsertTournamentAsync(provider.Provider, game, pt, ct);
                await _db.SaveChangesAsync(ct);

                foreach (var ptTeam in await provider.GetTournamentTeamsAsync(pt.ExternalId, ct))
                {
                    var team = await UpsertTeamAsync(provider.Provider, game, ptTeam, ct);
                    if (ptTeam.Roster is { Count: > 0 })
                        await SyncRosterAsync(provider.Provider, team, ptTeam.Roster, ct);
                    teamCount++;
                }
                await _db.SaveChangesAsync(ct);
            }

            await RefreshTournamentStatusesAsync(game.Id, ct);
            await _db.SaveChangesAsync(ct);

            // Hiçbir kaynağa bağlı olmayan yerel takımlar (ör. başlangıç verisi): adıyla ara ve eşleştir.
            var linkedTeamIds = _db.ExternalIds.Where(x => x.Provider == provider.Provider && x.EntityType == EntityType.Team).Select(x => x.EntityId);
            var unlinked = await _db.Teams.Where(t => t.GameId == game.Id && !linkedTeamIds.Contains(t.Id))
                .OrderBy(t => t.Name).Take(Math.Max(0, _options.MaxTeamLookups)).ToListAsync(ct);

            var linked = 0;
            foreach (var team in unlinked)
            {
                var hits = await provider.SearchTeamsAsync(game, team.Name, ct);
                var hit = hits.FirstOrDefault(h => Slug.From(h.Name) == Slug.From(team.Name))
                          ?? hits.FirstOrDefault(h => !string.IsNullOrEmpty(h.Acronym) && string.Equals(h.Acronym, team.Acronym, StringComparison.OrdinalIgnoreCase));
                if (hit == null)
                {
                    _logger.LogInformation("{Provider}: \"{Team}\" ({Game}) için eşleşen takım bulunamadı.", provider.Provider, team.Name, game.Name);
                    continue;
                }
                if (await FindLocalIdAsync(provider.Provider, EntityType.Team, hit.ExternalId, ct) != null) continue; // başka bir yerel kayda bağlı

                LinkExternal(provider.Provider, EntityType.Team, team.Id, hit.ExternalId);
                team.Acronym = hit.Acronym ?? team.Acronym;
                team.Region = hit.Region ?? team.Region;
                if (!string.IsNullOrWhiteSpace(hit.ImageUrl)) team.LogoUrl = hit.ImageUrl;
                if (hit.Roster is { Count: > 0 })
                    await SyncRosterAsync(provider.Provider, team, hit.Roster, ct);
                linked++;
            }
            await _db.SaveChangesAsync(ct);

            var pinned = await SyncPinnedTeamsAsync(provider, game, ct);

            _logger.LogInformation("{Provider}: {Game} takım kataloğu güncellendi ({Tournaments} turnuva, {Teams} takım, {Linked} yerel takım eşleşti, {Pinned} özel takım).",
                provider.Provider, game.Name, tournaments.Count, teamCount, linked, pinned);
        }

        /// <summary>Ayarlardaki "PinnedTeams" listesinde bu oyuna ait takımları adıyla bulup ekler ya da günceller.</summary>
        private async Task<int> SyncPinnedTeamsAsync(IEsportsDataProvider provider, Game game, CancellationToken ct)
        {
            var names = _options.PinnedTeams
                .Select(x => x.Split(':', 2))
                .Where(x => x.Length == 2 && string.Equals(x[0].Trim(), game.Slug, StringComparison.OrdinalIgnoreCase))
                .Select(x => x[1].Trim()).Where(x => x.Length > 0).ToList();

            var count = 0;
            foreach (var name in names)
            {
                var hit = PickTeam(await provider.SearchTeamsAsync(game, name, ct), name);
                if (hit == null)
                {
                    // Sağlayıcıdaki ad farklı olabilir ("Aurora" / "Aurora Gaming"): ilk kelimeyle yeniden dene.
                    var first = name.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
                    if (!string.Equals(first, name, StringComparison.OrdinalIgnoreCase))
                        hit = PickTeam(await provider.SearchTeamsAsync(game, first, ct), name);
                }
                if (hit == null)
                {
                    _logger.LogWarning("{Provider}: özel takım \"{Team}\" ({Game}) bulunamadı.", provider.Provider, name, game.Name);
                    continue;
                }

                var team = await UpsertTeamAsync(provider.Provider, game, hit, ct);
                if (hit.Roster is { Count: > 0 })
                    await SyncRosterAsync(provider.Provider, team, hit.Roster, ct);
                await _db.SaveChangesAsync(ct);
                _logger.LogInformation("{Provider}: özel takım eklendi/güncellendi: {Team} ({Game}).", provider.Provider, team.Name, game.Name);
                count++;
            }
            return count;
        }

        /// <summary>Arama sonuçlarından istenen ada en uygun takımı seçer (tam ad, kısaltma, sonra en kısa benzer ad).</summary>
        internal static ProviderTeam? PickTeam(IReadOnlyList<ProviderTeam> hits, string name)
        {
            var slug = Slug.From(name);
            return hits.FirstOrDefault(h => Slug.From(h.Name) == slug)
                ?? hits.FirstOrDefault(h => string.Equals(h.Acronym, name, StringComparison.OrdinalIgnoreCase))
                ?? hits.Where(h => slug.StartsWith(Slug.From(h.Name)) || Slug.From(h.Name).StartsWith(slug))
                       .Where(h => !System.Text.RegularExpressions.Regex.IsMatch(h.Name, @"\b(academy|young|junior|female|fe|women|akademi)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                       .OrderByDescending(h => h.Roster?.Count ?? 0).ThenBy(h => h.Name.Length)
                       .FirstOrDefault();
        }

        /// <summary>
        /// Faz 11a-1: S/A seviye, bitmemiş turnuvaların eleme ağacını alır (ağaçtaki maçları da kaydeder) ve her maçın
        /// önceki maçlarını yazar. Ağacı olmayan (lig, grup) turnuvalar işaretlenir ve atlanır. İstek sınırı için turda
        /// en fazla MaxBracketTournaments turnuva.
        /// </summary>
        public async Task<int> SyncBracketsAsync(CancellationToken ct)
        {
            var provider = _providers.FirstOrDefault(p => p.IsConfigured);
            if (provider == null) return 0;
            var now = DateTime.UtcNow;
            var stale = now.AddMinutes(-Math.Max(5, _options.BracketIntervalMinutes));
            var tiers = _options.CatalogTiers.Select(x => x.ToLowerInvariant()).ToList();
            var candidates = await _db.Tournaments.Include(t => t.Game)
                .Where(t => t.Tier != null && tiers.Contains(t.Tier) && t.Status != TournamentStatus.Finished
                            && t.BracketSettledAt == null && (t.BracketSyncedAt == null || t.BracketSyncedAt < stale))
                .OrderBy(t => t.BracketSyncedAt).ThenBy(t => t.BeginAt)
                .Take(Math.Max(1, _options.MaxBracketTournaments)).ToListAsync(ct);
            var done = 0;
            foreach (var t in candidates)
            {
                if (!provider.SupportsGame(t.Game)) { t.BracketSyncedAt = now; continue; }
                var key = await _db.ExternalIds.Where(x => x.Provider == provider.Provider && x.EntityType == EntityType.Tournament && x.EntityId == t.Id)
                    .Select(x => x.ExternalKey).FirstOrDefaultAsync(ct);
                if (key == null) { t.BracketSyncedAt = now; continue; }
                try
                {
                    var pt = new ProviderTournament(key, t.Name, t.LeagueName, t.SerieName, t.Tier, t.Region, t.ImageUrl, t.BeginAt, t.EndAt);
                    var bracket = await provider.GetTournamentBracketAsync(pt, ct);
                    t.BracketSyncedAt = now;
                    // Ağaç sayılması için en az 3 maç ve maçlar arası bağlantı gerekir (lig ve grup aşamalarında bağlantı yoktur).
                    if (bracket.Count < 3 || !bracket.Any(b => b.Previous.Count > 0)) { await _db.SaveChangesAsync(ct); continue; }
                    foreach (var b in bracket) await UpsertMatchAsync(provider.Provider, t.Game, b.Match, ct);
                    await _db.SaveChangesAsync(ct);
                    var ids = new Dictionary<string, int>();
                    foreach (var b in bracket)
                    {
                        var id = await FindLocalIdAsync(provider.Provider, EntityType.Match, b.Match.ExternalId, ct);
                        if (id != null) ids[b.Match.ExternalId] = id.Value;
                    }
                    var local = await _db.Matches.Where(m => ids.Values.Contains(m.Id)).ToDictionaryAsync(m => m.Id, ct);
                    foreach (var b in bracket)
                    {
                        if (!ids.TryGetValue(b.Match.ExternalId, out var mid) || !local.TryGetValue(mid, out var m)) continue;
                        var prev = b.Previous.Where(x => ids.ContainsKey(x.MatchExternalId)).Take(2).ToList();
                        m.InBracket = true;
                        m.BracketPrev1Id = prev.Count > 0 ? ids[prev[0].MatchExternalId] : null;
                        m.BracketPrev1Loser = prev.Count > 0 && prev[0].Loser;
                        m.BracketPrev2Id = prev.Count > 1 ? ids[prev[1].MatchExternalId] : null;
                        m.BracketPrev2Loser = prev.Count > 1 && prev[1].Loser;
                    }
                    await _db.SaveChangesAsync(ct);
                    done++;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning(ex, "{Tournament} eleme ağacı alınamadı.", t.Name);
                    _db.ChangeTracker.Clear();
                }
            }
            await _db.SaveChangesAsync(ct);
            if (done > 0) _logger.LogInformation("Eleme ağacı güncellendi: {Count} turnuva.", done);
            return done;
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
            // Basit yaklaşım: aynı isimli takımlar aynı organizasyon sayılır.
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
