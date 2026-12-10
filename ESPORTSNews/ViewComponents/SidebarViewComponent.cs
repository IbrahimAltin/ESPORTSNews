using ESPORTSNews.Services.Layout;
using Microsoft.AspNetCore.Mvc;

namespace ESPORTSNews.ViewComponents
{
    /// <summary>Sol kenar çubuğunun içeriği: Canlı, Takımlar, Oyunlar, Turnuvalar.</summary>
    public class SidebarViewComponent : ViewComponent
    {
        private readonly SidebarService _sidebar;

        public SidebarViewComponent(SidebarService sidebar) => _sidebar = sidebar;

        public async Task<IViewComponentResult> InvokeAsync()
            => View(await _sidebar.GetAsync(HttpContext.RequestAborted));
    }
}
