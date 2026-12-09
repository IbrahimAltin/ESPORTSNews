using Microsoft.AspNetCore.Mvc;

namespace ESPORTSNews.Controllers
{
    public class AboutController : Controller
    {
        // GET: /About
        public IActionResult Index()
        {
            // About sayfası için model veya veri işleme yapılabilir.
            ViewData["Title"] = "Hakkında";
            ViewData["Description"] = "ESPORTSNews hakkında";

            return View(); // About.cshtml görünümüne yönlendirir.
        }
    }
}
