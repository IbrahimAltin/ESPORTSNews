using ESPORTSNews.Data;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Services.Live;
using Microsoft.EntityFrameworkCore;
using ESPORTSNews.Services.Esports;
using ESPORTSNews.Services.Esports.Liquipedia;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace ESPORTSNews.Controllers
{
    public class TeamsController : Controller
    {
        private const int PageSize = 48;
        private readonly EsportsQueryService _query;

        private readonly LiquipediaOptions _liquipedia;
        private readonly CurrentUser _user;
        private readonly AppDbContext _db;

        public TeamsController(EsportsQueryService query, IOptions<LiquipediaOptions> liquipedia, CurrentUser user, AppDbContext db)
        {
            _query = query;
            _liquipedia = liquipedia.Value;
            _user = user;
            _db = db;
        }

        // GET: /Teams?game=cs2&q=navi&page=1
        public async Task<IActionResult> Index(string? game, string? q, int page = 1, CancellationToken ct = default)
        {
            ViewData["Title"] = "Takımlar";
            var (teams, total) = await _query.SearchTeamsAsync(new TeamFilter(game, q, page, PageSize), ct);
            var games = (await _query.GetGamesAsync(ct)).Where(g => g.TeamCount > 0).Select(g => g.Game).ToList();
            return View(new TeamsIndexViewModel
            {
                Teams = teams, Games = games, Game = game, Query = q, Total = total, Page = Math.Max(1, page), PageSize = PageSize
            });
        }

        // GET: /Teams/Details/5
        public async Task<IActionResult> Details(int id, CancellationToken ct)
        {
            var team = await _query.GetTeamAsync(id, ct);
            if (team == null) return NotFound();
            ViewData["Title"] = team.Name;
            string? liquipediaUrl = null;
            if (team.Roster.Any(r => r.Source == DataProvider.Liquipedia) && _liquipedia.Wikis.TryGetValue(team.Game.Slug, out var wiki))
            {
                var page = await _query.GetExternalKeyAsync(DataProvider.Liquipedia, EntityType.Team, team.Id, ct);
                if (page != null) liquipediaUrl = LiquipediaRosterSync.PageUrl(wiki, page);
            }
            var userId = await _user.GetIdAsync(ct);
            return View(new TeamDetailsViewModel
            {
                Team = team,
                Matches = await _query.GetTeamMatchesAsync(id, 20, ct),
                LiquipediaUrl = liquipediaUrl,
                IsSignedIn = userId != null,
                IsFavorite = userId != null && await _db.FavoriteTeams.AnyAsync(f => f.UserId == userId && f.TeamId == id, ct),
                FollowerCount = await _db.FavoriteTeams.CountAsync(f => f.TeamId == id, ct)
            });
        }
    }
}
