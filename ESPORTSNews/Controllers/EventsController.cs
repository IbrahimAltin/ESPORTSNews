using ESPORTSNews.Services.Community;
using ESPORTSNews.Services.I18n;
using ESPORTSNews.Services.Live;
using Microsoft.AspNetCore.Mvc;

namespace ESPORTSNews.Controllers
{
    public class EventsViewModel
    {
        public List<EventCard> Featured { get; set; } = new();
        public List<EventSection> Sections { get; set; } = new();
        public List<EventCalendarItem> Calendar { get; set; } = new();
        public List<EventMine>? Mine { get; set; }
    }

    /// <summary>Etkinlikler merkezi (Faz 11a-5): öne çıkanlar, etkinlik türleri, yaklaşan takvim, katıldıklarım.</summary>
    [Route("Etkinlikler")]
    public class EventsController : Controller
    {
        private readonly EventsService _events;
        private readonly CurrentUser _current;

        public EventsController(EventsService events, CurrentUser current)
        {
            _events = events;
            _current = current;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index(CancellationToken ct)
        {
            ViewData["Title"] = L.T("Etkinlikler");
            ViewData["Description"] = L.T("Tahmin Ligi, ağaç tahmini, haftanın klibi, quiz geceleri, sezonlar ve topluluk turnuvaları tek yerde.");
            var user = await _current.GetAsync(ct);
            var vm = new EventsViewModel
            {
                Featured = await _events.FeaturedAsync(ct),
                Sections = await _events.SectionsAsync(ct),
                Calendar = await _events.CalendarAsync(ct),
                Mine = user == null ? null : await _events.MineAsync(user.Id, ct)
            };
            return View("~/Views/Events/Index.cshtml", vm);
        }
    }
}
