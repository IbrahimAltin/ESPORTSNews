using Microsoft.AspNetCore.Mvc;

namespace ESPORTSNews.Controllers
{
    /// <summary>
    /// Canlı maç panosu (Faz 7). Sayfanın kendisi React adacığıdır (ClientApp/src/live-board);
    /// veriyi /api/v1 uçlarından alır ve SignalR bildirimiyle kendini yeniler.
    /// </summary>
    public class LiveController : Controller
    {
        [HttpGet("/Canli")]
        [HttpGet("/Live")]
        public IActionResult Index(string? game)
        {
            ViewData["Game"] = game ?? "";
            return View();
        }
    }
}
