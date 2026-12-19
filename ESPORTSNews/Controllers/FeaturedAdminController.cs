using ESPORTSNews.Data;
using ESPORTSNews.Models.Community;
using ESPORTSNews.Services.Arena;
using ESPORTSNews.Services.Community;
using ESPORTSNews.Services.Live;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Controllers
{
    public class FeaturedForm
    {
        /// <summary>"Kind:RefId" (ör. "1:12") ya da "0" (özel duyuru).</summary>
        public string? Target { get; set; }
        public string? Title { get; set; }
        public string? Subtitle { get; set; }
        public string? Url { get; set; }
        public DateTime? ShowFromLocal { get; set; }
        public DateTime? ShowUntilLocal { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public class FeaturedAdminViewModel
    {
        public List<(FeaturedEvent Row, EventCard? Card, string Status)> Rows { get; set; } = new();
        public List<EventCandidate> Candidates { get; set; } = new();
        public List<EventCard> Visible { get; set; } = new();
        public FeaturedForm Form { get; set; } = new();
        public int? EditId { get; set; }
    }

    /// <summary>Yönetim: öne çıkan etkinlikler (Faz 11a-5). Admin ve üstü. Ana sayfanın ve Etkinlikler sayfasının en üstü.</summary>
    [Route("Admin/OneCikanlar")]
    public class FeaturedAdminController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CurrentUser _current;
        private readonly EventsService _events;

        public FeaturedAdminController(AppDbContext db, CurrentUser current, EventsService events)
        {
            _db = db;
            _current = current;
            _events = events;
        }

        private async Task<(IActionResult? Deny, SessionUser? User)> StaffAsync(CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return (Redirect($"{Request.PathBase}/Account/Login?returnUrl={Uri.EscapeDataString(Request.PathBase + Request.Path)}"), null);
            if (!user.CanModerate) return (StatusCode(403, "Bu sayfa yöneticiler (Admin ve Süper Admin) içindir."), null);
            return (null, user);
        }

        private IActionResult Back(string? error, string? ok)
        {
            if (error != null) TempData["ArenaError"] = error;
            else if (ok != null) TempData["ArenaMessage"] = ok;
            _events.InvalidateFeatured();
            return Redirect($"{Request.PathBase}/Admin/OneCikanlar");
        }

        private static DateTime? Utc(DateTime? local) => local == null ? null : TournamentService.ToUtc(local.Value);
        private static DateTime? Local(DateTime? utc) => utc == null ? null : TimeZoneInfo.ConvertTimeFromUtc(utc.Value, TournamentService.Tz);

        [HttpGet("")]
        public async Task<IActionResult> Index(int? edit, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            ViewData["Title"] = "Yönetim: Öne çıkanlar";
            var now = DateTime.UtcNow;
            var vm = new FeaturedAdminViewModel { Candidates = await _events.CandidatesAsync(ct), EditId = edit };
            _events.InvalidateFeatured();
            vm.Visible = await _events.FeaturedAsync(ct);
            var rows = await _db.FeaturedEvents.AsNoTracking().OrderBy(f => f.SortOrder).ThenBy(f => f.Id).ToListAsync(ct);
            var e = edit == null ? null : rows.FirstOrDefault(r => r.Id == edit);
            if (e != null)
                vm.Form = new FeaturedForm
                {
                    Target = e.Kind == FeaturedKind.Custom ? "0" : $"{(int)e.Kind}:{e.RefId}", Title = e.Title, Subtitle = e.Subtitle, Url = e.Url,
                    ShowFromLocal = Local(e.ShowFrom), ShowUntilLocal = Local(e.ShowUntil), SortOrder = e.SortOrder, IsActive = e.IsActive
                };
            else vm.Form.SortOrder = rows.Count == 0 ? 1 : rows.Max(r => r.SortOrder) + 1;
            foreach (var r in rows)
            {
                var card = await _events.CardAsync(r, now, ct);
                var status = !r.IsActive ? "Kapalı"
                    : r.ShowUntil != null && r.ShowUntil <= now ? "Süresi doldu"
                    : r.ShowFrom != null && r.ShowFrom > now ? "Zamanı gelmedi"
                    : card == null ? "Etkinlik bitti ya da yayında değil"
                    : vm.Visible.Any(v => v.FeaturedId == r.Id) ? "Görünüyor" : "Sırada (ilk 3 dolu)";
                if (card == null && r.RefId != null && r.Title == null)
                {
                    // Bitmiş etkinlikte kart yok; listede yine de adını göster.
                    var name = r.Kind switch
                    {
                        FeaturedKind.Quiz => await _db.QuizNights.Where(q => q.Id == r.RefId).Select(q => q.Title).FirstOrDefaultAsync(ct),
                        FeaturedKind.ArenaTournament => await _db.ArenaTournaments.Where(t => t.Id == r.RefId).Select(t => t.Title).FirstOrDefaultAsync(ct),
                        FeaturedKind.Season => await _db.ArenaSeasons.Where(x => x.Id == r.RefId).Select(x => x.Name).FirstOrDefaultAsync(ct),
                        FeaturedKind.WatchParty => await _db.WatchParties.Where(t => t.Id == r.RefId).Select(t => t.Title).FirstOrDefaultAsync(ct),
                        FeaturedKind.Bracket => await _db.Tournaments.Where(t => t.Id == r.RefId).Select(t => t.Name).FirstOrDefaultAsync(ct),
                        _ => null
                    };
                    r.Title = name ?? "(silinmiş etkinlik)";
                }
                vm.Rows.Add((r, card, status));
            }
            return View("~/Views/FeaturedAdmin/Index.cshtml", vm);
        }

        private static string? Parse(FeaturedForm f, FeaturedEvent row)
        {
            var target = (f.Target ?? "").Trim();
            if (target == "0") { row.Kind = FeaturedKind.Custom; row.RefId = null; }
            else
            {
                var parts = target.Split(':');
                if (parts.Length != 2 || !int.TryParse(parts[0], out var k) || !Enum.IsDefined(typeof(FeaturedKind), k)) return "Bir etkinlik seç.";
                row.Kind = (FeaturedKind)k;
                row.RefId = int.TryParse(parts[1], out var id) ? id : null;
                if ((row.Kind is FeaturedKind.Quiz or FeaturedKind.ArenaTournament or FeaturedKind.Season or FeaturedKind.Bracket or FeaturedKind.WatchParty) && row.RefId == null)
                    return "Bir etkinlik seç.";
            }
            row.Title = string.IsNullOrWhiteSpace(f.Title) ? null : f.Title.Trim();
            row.Subtitle = string.IsNullOrWhiteSpace(f.Subtitle) ? null : f.Subtitle.Trim();
            row.Url = string.IsNullOrWhiteSpace(f.Url) ? null : f.Url.Trim();
            if (row.Title?.Length > 80) return "Başlık en fazla 80 karakter.";
            if (row.Subtitle?.Length > 160) return "Açıklama en fazla 160 karakter.";
            if (row.Kind == FeaturedKind.Custom)
            {
                if (row.Title == null) return "Özel duyuruda başlık gerekli.";
                if (!EventsService.SafeUrl(row.Url, out _) || row.Url!.Length > 300) return "Bağlantı site içi bir yol (/...) ya da https adresi olmalı.";
            }
            else row.Url = null;
            row.ShowFrom = Utc(f.ShowFromLocal);
            row.ShowUntil = Utc(f.ShowUntilLocal);
            if (row.ShowFrom != null && row.ShowUntil != null && row.ShowUntil <= row.ShowFrom) return "Bitiş, başlangıçtan sonra olmalı.";
            row.SortOrder = Math.Clamp(f.SortOrder, 0, 999);
            row.IsActive = f.IsActive;
            return null;
        }

        [HttpPost("")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(FeaturedForm form, CancellationToken ct)
        {
            var (deny, user) = await StaffAsync(ct);
            if (deny != null) return deny;
            var row = new FeaturedEvent { CreatedById = user!.Id };
            var err = Parse(form, row);
            if (err != null) return Back(err, null);
            _db.FeaturedEvents.Add(row);
            await _db.SaveChangesAsync(ct);
            return Back(null, "Öne çıkan etkinlik eklendi.");
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(int id, FeaturedForm form, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            var row = await _db.FeaturedEvents.FirstOrDefaultAsync(f => f.Id == id, ct);
            if (row == null) return NotFound();
            var err = Parse(form, row);
            if (err != null) { TempData["ArenaError"] = err; return Redirect($"{Request.PathBase}/Admin/OneCikanlar?edit={id}"); }
            await _db.SaveChangesAsync(ct);
            return Back(null, "Kaydedildi.");
        }

        [HttpPost("{id:int}/Ac")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Toggle(int id, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            var row = await _db.FeaturedEvents.FirstOrDefaultAsync(f => f.Id == id, ct);
            if (row == null) return NotFound();
            row.IsActive = !row.IsActive;
            await _db.SaveChangesAsync(ct);
            return Back(null, row.IsActive ? "Açıldı." : "Kapatıldı.");
        }

        [HttpPost("{id:int}/Tasi")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Move(int id, int delta, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            var rows = await _db.FeaturedEvents.OrderBy(f => f.SortOrder).ThenBy(f => f.Id).ToListAsync(ct);
            var i = rows.FindIndex(r => r.Id == id);
            var j = i + Math.Sign(delta);
            if (i >= 0 && j >= 0 && j < rows.Count)
            {
                (rows[i], rows[j]) = (rows[j], rows[i]);
                for (var k = 0; k < rows.Count; k++) rows[k].SortOrder = k + 1;
                await _db.SaveChangesAsync(ct);
            }
            return Back(null, null);
        }

        [HttpPost("{id:int}/Sil")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            var row = await _db.FeaturedEvents.FirstOrDefaultAsync(f => f.Id == id, ct);
            if (row != null) { _db.FeaturedEvents.Remove(row); await _db.SaveChangesAsync(ct); }
            return Back(null, "Silindi.");
        }
    }
}
