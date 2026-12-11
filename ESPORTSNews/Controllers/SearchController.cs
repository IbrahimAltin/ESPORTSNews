using ESPORTSNews.Services.Esports;
using Microsoft.AspNetCore.Mvc;

namespace ESPORTSNews.Controllers
{
    public class SearchController : Controller
    {
        private readonly EsportsSearchService _search;
        private readonly EsportsQueryService _query;

        public SearchController(EsportsSearchService search, EsportsQueryService query)
        {
            _search = search;
            _query = query;
        }

        // GET: /Search?q=navi&type=Players&game=cs2
        public async Task<IActionResult> Index(string? q, SearchType type = SearchType.All, string? game = null, CancellationToken ct = default)
        {
            ViewData["Title"] = string.IsNullOrWhiteSpace(q) ? L.T("Arama") : L.T("\"{0}\" araması", q.Trim());
            ViewData["Games"] = (await _query.GetGamesAsync(ct)).Select(g => g.Game).ToList();
            return View(await _search.SearchAsync(q, type, game, 30, ct));
        }
    }
}
