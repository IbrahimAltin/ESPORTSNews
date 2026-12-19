using ESPORTSNews.Data;
using ESPORTSNews.Models.Community;
using ESPORTSNews.Services.Community;
using ESPORTSNews.Services.I18n;
using ESPORTSNews.Services.Live;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Controllers
{
    public class WatchListViewModel
    {
        public List<(WatchParty Party, WatchState State)> Live { get; set; } = new();
        public List<(WatchParty Party, WatchState State)> Upcoming { get; set; } = new();
        public List<(WatchParty Party, WatchState State)> Past { get; set; } = new();
        public HashSet<int> MyReminders { get; set; } = new();
        public bool LoggedIn { get; set; }
    }

    public class WatchPageViewModel
    {
        public WatchParty Party { get; set; } = null!;
        public WatchState State { get; set; }
        public bool LoggedIn { get; set; }
        public bool Reminder { get; set; }
        public int Reminders { get; set; }
        public string? Block { get; set; }
        public bool Muted { get; set; }
        /// <summary>Moderatör ve üstü: mesaj siler.</summary>
        public bool CanDelete { get; set; }
        /// <summary>Admin ve üstü: üyeyi susturur.</summary>
        public bool CanMute { get; set; }
        public string ParentHost { get; set; } = "localhost";
        public WatchPresence? Me { get; set; }
    }

    /// <summary>Ortak yayınlar (Faz 11a-6): liste, yayın sayfası, sohbet, nabız ve mini tahmin uçları.</summary>
    [Route("OrtakYayin")]
    public class WatchPartyController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CurrentUser _current;
        private readonly WatchPartyService _watch;
        private readonly Services.Pickem.PickemService _pickem;

        public WatchPartyController(AppDbContext db, CurrentUser current, WatchPartyService watch, Services.Pickem.PickemService pickem)
        {
            _db = db;
            _current = current;
            _watch = watch;
            _pickem = pickem;
        }

        private IActionResult LoginRedirect(string back) =>
            Redirect($"{Request.PathBase}/Account/Login?returnUrl={Uri.EscapeDataString(Request.PathBase + back)}");

        [HttpGet("")]
        public async Task<IActionResult> Index(CancellationToken ct)
        {
            ViewData["Title"] = L.T("Ortak yayınlar");
            ViewData["Description"] = L.T("Büyük maçları yayıncılarla birlikte izle: gömülü yayın, canlı sohbet, mini tahminler ve katılım puanı.");
            var user = await _current.GetAsync(ct);
            var all = await _watch.ListAsync(false, 12, ct);
            var vm = new WatchListViewModel
            {
                LoggedIn = user != null,
                Live = all.Where(x => x.State == WatchState.Live).ToList(),
                Upcoming = all.Where(x => x.State == WatchState.Upcoming).ToList(),
                Past = all.Where(x => x.State == WatchState.Done).ToList()
            };
            if (user != null)
            {
                var ids = vm.Upcoming.Select(x => x.Party.Id).ToList();
                vm.MyReminders = (await _db.WatchReminders.Where(r => r.UserId == user.Id && ids.Contains(r.WatchPartyId))
                    .Select(r => r.WatchPartyId).ToListAsync(ct)).ToHashSet();
            }
            return View("~/Views/WatchParty/Index.cshtml", vm);
        }

        [HttpGet("{id:int}/{slug?}")]
        public async Task<IActionResult> Details(int id, string? slug, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            var p = await _watch.LoadAsync(id, ct);
            if (p == null || (!p.IsPublished && user?.CanModerate != true)) return NotFound();
            ViewData["Title"] = p.Title;
            ViewData["Description"] = L.T("Ortak yayın: {0}, {1} ile. {2}", p.Title, WatchPartyService.Streamer(p), Services.Arena.TournamentService.When(p.StartsAt));
            var vm = new WatchPageViewModel
            {
                Party = p, State = WatchPartyService.StateOf(p, DateTime.UtcNow), LoggedIn = user != null,
                Reminders = await _watch.ReminderCountAsync(id, ct), ParentHost = Request.Host.Host,
                CanDelete = user != null && user.Role >= UserRole.Moderator, CanMute = user?.CanModerate == true, Muted = user?.IsMuted == true
            };
            if (user != null)
            {
                vm.Reminder = await _watch.HasReminderAsync(id, user.Id, ct);
                vm.Me = await _db.WatchPresences.AsNoTracking().FirstOrDefaultAsync(x => x.WatchPartyId == id && x.UserId == user.Id, ct);
                var u = await _db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == user.Id, ct);
                if (u != null)
                    vm.Block = u.PickemBanned
                        ? L.T("Hesabın puanlı etkinliklerden çıkarıldı. Bir hata olduğunu düşünüyorsan İletişim sayfasından yaz.")
                        : _pickem.NewAccountBlock(u);
            }
            return View("~/Views/WatchParty/Details.cshtml", vm);
        }

        [HttpGet("{id:int}/Durum")]
        public async Task<IActionResult> State(int id, CancellationToken ct)
        {
            var p = await _watch.LoadAsync(id, ct);
            if (p == null || !p.IsPublished) return NotFound();
            var user = await _current.GetAsync(ct);
            Response.Headers.CacheControl = "no-store";
            return Json(await _watch.StateAsync(p, user?.Id, ct));
        }

        [HttpGet("{id:int}/Mesajlar")]
        public async Task<IActionResult> Messages(int id, long after, CancellationToken ct)
        {
            if (!await _db.WatchParties.AnyAsync(p => p.Id == id && p.IsPublished, ct)) return NotFound();
            Response.Headers.CacheControl = "no-store";
            return Json(await _watch.MessagesAsync(id, after, ct));
        }

        [HttpPost("{id:int}/Nabiz")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Ping(int id, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return Json(new { seconds = 0 });
            return Json(new { seconds = await _watch.PingAsync(id, user.Id, ct) });
        }

        [HttpPost("{id:int}/Mesaj")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Post(int id, string? body, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return StatusCode(401, new { error = L.T("Sohbete yazmak için giriş yap.") });
            var (err, msg) = await _watch.PostMessageAsync(id, user, body, ct);
            return Json(new { error = err, ok = err == null, message = msg });
        }

        [HttpPost("{id:int}/Mesaj/{messageId:long}/Sil")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteMessage(int id, long messageId, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null || user.Role < UserRole.Moderator) return StatusCode(403, new { error = L.T("Bu işlem için yetkin yok.") });
            var err = await _watch.DeleteMessageAsync(id, messageId, user.Id, ct);
            return Json(new { error = err, ok = err == null });
        }

        [HttpPost("{id:int}/Sustur")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Mute(int id, int userId, int hours, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null || !user.CanModerate) return StatusCode(403, new { error = L.T("Bu işlem için yetkin yok.") });
            var err = await _watch.MuteAsync(id, userId, hours <= 0 ? 24 : hours, user.Id, ct);
            return Json(new { error = err, ok = err == null });
        }

        [HttpPost("{id:int}/Tahmin/{predictionId:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Pick(int id, int predictionId, int choice, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return StatusCode(401, new { error = L.T("Tahmin için giriş yap.") });
            var err = await _watch.PickAsync(id, predictionId, choice, user.Id, ct);
            return Json(new { error = err, ok = err == null });
        }

        [HttpPost("{id:int}/Hatirlat")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Remind(int id, string? returnUrl, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return LoginRedirect($"/OrtakYayin/{id}");
            var (err, on) = await _watch.ToggleReminderAsync(id, user.Id, ct);
            if (err != null) TempData["ArenaError"] = err;
            else TempData["ArenaMessage"] = on ? L.T("Tamam, başlamadan 10 dakika önce haber vereceğiz.") : L.T("Hatırlatma kaldırıldı.");
            var back = !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : $"{Request.PathBase}/OrtakYayin/{id}";
            return Redirect(back);
        }
    }
}
