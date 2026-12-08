using ESPORTSNews.Models.Esports;
using ESPORTSNews.Services.Esports;
using Microsoft.AspNetCore.Mvc;

namespace ESPORTSNews.Controllers
{
    public class TeamsController : Controller
    {
        private const int PageSize = 48;
        private readonly EsportsQueryService _query;

        public TeamsController(EsportsQueryService query) => _query = query;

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
            return View(new TeamDetailsViewModel { Team = team, Matches = await _query.GetTeamMatchesAsync(id, 20, ct) });
        }
    }
}
