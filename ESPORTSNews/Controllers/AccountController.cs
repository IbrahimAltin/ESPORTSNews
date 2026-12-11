using Microsoft.AspNetCore.Mvc;
using ESPORTSNews.Models;
using ESPORTSNews.Services;
using ESPORTSNews.Services.Live;
using ESPORTSNews.Services.Security;

namespace ESPORTSNews.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserService _userService;
        private readonly LoginThrottle _throttle;
        private readonly CurrentUser _current;

        public AccountController(UserService userService, LoginThrottle throttle, CurrentUser current)
        {
            _userService = userService;
            _throttle = throttle;
            _current = current;
        }

        /// <summary>Yalnızca site içi dönüş adresleri kabul edilir (açık yönlendirme yok).</summary>
        private string? SafeReturn(string? returnUrl) =>
            !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) && !returnUrl.Contains("/Account/", StringComparison.OrdinalIgnoreCase)
                ? returnUrl : null;

        private IActionResult GoBack(string? returnUrl) =>
            SafeReturn(returnUrl) is { } r ? LocalRedirect(r) : Redirect(Request.PathBase + "/");

        /// <summary>Form, sayfadaki giriş penceresinden (fetch) gönderildi mi?</summary>
        private bool FromModal => Request.Headers.XRequestedWith == "fetch";

        /// <summary>Başarılı giriş/kayıt: pencereden geldiyse gidilecek adres JSON ile döner (sayfa kendisi yönlenir).</summary>
        private IActionResult Done(string? returnUrl) =>
            FromModal ? Json(new { redirect = SafeReturn(returnUrl) ?? Request.PathBase + "/" }) : GoBack(returnUrl);

        [HttpGet]
        public IActionResult Login(string? returnUrl)
        {
            if (_current.Username != null) return GoBack(returnUrl);
            ViewData["Title"] = L.T("Giriş Yap");
            return View(new LoginForm { ReturnUrl = SafeReturn(returnUrl) });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginForm form, string? password)
        {
            ViewData["Title"] = L.T("Giriş Yap");
            form.ReturnUrl = SafeReturn(form.ReturnUrl);
            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

            if (_throttle.BlockedMinutes(ip, form.Identifier) is int minutes)
            {
                form.Error = L.T("Çok fazla hatalı deneme. {0} dakika sonra tekrar dene.", minutes);
                return View(form);
            }

            var user = await _userService.Authenticate(form.Identifier ?? "", password ?? "");
            if (user == null)
            {
                _throttle.Fail(ip, form.Identifier);
                form.Error = L.T("E-posta, kullanıcı adı, telefon ya da şifre hatalı.");
                return View(form);
            }

            _throttle.Success(form.Identifier);
            HttpContext.Session.Clear();
            HttpContext.Session.SetString("Username", user.Username);
            TempData["SuccessMessage"] = L.T("Başarıyla hesaba giriş yapıldı!");
            return Done(form.ReturnUrl);
        }

        [HttpGet]
        public IActionResult Register(string? returnUrl)
        {
            if (_current.Username != null) return GoBack(returnUrl);
            ViewData["Title"] = L.T("Kayıt Ol");
            return View(new RegisterForm { ReturnUrl = SafeReturn(returnUrl) });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterForm form)
        {
            ViewData["Title"] = L.T("Kayıt Ol");
            form.ReturnUrl = SafeReturn(form.ReturnUrl);
            var (user, errors) = await _userService.RegisterAsync(form);
            if (user == null)
            {
                form.Errors = errors;
                form.Password = form.ConfirmPassword = null;
                return View(form);
            }

            // Kayıttan sonra doğrudan oturum açılır.
            HttpContext.Session.Clear();
            HttpContext.Session.SetString("Username", user.Username);
            TempData["SuccessMessage"] = L.T("Hoş geldin, {0}! Hesabın oluşturuldu.", user.Username);
            return Done(form.ReturnUrl);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return Redirect(Request.PathBase + "/");
        }
    }
}
