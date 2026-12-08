using ESPORTSNews.Data;
using ESPORTSNews.Models.Esports;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Esports
{
    public enum SearchType { All, Teams, Players, Coaches, Tournaments, Organizations }

    public record PersonHit(Person Person, List<RosterMembership> Current, RosterMembership? Last, bool IsStaff);

    public record SearchResults(
        string Query,
        SearchType Type,
        string? Game,
        List<Team> Teams,
        List<PersonHit> People,
        List<Tournament> Tournaments,
        List<Organization> Organizations,
        List<Game> Games)
    {
        public int Total => Teams.Count + People.Count + Tournaments.Count + Organizations.Count + Games.Count;
        public static SearchResults Empty(string q, SearchType type, string? game) => new(q, type, game, new(), new(), new(), new(), new());
    }

    /// <summary>
    /// Takım, oyuncu, koç, turnuva, organizasyon ve oyunlarda ortak arama. LIKE tabanlıdır (LocalDB'de
    /// Full-Text Search yok); sonuçlar tam eşleşme, baştan eşleşme ve içinde geçme sırasıyla sıralanır.
    /// </summary>
    public class EsportsSearchService
    {
        public const int MinQueryLength = 2;
        private const int Candidates = 60;

        private readonly AppDbContext _db;

        public EsportsSearchService(AppDbContext db) => _db = db;

        public async Task<SearchResults> SearchAsync(string? query, SearchType type = SearchType.All, string? game = null,
            int take = 20, CancellationToken ct = default)
        {
            var q = string.Join(' ', (query ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries));
            if (q.Length < MinQueryLength) return SearchResults.Empty(q, type, game);
            take = Math.Clamp(take, 1, 50);
            var gameSlug = string.IsNullOrWhiteSpace(game) ? null : game.Trim().ToLowerInvariant();
            var results = SearchResults.Empty(q, type, gameSlug);

            if (type is SearchType.All or SearchType.Teams)
            {
                var teams = await _db.Teams.AsNoTracking()
                    .Where(t => gameSlug == null || t.Game.Slug == gameSlug)
                    .Where(t => t.Name.Contains(q) || (t.Acronym != null && t.Acronym.Contains(q))
                             || (t.SearchAliases != null && t.SearchAliases.Contains(q))
                             || (t.Organization != null && t.Organization.Name.Contains(q))
                             || t.Roster.Any(r => r.EndDate == null && r.Person.Nickname.Contains(q)))
                    .Include(t => t.Game).Include(t => t.Organization)
                    .Include(t => t.Roster.Where(r => r.EndDate == null)).ThenInclude(r => r.Person)
                    .AsSplitQuery()
                    .Take(Candidates).ToListAsync(ct);
                results.Teams.AddRange(teams
                    .OrderBy(t => Math.Min(Rank(t.Name, q), Math.Min(Rank(t.Acronym, q), Rank(t.Organization?.Name, q))))
                    .ThenBy(t => t.Game.DisplayOrder).ThenBy(t => t.Name).Take(take));
            }

            if (type is SearchType.All or SearchType.Players or SearchType.Coaches)
            {
                var staffRoles = new[] { RosterRole.Coach, RosterRole.AssistantCoach, RosterRole.Analyst, RosterRole.Manager };
                var people = _db.People.AsNoTracking()
                    .Where(p => p.Nickname.Contains(q) || (p.FirstName != null && p.LastName != null && (p.FirstName + " " + p.LastName).Contains(q))
                             || (p.FirstName != null && p.FirstName.Contains(q)) || (p.LastName != null && p.LastName.Contains(q)));
                if (gameSlug != null) people = people.Where(p => p.Memberships.Any(r => r.Team.Game.Slug == gameSlug));
                if (type == SearchType.Players) people = people.Where(p => p.Memberships.Any(r => !staffRoles.Contains(r.Role)));
                if (type == SearchType.Coaches) people = people.Where(p => p.Memberships.Any(r => staffRoles.Contains(r.Role)));

                var list = await people
                    .Include(p => p.Memberships).ThenInclude(r => r.Team).ThenInclude(t => t.Game)
                    .AsSplitQuery()
                    .Take(Candidates).ToListAsync(ct);

                results.People.AddRange(list
                    .Select(p =>
                    {
                        var ms = p.Memberships.Where(r => gameSlug == null || r.Team.Game.Slug == gameSlug).ToList();
                        var current = ms.Where(r => r.EndDate == null).OrderBy(r => r.Role).ToList();
                        var last = current.Count > 0 ? null : ms.OrderByDescending(r => r.EndDate).FirstOrDefault();
                        var relevant = current.Count > 0 ? current : last != null ? new List<RosterMembership> { last } : ms;
                        var isStaff = relevant.Count > 0 && relevant.All(r => staffRoles.Contains(r.Role));
                        return new PersonHit(p, current, last, isStaff);
                    })
                    .Where(h => type != SearchType.Players || !h.IsStaff)
                    .Where(h => type != SearchType.Coaches || h.IsStaff || h.Person.Memberships.Any(r => staffRoles.Contains(r.Role)))
                    .OrderBy(h => Math.Min(Rank(h.Person.Nickname, q), Rank(h.Person.FullName, q) + 1))
                    .ThenBy(h => h.Current.Count == 0)
                    .ThenBy(h => h.Person.Nickname)
                    .Take(take));
            }

            if (type is SearchType.All or SearchType.Tournaments)
            {
                var tournaments = await _db.Tournaments.AsNoTracking()
                    .Where(t => gameSlug == null || t.Game.Slug == gameSlug)
                    .Where(t => t.Name.Contains(q) || (t.LeagueName != null && t.LeagueName.Contains(q)) || (t.SerieName != null && t.SerieName.Contains(q)))
                    .Include(t => t.Game)
                    .OrderBy(t => t.Status == TournamentStatus.Running ? 0 : t.Status == TournamentStatus.Upcoming ? 1 : 2)
                    .ThenByDescending(t => t.BeginAt)
                    .Take(take).ToListAsync(ct);
                results.Tournaments.AddRange(tournaments);
            }

            if (type is SearchType.All or SearchType.Organizations)
            {
                var orgs = await _db.Organizations.AsNoTracking()
                    .Where(o => o.Name.Contains(q))
                    .Where(o => gameSlug == null || o.Teams.Any(t => t.Game.Slug == gameSlug))
                    .Include(o => o.Teams).ThenInclude(t => t.Game)
                    .AsSplitQuery()
                    .Take(Candidates).ToListAsync(ct);
                // Tek oyunlu organizasyonlar takım sonucuyla aynı şeyi gösterir; "Tümü" aramasında sadece çok oyunlular.
                results.Organizations.AddRange(orgs
                    .Where(o => type == SearchType.Organizations || o.Teams.Count > 1)
                    .OrderBy(o => Rank(o.Name, q)).ThenBy(o => o.Name).Take(take));
            }

            if (type == SearchType.All && gameSlug == null)
            {
                var games = await _db.Games.AsNoTracking()
                    .Where(g => g.Name.Contains(q) || g.Slug.Contains(q) || (g.SearchAliases != null && g.SearchAliases.Contains(q)))
                    .OrderBy(g => g.DisplayOrder).Take(5).ToListAsync(ct);
                results.Games.AddRange(games);
            }

            return results;
        }

        /// <summary>0: tam eşleşme, 1: baştan eşleşme, 2: kelime başında, 3: içinde geçiyor, 9: yok.</summary>
        private static int Rank(string? value, string q)
        {
            if (string.IsNullOrEmpty(value)) return 9;
            if (value.Equals(q, StringComparison.OrdinalIgnoreCase)) return 0;
            if (value.StartsWith(q, StringComparison.OrdinalIgnoreCase)) return 1;
            if (value.Contains(" " + q, StringComparison.OrdinalIgnoreCase)) return 2;
            return value.Contains(q, StringComparison.OrdinalIgnoreCase) ? 3 : 9;
        }
    }
}
