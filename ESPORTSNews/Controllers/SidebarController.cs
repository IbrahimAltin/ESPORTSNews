using ESPORTSNews.ViewComponents;
using Microsoft.AspNetCore.Mvc;

namespace ESPORTSNews.Controllers
{
    /// <summary>Kenar çubuğunu canlı veri değişince yenilemek için yalnızca içeriğini döndürür.</summary>
    public class SidebarController : Controller
    {
        [HttpGet("/Sidebar")]
        [ResponseCache(NoStore = true)]
        public IActionResult Index() => ViewComponent(typeof(SidebarViewComponent));
    }
}
