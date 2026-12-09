using ESPORTSNews.Data;
using ESPORTSNews.Models.Community;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Services.Community;
using ESPORTSNews.Services.Esports;
using ESPORTSNews.Services.Live;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CommunityEntity = ESPORTSNews.Models.Community.Community;

namespace ESPORTSNews.Controllers
{
    /// <summary>
    /// Yönetim paneli (Faz 5). Moderatörler raporları inceler ve üyeleri susturur;
    /// Adminler ayrıca rol verir ve topluluk açar.
    /// </summary>
    public class AdminController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CurrentUser _current;
        private readonly CommunityService _community;

        public AdminController(AppDbContext db, CurrentUser current, CommunityService community)
        {
            _db = db;
            _current = current;
            _community = community;
        }

        // GET /Admin  → raporlar
        public async Task<IActionResult> Index(CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            if (!user.IsModerator) return StatusCode(403, "Bu sayfa moderatörler içindir.");
            ViewData["Title"] = "Yönetim: Raporlar";

            var open = await _db.Reports.AsNoTracking().Include(r => r.Reporter)
                .Where(r => r.ResolvedAt == null).OrderBy(r => r.CreatedAt).Take(200).ToListAsync(ct);
            var rows = new List<AdminReportRow>();
            foreach (var g in open.GroupBy(r => (r.TargetType, r.TargetId)))
            {
                var r = g.First();
                var row = new AdminReportRow { Report = r, ReporterName = string.Join(", ", g.Select(x => x.Reporter.Username).Distinct()), SameTargetCount = g.Count() };
                row.Report.Reason = string.Join(" · ", g.Select(x => x.Reason).Distinct());
                if (r.TargetType == ReportTarget.Post)
                {
                    var p = await _db.Posts.AsNoTracking().Include(x => x.Author).FirstOrDefaultAsync(x => x.Id == r.TargetId, ct);
                    if (p != null) { row.TargetTitle = p.Title; row.TargetText = ContentFormatter.Excerpt(p.Body, 300); row.TargetAuthor = p.Author.Username; row.Url = $"/Community/Post/{p.Id}"; row.TargetHidden = p.IsHidden; }
                }
                else
                {
                    var c = await _db.Comments.AsNoTracking().Include(x => x.Author).Include(x => x.Post).FirstOrDefaultAsync(x => x.Id == r.TargetId, ct);
                    if (c != null) { row.TargetTitle = "Yorum · " + c.Post.Title; row.TargetText = c.IsDeleted ? "(silindi)" : ContentFormatter.Excerpt(c.Body, 300); row.TargetAuthor = c.Author.Username; row.Url = $"/Community/Post/{c.PostId}#yorum-{c.Id}"; row.TargetHidden = c.IsHidden; }
                }
                rows.Add(row);
            }
            return View(await BaseAsync(user, ct, vm => vm.Reports = rows));
        }

        // POST /Admin/Resolve
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Resolve(ReportTarget target, int targetId, bool hide, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user?.IsModerator != true) return StatusCode(403);
            if (hide)
            {
                if (target == ReportTarget.Post) await _community.SetPostFlagsAsync(targetId, true, null, null, ct);
                else await _community.SetCommentHiddenAsync(targetId, true, ct);
            }
            var now = DateTime.UtcNow;
            await _db.Reports.Where(r => r.TargetType == target && r.TargetId == targetId && r.ResolvedAt == null)
                .ExecuteUpdateAsync(u => u.SetProperty(r => r.ResolvedAt, now).SetProperty(r => r.ResolvedById, user.Id)
                    .SetProperty(r => r.Resolution, hide ? "gizlendi" : "reddedildi"), ct);
            TempData["AdminMessage"] = hide ? "İçerik gizlendi, rapor kapatıldı." : "Rapor reddedildi.";
            return RedirectToAction(nameof(Index));
        }

        // GET /Admin/Users?q=
        public async Task<IActionResult> Users(string? q, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            if (!user.IsModerator) return StatusCode(403, "Bu sayfa moderatörler içindir.");
            ViewData["Title"] = "Yönetim: Üyeler";
            var query = _db.Users.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(q)) query = query.Where(u => u.Username.Contains(q) || u.FullName.Contains(q));
            var users = await query.OrderByDescending(u => u.Role).ThenBy(u => u.Username).Take(100)
                .Select(u => new AdminUserRow
                {
                    Id = u.Id, Username = u.Username, FullName = u.FullName, Role = u.Role, MutedUntil = u.MutedUntil,
                    EnrollmentDate = u.EnrollmentDate,
                    CommentCount = _db.Comments.Count(c => c.AuthorId == u.Id),
                    PostCount = _db.Posts.Count(p => p.AuthorId == u.Id)
                }).ToListAsync(ct);
            return View(await BaseAsync(user, ct, vm => { vm.Users = users; vm.Query = q; }));
        }

        // POST /Admin/SetRole  (yalnızca Admin)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetRole(int userId, UserRole role, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user?.IsAdmin != true) return StatusCode(403, "Rol vermek için Admin olmalısın.");
            if (userId == user.Id && role != UserRole.Admin)
            {
                TempData["AdminMessage"] = "Kendi Admin rolünü kaldıramazsın.";
                return RedirectToAction(nameof(Users));
            }
            var target = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (target == null) return NotFound();
            target.Role = role;
            _db.Notifications.Add(new Notification
            {
                UserId = target.Id, Type = NotificationType.Moderation,
                Title = $"Rolün güncellendi: {CommunityDisplay.RoleName(role)}",
                Body = role >= UserRole.Editor ? "Artık toplulukta konu açabilirsin." : null,
                Url = "/Community"
            });
            await _db.SaveChangesAsync(ct);
            TempData["AdminMessage"] = $"{target.Username} artık {CommunityDisplay.RoleName(role)}.";
            return RedirectToAction(nameof(Users));
        }

        // POST /Admin/Mute  (Moderatör ve üstü); hours = 0 susturmayı kaldırır
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Mute(int userId, int hours, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user?.IsModerator != true) return StatusCode(403);
            var target = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (target == null) return NotFound();
            if (target.Id == user.Id || target.Role >= user.Role)
            {
                TempData["AdminMessage"] = "Kendi rolünde ya da üstündeki birini susturamazsın.";
                return RedirectToAction(nameof(Users));
            }
            target.MutedUntil = hours <= 0 ? null : DateTime.UtcNow.AddHours(Math.Min(hours, 24 * 365));
            await _db.SaveChangesAsync(ct);
            TempData["AdminMessage"] = hours <= 0 ? $"{target.Username} susturması kaldırıldı." : $"{target.Username} {hours} saat susturuldu.";
            return RedirectToAction(nameof(Users));
        }

        // GET /Admin/Communities  (yalnızca Admin)
        public async Task<IActionResult> Communities(CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            if (!user.IsAdmin) return StatusCode(403, "Bu sayfa Adminler içindir.");
            ViewData["Title"] = "Yönetim: Topluluklar";
            var communities = await _community.GetCommunitiesAsync(ct);
            var games = await _db.Games.AsNoTracking().OrderBy(g => g.DisplayOrder).ToListAsync(ct);
            return View(await BaseAsync(user, ct, vm => { vm.Communities = communities; vm.Games = games; }));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveCommunity(int? id, string name, string? slug, string? description, int? gameId, int displayOrder, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user?.IsAdmin != true) return StatusCode(403);
            name = (name ?? "").Trim();
            slug = Slug.From(string.IsNullOrWhiteSpace(slug) ? name : slug);
            if (name.Length < 2 || slug.Length < 2)
            {
                TempData["AdminMessage"] = "Ad en az 2 karakter olmalı.";
                return RedirectToAction(nameof(Communities));
            }
            if (await _db.Communities.AnyAsync(c => c.Slug == slug && c.Id != id, ct))
            {
                TempData["AdminMessage"] = $"\"{slug}\" adresi kullanımda.";
                return RedirectToAction(nameof(Communities));
            }
            var c = id == null ? null : await _db.Communities.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (c == null) { c = new CommunityEntity(); _db.Communities.Add(c); }
            c.Name = name; c.Slug = slug; c.Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
            c.GameId = gameId; c.DisplayOrder = displayOrder;
            await _db.SaveChangesAsync(ct);
            TempData["AdminMessage"] = $"{c.Name} kaydedildi.";
            return RedirectToAction(nameof(Communities));
        }

        private async Task<AdminViewModel> BaseAsync(SessionUser user, CancellationToken ct, Action<AdminViewModel> fill)
        {
            var vm = new AdminViewModel
            {
                User = user,
                OpenReports = await _db.Reports.Where(r => r.ResolvedAt == null).Select(r => new { r.TargetType, r.TargetId }).Distinct().CountAsync(ct),
                UserCount = await _db.Users.CountAsync(ct),
                PostCount = await _db.Posts.CountAsync(ct),
                CommentCount = await _db.Comments.CountAsync(ct),
                Message = TempData["AdminMessage"] as string
            };
            fill(vm);
            return vm;
        }
    }
}
