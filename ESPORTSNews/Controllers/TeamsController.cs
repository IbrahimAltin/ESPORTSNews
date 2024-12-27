using Microsoft.AspNetCore.Mvc;

namespace ESPORTSNews.Controllers
{
    public class TeamsController : Controller
    {

        // GET: /About
        public IActionResult Index()
        {
            // About sayfası için model veya veri işleme yapılabilir.
            ViewData["Title"] = "Teams"; // Başlık bilgisi
            ViewData["Description"] = "This is the Teams page of our website."; // Sayfa açıklaması

            return View(); // About.cshtml görünümüne yönlendirir.
        }

    }
}
