using ESPORTSNews.Data;
using ESPORTSNews.Models.Esports;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Esports
{
    public record GameSummary(Game Game, int TeamCount, int LiveMatchCount, int UpcomingMatchCount, GameViewers? Viewers = null);

    /// <summary>Bir oyunun anlık izleyici sayısı (platform kırılımıyla).</summary>
    public record GameViewers(int Total, int StreamCount, IReadOnlyDictionary<StreamPlatform, int> ByPlatform, DateTime CapturedAt);

    public record ViewerPoint(DateTime CapturedAt, int Total, IReadOnlyDictionary<StreamPlatform, int> ByPlatform);

    public record TeamFilter(string? Game = null, string? Query = null, int Page = 1, int PageSize = 48);

    public record TournamentFilter(string? Game = null, TournamentStatus? Status = null, string? Query = null);

    /// <summary>Sayfalar ve API için okuma sorguları. Veri her zaman yerel veritabanından okunur.</summary>
    public class EsportsQueryService
    {
        /// <summary>Son kaç gün içinde maçı olan takım "müsabakada" sayılır.</summary>
        public const int CompetingWindowDays = 30;

        private readonly AppDbContext _db;

        public EsportsQueryService(AppDbContext db) => _db = db;

        public async Task<List<GameSummary>> GetGamesAsync(CancellationToken ct = default)
        {
            var rows = await _db.Games.AsNoTracking()
                .OrderBy(g => g.DisplayOrder).ThenBy(g => g.Name)
                .Select(g => new
                {
                    Game = g,
                    Teams = g.Teams.Count,
                    Live = g.Tournaments.SelectMany(t => t.Matches).Count(m => m.Status == MatchStatus.Live),
                    Upcoming = g.Tournaments.SelectMany(t => t.Matches).Count(m => m.Status == MatchStatus.Upcoming)
                })
                .ToListAsync(ct);
            var viewers = await GetCurrentViewersAsync(ct);
            return rows.Select(r => new GameSummary(r.Game, r.Teams, r.Live, r.Upcoming, viewers.GetValueOrDefault(r.Game.Id))).ToList();
        }

        /// <summary>Bu süreden eski izleyici ölçümleri "anlık" sayılmaz.</summary>
        public static readonly TimeSpan ViewerFreshness = TimeSpan.FromMinutes(10);

        /// <summary>Her oyun için her platformun en son ölçümünü toplar.</summary>
        public async Task<Dictionary<int, GameViewers>> GetCurrentViewersAsync(CancellationToken ct = default)
        {
            var since = DateTime.UtcNow - ViewerFreshness;
            var latest = await _db.GameViewerSnapshots.AsNoTracking()
                .Where(s => s.CapturedAt >= since)
                .GroupBy(s => new { s.GameId, s.Platform })
                .Select(g => g.OrderByDescending(s => s.CapturedAt).First())
                .ToListAsync(ct);

            return latest.GroupBy(s => s.GameId).ToDictionary(
                g => g.Key,
                g => new GameViewers(
                    g.Sum(s => s.ViewerCount),
                    g.Sum(s => s.StreamCount),
                    g.ToDictionary(s => s.Platform, s => s.ViewerCount),
                    g.Max(s => s.CapturedAt)));
        }

        /// <summary>Oyunun son <paramref name="hours"/> saatlik izleyici geçmişi (toplama turu başına bir nokta).</summary>
        public async Task<List<ViewerPoint>> GetViewerHistoryAsync(int gameId, int hours, CancellationToken ct = default)
        {
            var since = DateTime.UtcNow.AddHours(-Math.Clamp(hours, 1, 24 * 7));
            var rows = await _db.GameViewerSnapshots.AsNoTracking()
                .Where(s => s.GameId == gameId && s.CapturedAt >= since)
                .OrderBy(s => s.CapturedAt)
                .ToListAsync(ct);

            // Platformların ölçümleri aynı tur içinde birkaç saniye arayla yazılır; dakikaya yuvarlayıp birleştir.
            var perMinute = rows
                .GroupBy(s => Floor(s.CapturedAt, 1))
                .Select(g => (At: g.Key, ByPlatform: g.GroupBy(s => s.Platform).ToDictionary(p => p.Key, p => p.Last().ViewerCount)));
            return Bucket(perMinute, BucketMinutes(hours));
        }

        /// <summary>
        /// Maça bağlı yayınların toplam izleyici geçmişi (Faz 4 grafikleri). Yayın bazlı ölçümler dakikaya yuvarlanıp
        /// platform bazında toplanır.
        /// </summary>
        public async Task<List<ViewerPoint>> GetMatchViewerHistoryAsync(int matchId, int hours, CancellationToken ct = default)
        {
            var since = DateTime.UtcNow.AddHours(-Math.Clamp(hours, 1, 24 * 7));
            var rows = await _db.StreamSnapshots.AsNoTracking()
                .Where(s => s.Stream.MatchId == matchId && s.CapturedAt >= since)
                .Select(s => new { s.CapturedAt, s.ViewerCount, s.StreamId, s.Stream.Platform })
                .ToListAsync(ct);

            var perMinute = rows
                .GroupBy(s => Floor(s.CapturedAt, 1))
                .OrderBy(g => g.Key)
                .Select(g => (At: g.Key, ByPlatform: g.GroupBy(s => s.Platform)
                    .ToDictionary(p => p.Key, p => p.GroupBy(x => x.StreamId).Sum(x => x.Last().ViewerCount))));
            return Bucket(perMinute, BucketMinutes(hours));
        }

        /// <summary>Uzun aralıklarda grafiği hafif tutmak için kova boyu (dakika).</summary>
        private static int BucketMinutes(int hours) => hours <= 6 ? 1 : hours <= 24 ? 5 : 30;

        private static DateTime Floor(DateTime t, int minutes)
        {
            var size = TimeSpan.TicksPerMinute * minutes;
            return new DateTime(t.Ticks - t.Ticks % size, DateTimeKind.Utc);
        }

        /// <summary>Dakikalık ölçümleri kovalara toplar: her platform için kovadaki ortalama.</summary>
        private static List<ViewerPoint> Bucket(IEnumerable<(DateTime At, Dictionary<StreamPlatform, int> ByPlatform)> perMinute, int minutes)
        {
            return perMinute
                .GroupBy(p => Floor(p.At, minutes))
                .OrderBy(g => g.Key)
                .Select(g =>
                {
                    var platforms = g.SelectMany(p => p.ByPlatform.Keys).Distinct()
                        .ToDictionary(k => k, k => (int)Math.Round(g.Average(p => p.ByPlatform.GetValueOrDefault(k))));
                    return new ViewerPoint(g.Key, platforms.Values.Sum(), platforms);
                })
                .ToList();
        }

        /// <summary>Oyunda şu an en çok izlenen yayınlar.</summary>
        public Task<List<LiveStream>> GetTopStreamsAsync(int gameId, int take = 10, CancellationToken ct = default) =>
            _db.Streams.AsNoTracking()
                .Where(s => s.IsLive && s.GameId == gameId)
                .Include(s => s.Match!).ThenInclude(m => m.Opponents).ThenInclude(o => o.Team)
                .OrderByDescending(s => s.ViewerCount)
                .Take(Math.Clamp(take, 1, 100))
                .AsSplitQuery()
                .ToListAsync(ct);

        public Task<Match?> GetMatchAsync(int id, CancellationToken ct = default) =>
            _db.Matches.AsNoTracking()
                .Include(m => m.Tournament).ThenInclude(t => t.Game)
                .Include(m => m.Opponents).ThenInclude(o => o.Team)
                .Include(m => m.Streams)
                .AsSplitQuery()
                .FirstOrDefaultAsync(m => m.Id == id, ct);

        public Task<Game?> GetGameAsync(string slug, CancellationToken ct = default) =>
            _db.Games.AsNoTracking().FirstOrDefaultAsync(g => g.Slug == slug, ct);

        /// <summary>Oyunda canlı, yaklaşan ya da son 30 günde maçı olan takımlar, güncel kadrolarıyla.</summary>
        public Task<string?> GetExternalKeyAsync(DataProvider provider, EntityType type, int entityId, CancellationToken ct = default) =>
            _db.ExternalIds.AsNoTracking()
                .Where(x => x.Provider == provider && x.EntityType == type && x.EntityId == entityId)
                .Select(x => x.ExternalKey).FirstOrDefaultAsync(ct);

        public async Task<List<Team>> GetCompetingTeamsAsync(int gameId, CancellationToken ct = default)
        {
            var since = DateTime.UtcNow.AddDays(-CompetingWindowDays);
            var teams = await _db.Teams.AsNoTracking()
                .Where(t => t.GameId == gameId && t.MatchOpponents.Any(o =>
                    o.Match.Status == MatchStatus.Live ||
                    o.Match.Status == MatchStatus.Upcoming ||
                    (o.Match.EndAt ?? o.Match.ScheduledAt) >= since))
                .Include(t => t.Roster.Where(r => r.EndDate == null)).ThenInclude(r => r.Person)
                .OrderBy(t => t.Name)
                .AsSplitQuery()
                .ToListAsync(ct);

            // Henüz güncel maç verisi yoksa (ör. sadece başlangıç verisi), oyunun tüm takımlarını göster.
            if (teams.Count == 0)
            {
                teams = await _db.Teams.AsNoTracking()
                    .Where(t => t.GameId == gameId)
                    .Include(t => t.Roster.Where(r => r.EndDate == null)).ThenInclude(r => r.Person)
                    .OrderBy(t => t.Name)
                    .AsSplitQuery()
                    .ToListAsync(ct);
            }
            return teams;
        }

        public async Task<(List<Team> Items, int Total)> SearchTeamsAsync(TeamFilter filter, CancellationToken ct = default)
        {
            var q = _db.Teams.AsNoTracking().Include(t => t.Game).Include(t => t.Organization).AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.Game))
                q = q.Where(t => t.Game.Slug == filter.Game);

            if (!string.IsNullOrWhiteSpace(filter.Query))
            {
                var term = filter.Query.Trim();
                // Takım adı, kısaltma, organizasyon ya da kadrodaki bir oyuncu/koç takma adıyla eşleşir.
                q = q.Where(t =>
                    t.Name.Contains(term) ||
                    (t.Acronym != null && t.Acronym.Contains(term)) ||
                    (t.SearchAliases != null && t.SearchAliases.Contains(term)) ||
                    (t.Organization != null && t.Organization.Name.Contains(term)) ||
                    t.Roster.Any(r => r.EndDate == null && r.Person.Nickname.Contains(term)));
            }

            var total = await q.CountAsync(ct);
            var page = Math.Max(1, filter.Page);
            var size = Math.Clamp(filter.PageSize, 1, 200);
            var ordered = q.OrderBy(t => t.Game.DisplayOrder).ThenBy(t => t.Name).Skip((page - 1) * size).Take(size);
            if (!string.IsNullOrWhiteSpace(filter.Query))
            {
                // "Neyle eşleşti" bilgisi için aranan isimle eşleşen güncel kadro üyelerini de getir.
                var term = filter.Query.Trim();
                ordered = ordered.Include(t => t.Roster.Where(r => r.EndDate == null && r.Person.Nickname.Contains(term))).ThenInclude(r => r.Person);
            }
            var items = await ordered.AsSplitQuery().ToListAsync(ct);
            return (items, total);
        }

        public Task<Team?> GetTeamAsync(int id, CancellationToken ct = default) =>
            // Takım → Organizasyon → Takımlar döngüsü için kimlik çözümlemeli no-tracking sorgu
            _db.Teams.AsNoTrackingWithIdentityResolution()
                .Include(t => t.Game)
                .Include(t => t.Organization!).ThenInclude(o => o.Teams).ThenInclude(ot => ot.Game)
                .Include(t => t.Roster).ThenInclude(r => r.Person)
                .AsSplitQuery()
                .FirstOrDefaultAsync(t => t.Id == id, ct);

        public Task<Organization?> GetOrganizationAsync(string slug, CancellationToken ct = default) =>
            _db.Organizations.AsNoTracking()
                .Include(o => o.Teams).ThenInclude(t => t.Game)
                .Include(o => o.Teams).ThenInclude(t => t.Roster.Where(r => r.EndDate == null)).ThenInclude(r => r.Person)
                .AsSplitQuery()
                .FirstOrDefaultAsync(o => o.Slug == slug, ct);

        public async Task<List<Match>> GetTeamMatchesAsync(int teamId, int take = 20, CancellationToken ct = default)
        {
            return await _db.Matches.AsNoTracking()
                .Where(m => m.Opponents.Any(o => o.TeamId == teamId))
                .Include(m => m.Tournament)
                .Include(m => m.Opponents).ThenInclude(o => o.Team)
                .Include(m => m.Streams)
                .OrderBy(m => m.Status == MatchStatus.Live ? 0 : m.Status == MatchStatus.Upcoming ? 1 : 2)
                .ThenByDescending(m => m.Status == MatchStatus.Upcoming ? null : (m.BeginAt ?? m.ScheduledAt))
                .ThenBy(m => m.ScheduledAt)
                .Take(take)
                .AsSplitQuery()
                .ToListAsync(ct);
        }

        public async Task<List<Match>> GetMatchesAsync(string? game, MatchStatus? status, int take = 50, CancellationToken ct = default)
        {
            var q = _db.Matches.AsNoTracking()
                .Include(m => m.Tournament).ThenInclude(t => t.Game)
                .Include(m => m.Opponents).ThenInclude(o => o.Team)
                .Include(m => m.Streams)
                .AsQueryable();
            if (!string.IsNullOrWhiteSpace(game)) q = q.Where(m => m.Tournament.Game.Slug == game);
            if (status != null) q = q.Where(m => m.Status == status);

            q = status == MatchStatus.Finished
                ? q.OrderByDescending(m => m.EndAt ?? m.BeginAt ?? m.ScheduledAt)
                : q.OrderBy(m => m.Status == MatchStatus.Live ? 0 : 1).ThenBy(m => m.BeginAt ?? m.ScheduledAt);

            return await q.Take(Math.Clamp(take, 1, 200)).AsSplitQuery().ToListAsync(ct);
        }

        public async Task<List<Tournament>> GetTournamentsAsync(TournamentFilter filter, CancellationToken ct = default)
        {
            var q = _db.Tournaments.AsNoTracking()
                .Include(t => t.Game)
                .Include(t => t.Matches).ThenInclude(m => m.Opponents).ThenInclude(o => o.Team)
                .Include(t => t.Matches).ThenInclude(m => m.Streams)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.Game)) q = q.Where(t => t.Game.Slug == filter.Game);
            if (filter.Status != null) q = q.Where(t => t.Status == filter.Status);
            if (!string.IsNullOrWhiteSpace(filter.Query))
            {
                var term = filter.Query.Trim();
                q = q.Where(t => t.Name.Contains(term) ||
                                 (t.LeagueName != null && t.LeagueName.Contains(term)) ||
                                 (t.SerieName != null && t.SerieName.Contains(term)) ||
                                 t.Matches.Any(m => m.Opponents.Any(o => o.Team.Name.Contains(term))));
            }

            return await q
                .OrderBy(t => t.Status == TournamentStatus.Running ? 0 : t.Status == TournamentStatus.Upcoming ? 1 : 2)
                .ThenByDescending(t => t.BeginAt)
                .Take(30)
                .AsSplitQuery()
                .ToListAsync(ct);
        }
    }
}
