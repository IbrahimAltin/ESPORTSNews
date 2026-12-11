using ESPORTSNews.Models.Esports;
using ESPORTSNews.Services.Esports;
using Microsoft.AspNetCore.Mvc;

namespace ESPORTSNews.Controllers
{
    public class GamesController : Controller
    {
        private readonly EsportsQueryService _query;

        public GamesController(EsportsQueryService query) => _query = query;

        // GET: /Games
        public async Task<IActionResult> Index(CancellationToken ct)
        {
            ViewData["Title"] = L.T("Oyunlar");
            return View(new GamesIndexViewModel { Games = await _query.GetGamesAsync(ct) });
        }

        // GET: /Games/Details/cs2
        public async Task<IActionResult> Details(string id, CancellationToken ct)
        {
            var game = await _query.GetGameAsync(id, ct);
            if (game == null) return NotFound();

            ViewData["Title"] = game.Name;
            var vm = new GameDetailsViewModel
            {
                Game = game,
                LiveMatches = await _query.GetMatchesAsync(game.Slug, MatchStatus.Live, 50, ct),
                UpcomingMatches = await _query.GetMatchesAsync(game.Slug, MatchStatus.Upcoming, 20, ct),
                CompetingTeams = await _query.GetCompetingTeamsAsync(game.Id, ct),
                Viewers = (await _query.GetCurrentViewersAsync(ct)).GetValueOrDefault(game.Id),
                TopStreams = await _query.GetTopStreamsAsync(game.Id, 12, ct)
            };
            return View(vm);
        }
    }
}
