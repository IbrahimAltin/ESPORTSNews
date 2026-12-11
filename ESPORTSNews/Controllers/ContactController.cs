using ESPORTSNews.Data;
using ESPORTSNews.Models.Community;
using ESPORTSNews.Services.Contact;
using ESPORTSNews.Services.Live;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Controllers
{
    public class ContactViewModel
    {
        public ContactForm Form { get; set; } = new();
        public SessionUser? User { get; set; }
        public ContactMessage? PendingApplication { get; set; }
        public string? Error { get; set; }
        public string? Success { get; set; }
    }

    /// <summary>İletişim sayfası: genel mesajlar ve topluluk editörü (Moderatör) başvuruları.</summary>
    public class ContactController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CurrentUser _current;
        private readonly ContactService _contact;

        public ContactController(AppDbContext db, CurrentUser current, ContactService contact)
        {
            _db = db;
            _current = current;
            _contact = contact;
        }

        // GET /Contact  ve  /Iletisim
        [HttpGet("Contact")]
        [HttpGet("Iletisim")]
        public async Task<IActionResult> Index(ContactType? type, CancellationToken ct)
        {
            var vm = await BuildAsync(new ContactForm { Type = type ?? ContactType.General }, ct);
            vm.Success = TempData["ContactSuccess"] as string;
            return View(vm);
        }

        [HttpPost("Contact")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Send(ContactForm form, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            var error = await _contact.SubmitAsync(form, user, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
            if (error == null)
            {
                TempData["ContactSuccess"] = form.Type == ContactType.EditorApplication
                    ? L.T("Başvurunuz alındı. Sonucu bildirim olarak göreceksiniz.")
                    : L.T("Mesajınız alındı. En kısa sürede e-postayla dönüş yapacağız.");
                return Redirect(Request.PathBase + "/Contact" + (form.Type == ContactType.EditorApplication ? "?type=EditorApplication" : ""));
            }
            var vm = await BuildAsync(form, ct);
            vm.Error = error;
            return View("Index", vm);
        }

        private async Task<ContactViewModel> BuildAsync(ContactForm form, CancellationToken ct)
        {
            ViewData["Title"] = L.T("İletişim");
            var user = await _current.GetAsync(ct);
            var vm = new ContactViewModel { Form = form, User = user };
            if (user != null)
            {
                var u = await _db.Users.AsNoTracking().Where(x => x.Id == user.Id)
                    .Select(x => new { x.FullName, x.Email }).FirstOrDefaultAsync(ct);
                form.Name ??= u?.FullName;
                form.Email ??= u?.Email;
                vm.PendingApplication = await _contact.PendingApplicationAsync(user.Id, ct);
            }
            return vm;
        }
    }
}
