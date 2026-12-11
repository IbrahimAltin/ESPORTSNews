using ESPORTSNews.Services.I18n;
using Microsoft.AspNetCore.Mvc;

namespace ESPORTSNews.Controllers
{
    /// <summary>Dil menüsü: seçimi bir yıl hatırlar ve aynı sayfanın o dildeki adresine gider.</summary>
    public class LanguageController : Controller
    {
        private readonly TranslationStore _store;
        private readonly ESPORTSNews.Services.UserService _users;

        public LanguageController(TranslationStore store, ESPORTSNews.Services.UserService users)
        {
            _store = store;
            _users = users;
        }

        [HttpGet("/dil/{code}")]
        public async Task<IActionResult> Set(string code, string? r)
        {
            if (!_store.IsEnabled(code)) return NotFound();
            var username = HttpContext.Session.GetString("Username");
            if (!string.IsNullOrEmpty(username)) await _users.SetLanguageAsync(username, code);
            Response.Cookies.Append(SiteLanguages.CookieName, code, new CookieOptions
            {
                Path = "/", MaxAge = TimeSpan.FromDays(365), SameSite = SameSiteMode.Lax, IsEssential = true, HttpOnly = false,
                Secure = Request.IsHttps
            });
            var target = r != null && r.StartsWith('/') && !r.StartsWith("//") && !r.StartsWith("/\\") ? r : "/";
            return LocalRedirect(code == SiteLanguages.Default ? target : $"/{code}{target}");
        }
    }
}
