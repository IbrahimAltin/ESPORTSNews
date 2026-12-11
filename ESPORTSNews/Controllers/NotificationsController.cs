using ESPORTSNews.Data;
using ESPORTSNews.Services.Live;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Controllers
{
    /// <summary>Site içi bildirimler (Faz 4).</summary>
    public class NotificationsController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CurrentUser _user;

        public NotificationsController(AppDbContext db, CurrentUser user)
        {
            _db = db;
            _user = user;
        }

        // GET: /Notifications
        public async Task<IActionResult> Index(CancellationToken ct)
        {
            var userId = await _user.GetIdAsync(ct);
            if (userId == null) return RedirectToAction("Login", "Account");
            ViewData["Title"] = L.T("Bildirimler");
            var list = await _db.Notifications.Where(n => n.UserId == userId)
                .OrderByDescending(n => n.CreatedAt).Take(50).ToListAsync(ct);
            return View(list);
        }

        // GET: /Notifications/Open/5  → okundu işaretle ve ilgili sayfaya git
        public async Task<IActionResult> Open(long id, CancellationToken ct)
        {
            var userId = await _user.GetIdAsync(ct);
            if (userId == null) return RedirectToAction("Login", "Account");
            var n = await _db.Notifications.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId, ct);
            if (n == null) return RedirectToAction(nameof(Index));
            n.ReadAt ??= DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return Url.IsLocalUrl(n.Url) ? LocalRedirect(Request.PathBase + n.Url!) : RedirectToAction(nameof(Index));
        }

        // POST: /Notifications/MarkAllRead
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAllRead(CancellationToken ct)
        {
            var userId = await _user.GetIdAsync(ct);
            if (userId == null) return RedirectToAction("Login", "Account");
            var now = DateTime.UtcNow;
            await _db.Notifications.Where(n => n.UserId == userId && n.ReadAt == null)
                .ExecuteUpdateAsync(u => u.SetProperty(n => n.ReadAt, now), ct);
            return RedirectToAction(nameof(Index));
        }
    }
}
