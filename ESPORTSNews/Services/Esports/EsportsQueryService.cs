using ESPORTSNews.Data;
using ESPORTSNews.Models.Esports;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Esports
{
    public record GameSummary(Game Game, int TeamCount, int LiveMatchCount, int UpcomingMatchCount);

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
            return rows.Select(r => new GameSummary(r.Game, r.Teams, r.Live, r.Upcoming)).ToList();
        }

        public Task<Game?> GetGameAsync(string slug, CancellationToken ct = default) =>
            _db.Games.AsNoTracking().FirstOrDefaultAsync(g => g.Slug == slug, ct);

        /// <summary>Oyunda canlı, yaklaşan ya da son 30 günde maçı olan takımlar, güncel kadrolarıyla.</summary>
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
            var items = await q
                .OrderBy(t => t.Game.DisplayOrder).ThenBy(t => t.Name)
                .Skip((page - 1) * size).Take(size)
                .ToListAsync(ct);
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
