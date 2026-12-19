using System.Diagnostics;
using ESPORTSNews.Data;
using ESPORTSNews.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;

namespace ESPORTSNews.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly AppDbContext _db;

        public HomeController(ILogger<HomeController> logger, AppDbContext db)
        {
            _logger = logger;
            _db = db;
        }

        public async Task<IActionResult> Index(CancellationToken ct)
        {
            // Ana sayfanın en üstündeki kaydırmalı haber şeridi
            ViewBag.News = await _db.NewsArticles.AsNoTracking().Include(n => n.Game).Where(n => !n.IsHidden)
                .OrderByDescending(n => n.PublishedAt).Take(12).ToListAsync(ct);
            // Topluluk turnuvaları (Faz 10d): yalnızca kayıtta ya da devam eden bir turnuva varken gösterilir.
            var arena = await _db.ArenaTournaments.AsNoTracking().Include(t => t.Game)
                .Where(t => t.Status == ESPORTSNews.Models.Arena.ArenaTournamentStatus.Registration
                            || t.Status == ESPORTSNews.Models.Arena.ArenaTournamentStatus.RegistrationClosed
                            || t.Status == ESPORTSNews.Models.Arena.ArenaTournamentStatus.Running)
                .OrderBy(t => t.Status == ESPORTSNews.Models.Arena.ArenaTournamentStatus.Running ? 0 : 1).ThenBy(t => t.StartsAt)
                .Take(3).ToListAsync(ct);
            var ids = arena.Select(t => t.Id).ToList();
            ViewBag.ArenaTournaments = arena;
            ViewBag.ArenaTeamCounts = await _db.ArenaEntries
                .Where(e => ids.Contains(e.TournamentId) && e.Status == ESPORTSNews.Models.Arena.ArenaEntryStatus.Registered)
                .GroupBy(e => e.TournamentId).Select(g => new { g.Key, C = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.C, ct);
            // Haftanın klibi (Faz 11a-3): son sonuçlanan haftanın kazananı, en fazla 2 hafta öne çıkar.
            var since = ESPORTSNews.Services.Community.ClipService.CurrentWeek.AddDays(-14);
            ViewBag.ClipWinner = await _db.Clips.AsNoTracking().Include(c => c.User).Include(c => c.Game)
                .Where(c => c.Rank == 1 && c.HiddenAt == null && c.WeekStart >= since).OrderByDescending(c => c.WeekStart).FirstOrDefaultAsync(ct);
            ViewData["ParentHost"] = Request.Host.Host;
            // Quiz gecesi (Faz 11a-4): canlıysa ya da 3 gün içinde başlıyorsa.
            ViewBag.NextQuiz = await HttpContext.RequestServices.GetRequiredService<ESPORTSNews.Services.Community.QuizService>().NextAsync(ct);
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
