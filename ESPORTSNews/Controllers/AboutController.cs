using Microsoft.AspNetCore.Mvc;

namespace ESPORTSNews.Controllers
{
    public class AboutController : Controller
    {
        // GET: /About
        public IActionResult Index()
        {
            // About sayfası için model veya veri işleme yapılabilir.
            ViewData["Title"] = "About Us"; // Başlık bilgisi
            ViewData["Description"] = "This is the About page of our website."; // Sayfa açıklaması

            return View(); // About.cshtml görünümüne yönlendirir.
        }
    }
}
