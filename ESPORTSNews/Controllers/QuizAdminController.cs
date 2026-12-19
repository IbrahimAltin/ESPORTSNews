using ESPORTSNews.Data;
using ESPORTSNews.Models.Community;
using ESPORTSNews.Services.Arena;
using ESPORTSNews.Services.Community;
using ESPORTSNews.Services.Live;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Controllers
{
    public class QuizAdminViewModel
    {
        public List<(QuizNight Quiz, int Count, QuizState State)> Quizzes { get; set; } = new();
        public QuizNight? Quiz { get; set; }
        public QuizState State { get; set; }
        public QuizForm Form { get; set; } = new();
        public List<Models.Esports.Game> Games { get; set; } = new();
        public int Answers { get; set; }
        public int Participants { get; set; }
        public int Reminders { get; set; }
        public string? Error { get; set; }
        public int? EditQuestionId { get; set; }
    }

    /// <summary>Yönetim: quiz geceleri (Faz 11a-4). Admin ve üstü. Yönetim paneli Türkçedir.</summary>
    [Route("Admin/Quiz")]
    public class QuizAdminController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CurrentUser _current;
        private readonly QuizService _quiz;

        public QuizAdminController(AppDbContext db, CurrentUser current, QuizService quiz)
        {
            _db = db;
            _current = current;
            _quiz = quiz;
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
            return Redirect($"{Request.PathBase}/Admin/Quiz{(id == null ? "" : "/" + id)}{hash}");
        }

        private Task<List<Models.Esports.Game>> GamesAsync(CancellationToken ct) =>
            _db.Games.AsNoTracking().OrderBy(g => g.DisplayOrder).ToListAsync(ct);

        [HttpGet("")]
        public async Task<IActionResult> Index(CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            ViewData["Title"] = "Yönetim: Quiz geceleri";
            return View("~/Views/QuizAdmin/Index.cshtml", new QuizAdminViewModel { Quizzes = await _quiz.ListAsync(true, 0, ct) });
        }

        [HttpGet("Yeni")]
        public async Task<IActionResult> New(CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            ViewData["Title"] = "Yönetim: Yeni quiz";
            // Varsayılan: önümüzdeki cuma 21:00 (TSİ).
            var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TournamentService.Tz).Date;
            var days = ((int)DayOfWeek.Friday - (int)local.DayOfWeek + 7) % 7;
            if (days == 0) days = 7;
            return View("~/Views/QuizAdmin/New.cshtml", new QuizAdminViewModel
            {
                Games = await GamesAsync(ct), Form = new QuizForm { StartsAtLocal = local.AddDays(days).AddHours(21) }
            });
        }

        [HttpPost("Yeni")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(QuizForm form, CancellationToken ct)
        {
            var (deny, user) = await StaffAsync(ct);
            if (deny != null) return deny;
            var (err, q) = await _quiz.SaveAsync(null, form, user!.Id, ct);
            if (err != null)
            {
                ViewData["Title"] = "Yönetim: Yeni quiz";
                return View("~/Views/QuizAdmin/New.cshtml", new QuizAdminViewModel { Games = await GamesAsync(ct), Form = form, Error = err });
            }
            return Back(q!.Id, null, "Quiz taslak olarak oluşturuldu. Soruları ekle, sonra yayınla.");
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Manage(int id, int? edit, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            var q = await _quiz.LoadAsync(id, ct);
            if (q == null) return NotFound();
            ViewData["Title"] = "Yönetim: " + q.Title;
            return View("~/Views/QuizAdmin/Manage.cshtml", new QuizAdminViewModel
            {
                Quiz = q, State = QuizService.StateOf(q, q.Questions.Count, DateTime.UtcNow), Form = QuizService.FormOf(q),
                Games = await GamesAsync(ct), EditQuestionId = edit,
                Answers = await _db.QuizAnswers.CountAsync(a => a.QuizNightId == id, ct),
                Participants = await _db.QuizAnswers.Where(a => a.QuizNightId == id).Select(a => a.UserId).Distinct().CountAsync(ct),
                Reminders = await _quiz.ReminderCountAsync(id, ct)
            });
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(int id, QuizForm form, CancellationToken ct)
        {
            var (deny, user) = await StaffAsync(ct);
            if (deny != null) return deny;
            if (!await _db.QuizNights.AnyAsync(q => q.Id == id, ct)) return NotFound();
            var (err, _) = await _quiz.SaveAsync(id, form, user!.Id, ct);
            return Back(id, err, "Quiz kaydedildi.");
        }

        [HttpPost("{id:int}/Soru")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddQuestion(int id, QuizQuestionForm form, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            var err = await _quiz.AddQuestionAsync(id, form, ct);
            if (err != null) TempData["QuizDraft"] = System.Text.Json.JsonSerializer.Serialize(form);
            return Back(id, err, "Soru eklendi.", "#sorular");
        }

        [HttpPost("{id:int}/Toplu")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkAdd(int id, string? lines, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            var (added, errors) = await _quiz.BulkAddAsync(id, lines, ct);
            if (errors.Count > 0)
            {
                TempData["QuizBulk"] = lines;
                return Back(id, $"{added} soru eklendi. Hatalar: " + string.Join(" ", errors.Take(5)), null, "#toplu");
            }
            return Back(id, null, $"{added} soru eklendi.", "#sorular");
        }

        [HttpPost("{id:int}/Soru/{qid:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateQuestion(int id, int qid, QuizQuestionForm form, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            var err = await _quiz.UpdateQuestionAsync(id, qid, form, ct);
            if (err != null)
            {
                TempData["ArenaError"] = err;
                return Redirect($"{Request.PathBase}/Admin/Quiz/{id}?edit={qid}#soru-{qid}");
            }
            return Back(id, null, "Soru güncellendi.", $"#soru-{qid}");
        }

        [HttpPost("{id:int}/Soru/{qid:int}/Sil")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteQuestion(int id, int qid, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            return Back(id, await _quiz.DeleteQuestionAsync(id, qid, ct), "Soru silindi.", "#sorular");
        }

        [HttpPost("{id:int}/Soru/{qid:int}/Tasi")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MoveQuestion(int id, int qid, int delta, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            return Back(id, await _quiz.MoveQuestionAsync(id, qid, delta, ct), null, $"#soru-{qid}");
        }

        [HttpPost("{id:int}/Yayinla")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Publish(int id, bool publish, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            return Back(id, await _quiz.PublishAsync(id, publish, ct), publish ? "Quiz yayında; üyeler görebilir ve hatırlatma kurabilir." : "Quiz yayından kaldırıldı (taslak).");
        }

        [HttpPost("{id:int}/HemenBaslat")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StartSoon(int id, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            return Back(id, await _quiz.StartSoonAsync(id, ct), "Quiz 1 dakika sonra başlayacak ve yayında.");
        }

        [HttpPost("{id:int}/Iptal")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            return Back(id, await _quiz.CancelAsync(id, ct), "Quiz iptal edildi. Puan dağıtılmaz.");
        }

        [HttpPost("{id:int}/Sil")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            var err = await _quiz.DeleteAsync(id, ct);
            return err != null ? Back(id, err, null) : Back(null, null, "Quiz silindi.");
        }
    }
}
