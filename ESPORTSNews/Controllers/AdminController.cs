using ESPORTSNews.Data;
using ESPORTSNews.Models.Community;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Services.Community;
using ESPORTSNews.Services.Contact;
using ESPORTSNews.Services.Security;
using ESPORTSNews.Services.Esports;
using ESPORTSNews.Services.Live;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CommunityEntity = ESPORTSNews.Models.Community.Community;

namespace ESPORTSNews.Controllers
{
    /// <summary>
    /// Yönetim paneli. Adminler raporları, iletişim mesajlarını ve editör başvurularını inceler, üyeleri susturur;
    /// Süper Adminler ayrıca rol verir, başvuruları onaylar ve topluluk açar. Moderatörler (editör seviyesi)
    /// yalnızca konu açar, panele erişemez.
    /// </summary>
    public class AdminController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CurrentUser _current;
        private readonly CommunityService _community;
        private readonly RoleSecurity _roles;
        private readonly ContactService _contact;
        private readonly AdminSetupState _setup;

        public AdminController(AppDbContext db, CurrentUser current, CommunityService community,
            RoleSecurity roles, ContactService contact, AdminSetupState setup)
        {
            _db = db;
            _current = current;
            _community = community;
            _roles = roles;
            _contact = contact;
            _setup = setup;
        }

        private const string StaffOnly = "Bu sayfa yöneticiler (Admin ve Süper Admin) içindir.";

        // GET /Admin  → raporlar
        public async Task<IActionResult> Index(CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            if (!user.CanModerate) return StatusCode(403, StaffOnly);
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
            if (user?.CanModerate != true) return StatusCode(403);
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
            if (!user.CanModerate) return StatusCode(403, StaffOnly);
            ViewData["Title"] = "Yönetim: Üyeler";
            var query = _db.Users.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(q)) query = query.Where(u => u.Username.Contains(q) || u.FullName.Contains(q));
            var rows = await query.OrderByDescending(u => u.Role).ThenBy(u => u.Username).Take(100)
                .Select(u => new
                {
                    Row = new AdminUserRow
                    {
                        Id = u.Id, Username = u.Username, FullName = u.FullName, Role = u.Role, MutedUntil = u.MutedUntil,
                        EnrollmentDate = u.EnrollmentDate,
                        CommentCount = _db.Comments.Count(c => c.AuthorId == u.Id),
                        PostCount = _db.Posts.Count(p => p.AuthorId == u.Id)
                    },
                    u.RoleSignature
                }).ToListAsync(ct);
            // Ekranda yalnızca imzası tutan rol gösterilir.
            var users = rows.Select(r => { r.Row.Role = _roles.Effective(r.Row.Id, r.Row.Username, r.Row.Role, r.RoleSignature); return r.Row; })
                .OrderByDescending(u => u.Role).ThenBy(u => u.Username).ToList();
            var audits = user.IsSuperAdmin
                ? await _db.RoleAudits.AsNoTracking().Include(a => a.User).Include(a => a.ChangedBy)
                    .OrderByDescending(a => a.CreatedAt).Take(30).ToListAsync(ct)
                : new List<RoleAudit>();
            return View(await BaseAsync(user, ct, vm => { vm.Users = users; vm.Query = q; vm.Audits = audits; }));
        }

        // POST /Admin/SetRole  (yalnızca Süper Admin)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetRole(int userId, UserRole role, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user?.IsSuperAdmin != true) return StatusCode(403, "Rol vermek yalnızca süper admine açıktır.");
            if (!Enum.IsDefined(role)) return BadRequest();
            if (userId == user.Id && role != UserRole.SuperAdmin)
            {
                TempData["AdminMessage"] = "Kendi süper admin rolünü kaldıramazsın.";
                return RedirectToAction(nameof(Users));
            }
            var target = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (target == null) return NotFound();
            await _roles.SetRoleAsync(target, role, user.Id, $"{user.Username} tarafından atandı", ct);
            TempData["AdminMessage"] = $"{target.Username} artık {CommunityDisplay.RoleName(role)}.";
            return RedirectToAction(nameof(Users));
        }

        // POST /Admin/Mute  (Moderatör ve üstü); hours = 0 susturmayı kaldırır
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Mute(int userId, int hours, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user?.CanModerate != true) return StatusCode(403);
            var target = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (target == null) return NotFound();
            if (target.Id == user.Id || _roles.Effective(target.Id, target.Username, target.Role, target.RoleSignature) >= user.Role)
            {
                TempData["AdminMessage"] = "Kendi rolünde ya da üstündeki birini susturamazsın.";
                return RedirectToAction(nameof(Users));
            }
            target.MutedUntil = hours <= 0 ? null : DateTime.UtcNow.AddHours(Math.Min(hours, 24 * 365));
            await _db.SaveChangesAsync(ct);
            TempData["AdminMessage"] = hours <= 0 ? $"{target.Username} susturması kaldırıldı." : $"{target.Username} {hours} saat susturuldu.";
            return RedirectToAction(nameof(Users));
        }

        // GET /Admin/Puanlar?q=  → Pick'em puanları, düzeltme ve hile önlemi (Admin ve üstü)
        [HttpGet("Admin/Puanlar")]
        public async Task<IActionResult> Points(string? q, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            if (!user.CanModerate) return StatusCode(403, StaffOnly);
            ViewData["Title"] = "Yönetim: Puanlar";
            var query = _db.Users.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(q)) query = query.Where(u => u.Username.Contains(q));
            var rows = await query.OrderByDescending(u => u.LoyaltyPoints).ThenBy(u => u.Username).Take(100)
                .Select(u => new AdminPointsRow
                {
                    Id = u.Id, Username = u.Username, Points = u.LoyaltyPoints, BestStreak = u.BestPredictionStreak,
                    Banned = u.PickemBanned, EnrollmentDate = u.EnrollmentDate,
                    Predictions = _db.Predictions.Count(p => p.UserId == u.Id),
                    Correct = _db.Predictions.Count(p => p.UserId == u.Id && p.Status == ESPORTSNews.Models.Pickem.PredictionStatus.Correct)
                }).ToListAsync(ct);
            var tx = await _db.PointTransactions.AsNoTracking().Include(t => t.User)
                .Where(t => string.IsNullOrWhiteSpace(q) || t.User.Username.Contains(q!))
                .OrderByDescending(t => t.CreatedAt).Take(50).ToListAsync(ct);
            return View(await BaseAsync(user, ct, vm => { vm.PointUsers = rows; vm.PointTransactions = tx; vm.Query = q; }));
        }

        // POST /Admin/AdjustPoints  (Admin ve üstü; açıklama zorunlu, deftere yazılır)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AdjustPoints(int userId, int amount, string? note, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user?.CanModerate != true) return StatusCode(403);
            var pickem = HttpContext.RequestServices.GetRequiredService<ESPORTSNews.Services.Pickem.PickemService>();
            var error = await pickem.AdjustAsync(userId, amount, note ?? "", user.Id, ct);
            TempData["AdminMessage"] = error ?? $"Puan düzeltmesi kaydedildi ({(amount > 0 ? "+" : "")}{amount}).";
            return Redirect(Request.PathBase + "/Admin/Puanlar");
        }

        // POST /Admin/PickemBan  (Admin ve üstü): tahmin liginden çıkar / geri al
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PickemBan(int userId, bool banned, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user?.CanModerate != true) return StatusCode(403);
            var target = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (target == null) return NotFound();
            target.PickemBanned = banned;
            await _db.SaveChangesAsync(ct);
            TempData["AdminMessage"] = banned ? $"{target.Username} tahmin liginden çıkarıldı." : $"{target.Username} tahmin ligine geri alındı.";
            return Redirect(Request.PathBase + "/Admin/Puanlar");
        }

        // GET /Admin/Rapor  → tüm dillerin haftalık yayıncı raporu (Admin ve üstü)
        [HttpGet("Admin/Rapor")]
        public async Task<IActionResult> Report(CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            if (!user.CanModerate) return StatusCode(403, StaffOnly);
            ViewData["Title"] = "Yönetim: Yayıncı raporu";
            var reports = HttpContext.RequestServices.GetRequiredService<ESPORTSNews.Services.Reports.StreamReportService>();
            var (from, to) = ESPORTSNews.Services.Reports.StreamReportService.LastWeek(DateTime.UtcNow);
            var report = await reports.BuildAsync(null, from, to, 30, ct);
            return View(await BaseAsync(user, ct, vm => vm.Report = report));
        }

        // GET /Admin/Communities  (yalnızca Admin)
        public async Task<IActionResult> Communities(CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            if (!user.IsSuperAdmin) return StatusCode(403, "Bu sayfa süper admin içindir.");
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
            if (user?.IsSuperAdmin != true) return StatusCode(403);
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

        // GET /Admin/Messages?type=&status=  (Admin ve üstü)
        public async Task<IActionResult> Messages(ContactType? type, ContactStatus? status, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            if (!user.CanModerate) return StatusCode(403, StaffOnly);
            ViewData["Title"] = "Yönetim: Mesajlar ve başvurular";
            var query = _db.ContactMessages.AsNoTracking().Include(m => m.User).Include(m => m.ReviewedBy).AsQueryable();
            if (type != null) query = query.Where(m => m.Type == type);
            query = status != null ? query.Where(m => m.Status == status)
                : query.Where(m => m.Status == ContactStatus.New || m.Status == ContactStatus.InReview);
            var list = await query.OrderBy(m => m.Status).ThenByDescending(m => m.CreatedAt).Take(200).ToListAsync(ct);
            return View(await BaseAsync(user, ct, vm => { vm.ContactMessages = list; vm.MessageType = type; vm.MessageStatus = status; }));
        }

        // POST /Admin/Review
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Review(int id, ContactStatus status, string? note, string? returnUrl, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user?.CanModerate != true) return StatusCode(403);
            if (!Enum.IsDefined(status)) return BadRequest();
            TempData["AdminMessage"] = await _contact.ReviewAsync(id, status, note, user, ct);
            return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl) : RedirectToAction(nameof(Messages));
        }

        // GET /Admin/Kurulum  → ilk süper admin (yalnızca hiç süper admin yokken açık)
        [HttpGet("Admin/Kurulum")]
        public async Task<IActionResult> Setup(CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            if (!_setup.IsOpen || await _roles.HasSuperAdminAsync(ct)) return NotFound();
            ViewData["Title"] = "Süper admin kurulumu";
            ViewBag.Error = TempData["SetupError"] as string;
            return View("Setup", user);
        }

        [HttpPost("Admin/Kurulum")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Setup(string? code, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            if (!_setup.IsOpen || await _roles.HasSuperAdminAsync(ct)) return NotFound();
            if (!_setup.TryConsume(code))
            {
                TempData["SetupError"] = "Kod hatalı. 5 hatalı denemede yeni kod üretilir (sunucu konsoluna bakın).";
                return RedirectToAction(nameof(Setup));
            }
            var target = await _db.Users.FirstAsync(u => u.Id == user.Id, ct);
            await _roles.SetRoleAsync(target, UserRole.SuperAdmin, null, "İlk kurulum kodu ile", ct);
            TempData["AdminMessage"] = "Artık süper adminsin. Diğer rolleri Üyeler sekmesinden verebilirsin.";
            return RedirectToAction(nameof(Users));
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
                OpenMessages = await _db.ContactMessages.CountAsync(m => m.Status == ContactStatus.New || m.Status == ContactStatus.InReview, ct),
                OpenApplications = await _db.ContactMessages.CountAsync(m => m.Type == ContactType.EditorApplication
                    && (m.Status == ContactStatus.New || m.Status == ContactStatus.InReview), ct),
                Message = TempData["AdminMessage"] as string
            };
            fill(vm);
            return vm;
        }
    }
}
