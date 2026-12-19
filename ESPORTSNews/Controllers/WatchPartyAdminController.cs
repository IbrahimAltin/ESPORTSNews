using ESPORTSNews.Data;
using ESPORTSNews.Models.Community;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Services.Arena;
using ESPORTSNews.Services.Community;
using ESPORTSNews.Services.Live;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Controllers
{
    public record WatchMatchOption(int Id, string Label);

    public class WatchAdminViewModel
    {
        public List<(WatchParty Party, WatchState State)> Parties { get; set; } = new();
        public WatchParty? Party { get; set; }
        public WatchState State { get; set; }
        public WatchPartyForm Form { get; set; } = new();
        public List<Game> Games { get; set; } = new();
        public List<WatchMatchOption> Matches { get; set; } = new();
        public Dictionary<int, int[]> Distribution { get; set; } = new();
        public int Messages { get; set; }
        public int Watchers { get; set; }
        public int Reminders { get; set; }
        public string? Error { get; set; }
    }

    /// <summary>Yönetim: ortak yayınlar ve mini tahminler (Faz 11a-6). Admin ve üstü; Türkçe.</summary>
    [Route("Admin/OrtakYayinlar")]
    public class WatchPartyAdminController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CurrentUser _current;
        private readonly WatchPartyService _watch;

        public WatchPartyAdminController(AppDbContext db, CurrentUser current, WatchPartyService watch)
        {
            _db = db;
            _current = current;
            _watch = watch;
        }

        private async Task<(IActionResult? Deny, SessionUser? User)> StaffAsync(CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return (Redirect($"{Request.PathBase}/Account/Login?returnUrl={Uri.EscapeDataString(Request.PathBase + Request.Path)}"), null);
            if (!user.CanModerate) return (StatusCode(403, "Bu sayfa yöneticiler (Admin ve Süper Admin) içindir."), null);
            return (null, user);
        }

        private IActionResult Back(int? id, string? error, string? ok, string? hash = null)
        {
            if (error != null) TempData["ArenaError"] = error;
            else if (ok != null) TempData["ArenaMessage"] = ok;
            return Redirect($"{Request.PathBase}/Admin/OrtakYayinlar{(id == null ? "" : "/" + id)}{hash}");
        }

        private async Task FillAsync(WatchAdminViewModel vm, CancellationToken ct)
        {
            vm.Games = await _db.Games.AsNoTracking().OrderBy(g => g.DisplayOrder).ToListAsync(ct);
            var now = DateTime.UtcNow;
            var selected = vm.Form.MatchId;
            var matches = await _db.Matches.AsNoTracking().Include(m => m.Tournament).Include(m => m.Opponents).ThenInclude(o => o.Team)
                .Where(m => m.Id == selected || (m.Opponents.Count == 2 && (m.Status == MatchStatus.Live
                    || (m.Status == MatchStatus.Upcoming && m.ScheduledAt != null && m.ScheduledAt > now.AddHours(-6) && m.ScheduledAt < now.AddDays(14)))))
                .OrderBy(m => m.ScheduledAt).Take(120).AsSplitQuery().ToListAsync(ct);
            vm.Matches = matches.Select(m =>
            {
                var s = m.Opponents.OrderBy(o => o.Position).Select(o => o.Team.Name).ToList();
                var vs = s.Count == 2 ? $"{s[0]} vs {s[1]}" : m.Name ?? $"Maç {m.Id}";
                var when = m.Status == MatchStatus.Live ? "canlı" : m.ScheduledAt != null ? TournamentService.WhenShort(m.ScheduledAt.Value) : "";
                return new WatchMatchOption(m.Id, $"{vs} · {m.Tournament.DisplayName} · {when}");
            }).ToList();
        }

        [HttpGet("")]
        public async Task<IActionResult> Index(CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            ViewData["Title"] = "Yönetim: Ortak yayınlar";
            return View("~/Views/WatchPartyAdmin/Index.cshtml", new WatchAdminViewModel { Parties = await _watch.ListAsync(true, 0, ct) });
        }

        [HttpGet("Yeni")]
        public async Task<IActionResult> New(CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            ViewData["Title"] = "Yönetim: Yeni ortak yayın";
            var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TournamentService.Tz);
            var start = local.Date.AddHours(local.Hour + 2);
            var vm = new WatchAdminViewModel { Form = new WatchPartyForm { StartsAtLocal = start, EndsAtLocal = start.AddHours(3) } };
            await FillAsync(vm, ct);
            return View("~/Views/WatchPartyAdmin/New.cshtml", vm);
        }

        [HttpPost("Yeni")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(WatchPartyForm form, CancellationToken ct)
        {
            var (deny, user) = await StaffAsync(ct);
            if (deny != null) return deny;
            var (err, p) = await _watch.SaveAsync(null, form, user!.Id, ct);
            if (err != null)
            {
                ViewData["Title"] = "Yönetim: Yeni ortak yayın";
                var vm = new WatchAdminViewModel { Form = form, Error = err };
                await FillAsync(vm, ct);
                return View("~/Views/WatchPartyAdmin/New.cshtml", vm);
            }
            return Back(p!.Id, null, "Ortak yayın taslak olarak kaydedildi. Hazır olunca yayınla.");
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Manage(int id, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            var p = await _watch.LoadAsync(id, ct);
            if (p == null) return NotFound();
            ViewData["Title"] = "Yönetim: " + p.Title;
            var vm = new WatchAdminViewModel
            {
                Party = p, State = WatchPartyService.StateOf(p, DateTime.UtcNow), Form = WatchPartyService.FormOf(p),
                Messages = await _db.WatchMessages.CountAsync(m => m.WatchPartyId == id && m.DeletedAt == null, ct),
                Watchers = await _db.WatchPresences.CountAsync(m => m.WatchPartyId == id, ct),
                Reminders = await _watch.ReminderCountAsync(id, ct)
            };
            var ids = p.Predictions.Select(x => x.Id).ToList();
            var counts = await _db.WatchPredictionPicks.Where(x => ids.Contains(x.WatchPredictionId))
                .GroupBy(x => new { x.WatchPredictionId, x.Choice }).Select(g => new { g.Key.WatchPredictionId, g.Key.Choice, N = g.Count() }).ToListAsync(ct);
            foreach (var w in p.Predictions)
            {
                var d = new int[w.Options().Count];
                foreach (var c in counts.Where(c => c.WatchPredictionId == w.Id)) if (c.Choice >= 1 && c.Choice <= d.Length) d[c.Choice - 1] = c.N;
                vm.Distribution[w.Id] = d;
            }
            await FillAsync(vm, ct);
            return View("~/Views/WatchPartyAdmin/Manage.cshtml", vm);
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(int id, WatchPartyForm form, CancellationToken ct)
        {
            var (deny, user) = await StaffAsync(ct);
            if (deny != null) return deny;
            if (!await _db.WatchParties.AnyAsync(p => p.Id == id, ct)) return NotFound();
            var (err, _) = await _watch.SaveAsync(id, form, user!.Id, ct);
            return Back(id, err, "Kaydedildi.");
        }

        [HttpPost("{id:int}/Yayinla")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Publish(int id, bool publish, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            return Back(id, await _watch.PublishAsync(id, publish, ct), publish ? "Yayınlandı: üyeler artık görebilir." : "Yayından kaldırıldı.");
        }

        [HttpPost("{id:int}/Iptal")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            return Back(id, await _watch.CancelAsync(id, ct), "Ortak yayın iptal edildi.");
        }

        [HttpPost("{id:int}/Sil")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            var err = await _watch.DeleteAsync(id, ct);
            return err != null ? Back(id, err, null) : Back(null, null, "Ortak yayın silindi.");
        }

        [HttpPost("{id:int}/Tahmin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddPrediction(int id, WatchPredictionForm form, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            return Back(id, await _watch.AddPredictionAsync(id, form, ct), "Mini tahmin açıldı.", "#tahminler");
        }

        [HttpPost("{id:int}/Tahmin/{predictionId:int}/Kapat")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ClosePrediction(int id, int predictionId, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            return Back(id, await _watch.ClosePredictionAsync(id, predictionId, ct), "Tahmin kapatıldı; şimdi doğru cevabı seç.", "#tahminler");
        }

        [HttpPost("{id:int}/Tahmin/{predictionId:int}/Sonuc")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResolvePrediction(int id, int predictionId, int correct, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            return Back(id, await _watch.ResolvePredictionAsync(id, predictionId, correct, ct), "Sonuç girildi; doğru bilenlere puan verildi.", "#tahminler");
        }

        [HttpPost("{id:int}/Tahmin/{predictionId:int}/Iptal")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelPrediction(int id, int predictionId, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            return Back(id, await _watch.CancelPredictionAsync(id, predictionId, ct), "Tahmin iptal edildi.", "#tahminler");
        }
    }
}
