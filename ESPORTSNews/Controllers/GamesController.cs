using Microsoft.AspNetCore.Mvc;

namespace ESPORTSNews.Controllers
{
    public class GamesController : Controller
    {
        // GET: /About
        public IActionResult Index()
        {
            // About sayfası için model veya veri işleme yapılabilir.
            ViewData["Title"] = "Games"; // Başlık bilgisi
            ViewData["Description"] = "This is the Games page of our website."; // Sayfa açıklaması

            return View(); // About.cshtml görünümüne yönlendirir.
        }
    }
}
