using ESPORTSNews.Data;
using ESPORTSNews.Models.Community;
using ESPORTSNews.Services.Community;
using ESPORTSNews.Services.I18n;
using ESPORTSNews.Services.Live;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Controllers
{
    public class QuizListViewModel
    {
        public List<(QuizNight Quiz, int Count, QuizState State)> Live { get; set; } = new();
        public List<(QuizNight Quiz, int Count, QuizState State)> Upcoming { get; set; } = new();
        public List<(QuizNight Quiz, int Count, QuizState State, string? Winner)> Past { get; set; } = new();
        public HashSet<int> MyReminders { get; set; } = new();
        public bool LoggedIn { get; set; }
    }

    public class QuizPageViewModel
    {
        public QuizNight Quiz { get; set; } = null!;
        public QuizState State { get; set; }
        public bool LoggedIn { get; set; }
        public bool Reminder { get; set; }
        public int Reminders { get; set; }
        public string? Block { get; set; }
        /// <summary>Bitmiş quiz: tam sıralama ve üyenin cevapları.</summary>
        public List<QuizResult> Results { get; set; } = new();
        public QuizResult? MyResult { get; set; }
        public Dictionary<int, QuizAnswer> MyAnswers { get; set; } = new();
        public Dictionary<int, int[]> Distribution { get; set; } = new();
    }

    /// <summary>Quiz geceleri (Faz 11a-4): liste, canlı yarışma sayfası, durum ve cevap uçları.</summary>
    [Route("Quiz")]
    public class QuizController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CurrentUser _current;
        private readonly QuizService _quiz;
        private readonly Services.Pickem.PickemService _pickem;

        public QuizController(AppDbContext db, CurrentUser current, QuizService quiz, Services.Pickem.PickemService pickem)
        {
            _db = db;
            _current = current;
            _quiz = quiz;
            _pickem = pickem;
        }

        private IActionResult LoginRedirect(string back) =>
            Redirect($"{Request.PathBase}/Account/Login?returnUrl={Uri.EscapeDataString(Request.PathBase + back)}");

        // GET /Quiz
        [HttpGet("")]
        public async Task<IActionResult> Index(CancellationToken ct)
        {
            ViewData["Title"] = L.T("Quiz geceleri");
            ViewData["Description"] = L.T("E-spor bilgi yarışması: belirli saatte canlı, süreli sorular, anlık sıralama. İlk üçe sadakat puanı.");
            var user = await _current.GetAsync(ct);
            var all = await _quiz.ListAsync(false, 12, ct);
            var vm = new QuizListViewModel
            {
                LoggedIn = user != null,
                Live = all.Where(x => x.State == QuizState.Live).ToList(),
                Upcoming = all.Where(x => x.State == QuizState.Upcoming).ToList()
            };
            foreach (var p in all.Where(x => x.State == QuizState.Done))
                vm.Past.Add((p.Quiz, p.Count, p.State, await _quiz.WinnerNameAsync(p.Quiz.Id, ct)));
            if (user != null)
            {
                var ids = vm.Upcoming.Select(x => x.Quiz.Id).ToList();
                vm.MyReminders = (await _db.QuizReminders.Where(r => r.UserId == user.Id && ids.Contains(r.QuizNightId))
                    .Select(r => r.QuizNightId).ToListAsync(ct)).ToHashSet();
            }
            return View("~/Views/Quiz/Index.cshtml", vm);
        }

        // GET /Quiz/{id}/{slug?}
        [HttpGet("{id:int}/{slug?}")]
        public async Task<IActionResult> Details(int id, string? slug, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            var quiz = await _quiz.LoadAsync(id, ct);
            if (quiz == null || (!quiz.IsPublished && user?.CanModerate != true)) return NotFound();
            var state = QuizService.StateOf(quiz, quiz.Questions.Count, DateTime.UtcNow);
            ViewData["Title"] = quiz.Title;
            ViewData["Description"] = L.T("Quiz gecesi: {0}. {1} soru, her soru {2} saniye.", quiz.Title, quiz.Questions.Count, quiz.QuestionSeconds);
            var vm = new QuizPageViewModel
            {
                Quiz = quiz, State = state, LoggedIn = user != null, Reminders = await _quiz.ReminderCountAsync(id, ct)
            };
            if (user != null)
            {
                vm.Reminder = await _quiz.HasReminderAsync(id, user.Id, ct);
                var u = await _db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == user.Id, ct);
                if (u != null)
                    vm.Block = u.PickemBanned
                        ? L.T("Hesabın puanlı etkinliklerden çıkarıldı. Bir hata olduğunu düşünüyorsan İletişim sayfasından yaz.")
                        : _pickem.NewAccountBlock(u);
            }
            if (state == QuizState.Done)
            {
                vm.Results = await _db.QuizResults.AsNoTracking().Include(r => r.User).Where(r => r.QuizNightId == id)
                    .OrderBy(r => r.Rank).Take(100).ToListAsync(ct);
                if (user != null)
                {
                    vm.MyResult = vm.Results.FirstOrDefault(r => r.UserId == user.Id)
                        ?? await _db.QuizResults.AsNoTracking().Include(r => r.User).FirstOrDefaultAsync(r => r.QuizNightId == id && r.UserId == user.Id, ct);
                    vm.MyAnswers = await _db.QuizAnswers.AsNoTracking().Where(a => a.QuizNightId == id && a.UserId == user.Id)
                        .ToDictionaryAsync(a => a.QuestionId, ct);
                }
                foreach (var q in quiz.Questions) vm.Distribution[q.Id] = await _quiz.DistributionAsync(q, ct);
            }
            return View("~/Views/Quiz/Details.cshtml", vm);
        }

        // GET /Quiz/{id}/Durum (canlı sayfa)
        [HttpGet("{id:int}/Durum")]
        public async Task<IActionResult> State(int id, CancellationToken ct)
        {
            var quiz = await _quiz.LoadAsync(id, ct);
            if (quiz == null || !quiz.IsPublished) return NotFound();
            var user = await _current.GetAsync(ct);
            Response.Headers.CacheControl = "no-store";
            return Json(await _quiz.StateAsync(quiz, user?.Id, ct));
        }

        // POST /Quiz/{id}/Cevap
        [HttpPost("{id:int}/Cevap")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Answer(int id, int questionId, int choice, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return StatusCode(401, new { error = L.T("Cevap vermek için giriş yap.") });
            var err = await _quiz.AnswerAsync(id, questionId, choice, user.Id, ct);
            return Json(new { error = err, ok = err == null });
        }

        // POST /Quiz/{id}/Hatirlat
        [HttpPost("{id:int}/Hatirlat")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Remind(int id, string? returnUrl, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return LoginRedirect($"/Quiz/{id}");
            var (err, on) = await _quiz.ToggleReminderAsync(id, user.Id, ct);
            if (err != null) TempData["ArenaError"] = err;
            else TempData["ArenaMessage"] = on ? L.T("Tamam, başlamadan 10 dakika önce haber vereceğiz.") : L.T("Hatırlatma kaldırıldı.");
            var back = !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : $"{Request.PathBase}/Quiz/{id}";
            return Redirect(back);
        }
    }
}
