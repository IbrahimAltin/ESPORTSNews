using ESPORTSNews.Models.Esports;
using ESPORTSNews.Services.Esports;
using Microsoft.AspNetCore.Mvc;

namespace ESPORTSNews.Controllers
{
    public class TournamentController : Controller
    {
        private readonly EsportsQueryService _query;

        public TournamentController(EsportsQueryService query) => _query = query;

        // GET: /Tournament?game=lol&status=Running&q=worlds
        public async Task<IActionResult> Index(string? game, TournamentStatus? status, string? q, CancellationToken ct)
        {
            ViewData["Title"] = L.T("Turnuvalar");
            var games = (await _query.GetGamesAsync(ct)).Select(g => g.Game).ToList();
            return View(new TournamentIndexViewModel
            {
                Tournaments = await _query.GetTournamentsAsync(new TournamentFilter(game, status, q), ct),
                Games = games, Game = game, Status = status, Query = q
            });
        }
    }
}
