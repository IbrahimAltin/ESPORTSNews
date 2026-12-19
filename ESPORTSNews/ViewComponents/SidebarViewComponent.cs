using ESPORTSNews.Services.Layout;
using Microsoft.AspNetCore.Mvc;

namespace ESPORTSNews.ViewComponents
{
    /// <summary>Sol kenar çubuğunun içeriği: Canlı, Takımlar, Oyunlar, Turnuvalar.</summary>
    public class SidebarViewComponent : ViewComponent
    {
        private readonly SidebarService _sidebar;
        private readonly ESPORTSNews.Services.Community.EventsService _events;

        public SidebarViewComponent(SidebarService sidebar, ESPORTSNews.Services.Community.EventsService events)
        {
            _sidebar = sidebar;
            _events = events;
        }

        public async Task<IViewComponentResult> InvokeAsync()
        {
            // Etkinlikler bölümü (Faz 11a-5): öne çıkanlar, yoksa canlı ve yakında başlayanlar.
            ViewData["SidebarEvents"] = await _events.SidebarAsync(HttpContext.RequestAborted);
            return View(await _sidebar.GetAsync(HttpContext.RequestAborted));
        }
    }
}
