using ESPORTSNews.Data;
using ESPORTSNews.Models.Arena;
using ESPORTSNews.Services.Arena;
using ESPORTSNews.Services.Live;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Controllers
{
    public class SeasonAdminViewModel
    {
        public List<(ArenaSeason Season, ArenaSeasonState State, ArenaTournament? Final)> Seasons { get; set; } = new();
        public ArenaSeasonForm Form { get; set; } = new();
        public ArenaSeasonStandings? Standings { get; set; }
        public List<Models.Esports.Game> Games { get; set; } = new();
        public string? Error { get; set; }
    }

    /// <summary>Yönetim: aylık sezonlar (Faz 11a-2). Admin ve üstü. Yönetim paneli Türkçedir.</summary>
    [Route("Admin/Sezonlar")]
    public class SeasonAdminController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CurrentUser _current;
        private readonly SeasonService _seasons;

        public SeasonAdminController(AppDbContext db, CurrentUser current, SeasonService seasons)
        {
            _db = db;
            _current = current;
            _seasons = seasons;
        }

        private async Task<(IActionResult? Deny, SessionUser? User)> StaffAsync(CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return (Redirect($"{Request.PathBase}/Account/Login?returnUrl={Uri.EscapeDataString(Request.PathBase + Request.Path)}"), null);
            if (!user.CanModerate) return (StatusCode(403, "Bu sayfa yöneticiler (Admin ve Süper Admin) içindir."), null);
            return (null, user);
        }

        private IActionResult Back(int? id, string? error, string? ok)
        {
            if (error != null) TempData["ArenaError"] = error;
            else if (ok != null) TempData["ArenaMessage"] = ok;
            return Redirect($"{Request.PathBase}/Admin/Sezonlar{(id == null ? "" : "/" + id)}");
        }

        private Task<List<Models.Esports.Game>> GamesAsync(CancellationToken ct) =>
            _db.Games.AsNoTracking().OrderBy(g => g.DisplayOrder).ToListAsync(ct);

        [HttpGet("")]
        public async Task<IActionResult> Index(CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            ViewData["Title"] = "Yönetim: Sezonlar";
            return View("~/Views/SeasonAdmin/Index.cshtml", new SeasonAdminViewModel { Seasons = await _seasons.ListAsync(true, ct) });
        }

        [HttpGet("Yeni")]
        public async Task<IActionResult> New(int? game, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            ViewData["Title"] = "Yönetim: Yeni sezon";
            var games = await GamesAsync(ct);
            var g = games.FirstOrDefault(x => x.Id == game) ?? games.First();
            var now = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TournamentService.Tz);
            return View("~/Views/SeasonAdmin/Edit.cshtml", new SeasonAdminViewModel { Games = games, Form = SeasonService.MonthForm(g.Id, g.Name, now) });
        }

        [HttpPost("Yeni")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ArenaSeasonForm form, CancellationToken ct)
        {
            var (deny, user) = await StaffAsync(ct);
            if (deny != null) return deny;
            var (err, s) = await _seasons.SaveAsync(null, form, user!.Id, ct);
            if (err != null)
            {
                ViewData["Title"] = "Yönetim: Yeni sezon";
                return View("~/Views/SeasonAdmin/Edit.cshtml", new SeasonAdminViewModel { Games = await GamesAsync(ct), Form = form, Error = err });
            }
            return Back(s!.Id, null, s.IsPublished ? "Sezon oluşturuldu ve yayında." : "Sezon taslak olarak oluşturuldu. Hazır olunca yayınla.");
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Manage(int id, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            var st = await _seasons.StandingsAsync(id, ct);
            if (st == null) return NotFound();
            ViewData["Title"] = "Yönetim: " + st.Season.Name;
            return View("~/Views/SeasonAdmin/Manage.cshtml", new SeasonAdminViewModel
            {
                Standings = st, Games = await GamesAsync(ct), Form = SeasonService.FormOf(st.Season)
            });
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(int id, ArenaSeasonForm form, CancellationToken ct)
        {
            var (deny, user) = await StaffAsync(ct);
            if (deny != null) return deny;
            if (!await _db.ArenaSeasons.AnyAsync(s => s.Id == id, ct)) return NotFound();
            var (err, _) = await _seasons.SaveAsync(id, form, user!.Id, ct);
            return Back(id, err, "Sezon kaydedildi.");
        }

        [HttpPost("{id:int}/Final")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateFinal(int id, CancellationToken ct)
        {
            var (deny, user) = await StaffAsync(ct);
            if (deny != null) return deny;
            var (err, final) = await _seasons.CreateFinalAsync(id, user!.Id, ct);
            if (final == null) return Back(id, err, null);
            TempData["ArenaMessage"] = "Sezon finali taslak olarak oluşturuldu ve ilk sıralar davet edildi. Tarihi ve ayarları kontrol edip kaydı aç."
                                       + (err == null ? "" : " " + err);
            return Redirect($"{Request.PathBase}/Admin/Turnuvalar/{final.Id}");
        }

        /// <summary>Aynı oyun ve puanlarla sonraki ayın sezonunu taslak olarak açar.</summary>
        [HttpPost("{id:int}/SonrakiAy")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> NextMonth(int id, CancellationToken ct)
        {
            var (deny, user) = await StaffAsync(ct);
            if (deny != null) return deny;
            var s = await _db.ArenaSeasons.AsNoTracking().Include(x => x.Game).FirstOrDefaultAsync(x => x.Id == id, ct);
            if (s == null) return NotFound();
            var month = TimeZoneInfo.ConvertTimeFromUtc(s.EndsAt, TournamentService.Tz);
            // Sezon ayın 1'inde bitiyorsa o ay, ay ortasında bitiyorsa bir sonraki ay açılır.
            if (month.Day != 1 || month.TimeOfDay != TimeSpan.Zero) month = new DateTime(month.Year, month.Month, 1).AddMonths(1);
            var form = SeasonService.MonthForm(s.GameId, s.Game.Name, month, s);
            var (err, next) = await _seasons.SaveAsync(null, form, user!.Id, ct);
            if (err != null) return Back(id, err, null);
            return Back(next!.Id, null, "Sonraki ayın sezonu taslak olarak açıldı.");
        }

        [HttpPost("{id:int}/Sil")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            var err = await _seasons.DeleteAsync(id, ct);
            return err != null ? Back(id, err, null) : Back(null, null, "Sezon silindi.");
        }
    }
}
