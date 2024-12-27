using Microsoft.AspNetCore.Mvc;

namespace ESPORTSNews.Controllers
{
    public class TournamentController : Controller
    {
        // GET: /About
        public IActionResult Index()
        {
            // About sayfası için model veya veri işleme yapılabilir.
            ViewData["Title"] = "Tournament"; // Başlık bilgisi
            ViewData["Description"] = "This is the Tournament page of our website."; // Sayfa açıklaması

            return View(); // About.cshtml görünümüne yönlendirir.
        }
    }
}
