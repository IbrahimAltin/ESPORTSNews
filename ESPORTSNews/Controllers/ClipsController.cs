using ESPORTSNews.Data;
using ESPORTSNews.Models.Community;
using ESPORTSNews.Services.Community;
using ESPORTSNews.Services.I18n;
using ESPORTSNews.Services.Live;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Controllers
{
    public class ClipsViewModel
    {
        public DateTime Week { get; set; }
        public DateTime WeekEnd { get; set; }
        public List<Clip> Clips { get; set; } = new();
        public HashSet<int> MyVotes { get; set; } = new();
        public int? MeId { get; set; }
        public bool IsStaff { get; set; }
        public int VotesLeft { get; set; }
        public int MyClips { get; set; }
        public ClipOptions Options { get; set; } = new();
        public string? Sort { get; set; }
        public string? Game { get; set; }
        public List<Models.Esports.Game> Games { get; set; } = new();
        public Clip? LastWinner { get; set; }
        public string ParentHost { get; set; } = "localhost";
    }

    public class ClipPageViewModel
    {
        public Clip Clip { get; set; } = null!;
        public bool Voted { get; set; }
        public int? MeId { get; set; }
        public bool IsStaff { get; set; }
        public bool Open { get; set; }
        public string ParentHost { get; set; } = "localhost";
    }

    public class ClipHistoryViewModel
    {
        public List<(DateTime Week, List<Clip> Top)> Weeks { get; set; } = new();
        public string ParentHost { get; set; } = "localhost";
    }

    /// <summary>Haftanın klibi (Faz 11a-3): klip paylaşma, oylama, geçmiş kazananlar.</summary>
    [Route("Klipler")]
    public class ClipsController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CurrentUser _current;
        private readonly ClipService _clips;

        public ClipsController(AppDbContext db, CurrentUser current, ClipService clips)
        {
            _db = db;
            _current = current;
            _clips = clips;
        }

        private string Host => Request.Host.Host;

        private IActionResult Back(string path, string? error, string? ok = null)
        {
            if (error != null) TempData["ArenaError"] = error;
            else if (ok != null) TempData["ArenaMessage"] = ok;
            return Redirect(Request.PathBase + path);
        }

        // GET /Klipler
        [HttpGet("")]
        public async Task<IActionResult> Index(string? sort, string? game, CancellationToken ct)
        {
            ViewData["Title"] = L.T("Haftanın klibi");
            ViewData["Description"] = L.T("Oyun kliplerini paylaş, haftanın en iyisini topluluk seçsin. Kazanana sadakat puanı.");
            var user = await _current.GetAsync(ct);
            var games = await _db.Games.AsNoTracking().OrderBy(g => g.DisplayOrder).ToListAsync(ct);
            var gameId = games.FirstOrDefault(g => g.Slug == game)?.Id;
            var week = ClipService.CurrentWeek;
            var vm = new ClipsViewModel
            {
                Week = week, WeekEnd = ClipService.WeekEnd(week), Sort = sort == "new" ? "new" : null, Game = gameId == null ? null : game,
                Games = games, Options = _clips.Options, MeId = user?.Id, IsStaff = user?.CanModerate == true,
                Clips = await _clips.WeekAsync(week, sort, gameId, ct), LastWinner = await _clips.LatestWinnerAsync(ct), ParentHost = Host
            };
            if (user != null)
            {
                vm.MyVotes = await _clips.MyVotesAsync(user.Id, week, ct);
                vm.VotesLeft = Math.Max(0, _clips.Options.VotesPerWeek - vm.MyVotes.Count);
                vm.MyClips = await _clips.MyClipCountAsync(user.Id, week, ct);
            }
            return View("~/Views/Clips/Index.cshtml", vm);
        }

        // GET /Klipler/Gecmis
        [HttpGet("Gecmis")]
        public async Task<IActionResult> History(CancellationToken ct)
        {
            ViewData["Title"] = L.T("Geçmiş haftaların klipleri");
            return View("~/Views/Clips/History.cshtml", new ClipHistoryViewModel { Weeks = await _clips.HistoryAsync(20, ct), ParentHost = Host });
        }

        // GET /Klipler/{id}
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            var clip = await _clips.LoadAsync(id, ct);
            if (clip == null || (clip.HiddenAt != null && user?.CanModerate != true)) return NotFound();
            ViewData["Title"] = clip.Title;
            ViewData["Description"] = L.T("{0} paylaştı: {1}. Haftanın klibi oylamasına katıl.", clip.User.Username, clip.Title);
            return View("~/Views/Clips/Details.cshtml", new ClipPageViewModel
            {
                Clip = clip, MeId = user?.Id, IsStaff = user?.CanModerate == true, Open = clip.WeekStart == ClipService.CurrentWeek,
                Voted = user != null && await _db.ClipVotes.AnyAsync(v => v.ClipId == id && v.UserId == user.Id, ct), ParentHost = Host
            });
        }

        // POST /Klipler
        [HttpPost("")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Submit(string? url, string? title, int? gameId, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return Redirect($"{Request.PathBase}/Account/Login?returnUrl={Uri.EscapeDataString(Request.PathBase + "/Klipler")}");
            var (err, clip) = await _clips.SubmitAsync(user.Id, url, title, gameId, ct);
            if (err != null)
            {
                TempData["ClipUrl"] = url;
                TempData["ClipTitle"] = title;
                return Back("/Klipler#paylas", err);
            }
            return Back(ClipService.ClipUrl(clip!), null, L.T("Klibin paylaşıldı. Oylama pazar gecesi biter."));
        }

        // POST /Klipler/{id}/Oy  (fetch ile JSON, form ile yönlendirme)
        [HttpPost("{id:int}/Oy")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Vote(int id, string? returnUrl, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            var json = Request.Headers.Accept.ToString().Contains("application/json");
            if (user == null)
                return json ? StatusCode(401, new { error = L.T("Oy vermek için giriş yap.") })
                            : Redirect($"{Request.PathBase}/Account/Login?returnUrl={Uri.EscapeDataString(Request.PathBase + "/Klipler")}");
            var (err, votes, voted, left) = await _clips.ToggleVoteAsync(id, user.Id, ct);
            if (json) return Json(new { error = err, votes, voted, left });
            var back = !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : "/Klipler";
            if (back.StartsWith(Request.PathBase)) back = back[Request.PathBase.Value!.Length..];
            return Back(back, err);
        }

        // POST /Klipler/{id}/Kaldir
        [HttpPost("{id:int}/Kaldir")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Remove(int id, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return Unauthorized();
            var err = await _clips.RemoveAsync(id, user.Id, user.CanModerate, ct);
            return Back("/Klipler", err, L.T("Klip kaldırıldı."));
        }
    }
}
