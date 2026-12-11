using ESPORTSNews.Services.Live;
using ESPORTSNews.Services.Reports;
using Microsoft.AspNetCore.Mvc;

namespace ESPORTSNews.Controllers
{
    /// <summary>
    /// Haftalık yayıncı izlenme raporu (Faz 9). Kullanıcı kendi bölgesinin raporunu görür:
    /// konum izni verdiyse ülkesi, yoksa tarayıcı dili; elle de değiştirebilir. Konum sunucuya gönderilmez,
    /// yalnızca seçilen dil bir çerezde saklanır.
    /// </summary>
    public class ReportController : Controller
    {
        public const string LanguageCookie = "es-report-lang";
        private readonly StreamReportService _reports;
        private readonly CurrentUser _current;

        public ReportController(StreamReportService reports, CurrentUser current)
        {
            _reports = reports;
            _current = current;
        }

        // GET /Rapor?lang=tr  |  /Rapor?country=TR  |  /Rapor (çerez, yoksa tarayıcı dili)
        [HttpGet("/Rapor")]
        [HttpGet("/Report")]
        public async Task<IActionResult> Index(string? lang, string? country, string? source, CancellationToken ct)
        {
            var (from, to) = StreamReportService.LastWeek(DateTime.UtcNow);
            var available = await _reports.AvailableLanguagesAsync(from, to, ct);

            string? chosen = Languages.Normalize(lang) ?? Languages.ForCountry(country);
            var how = chosen == null ? null : !string.IsNullOrEmpty(country) ? "konum" : source == "auto" ? "dil" : "seçim";
            if (chosen != null)
            {
                Response.Cookies.Append(LanguageCookie, chosen, new CookieOptions
                {
                    MaxAge = TimeSpan.FromDays(180), HttpOnly = false, SameSite = SameSiteMode.Lax, IsEssential = true
                });
            }
            chosen ??= Languages.Normalize(Request.Cookies[LanguageCookie]);
            how ??= chosen != null ? "kayıtlı" : null;
            if (chosen == null)
            {
                chosen = Languages.Normalize(Request.Headers.AcceptLanguage.ToString().Split(',').FirstOrDefault()) ?? "tr";
                how = "tarayıcı dili";
            }

            ViewData["Title"] = L.T("Haftalık yayıncı raporu");
            var report = await _reports.BuildAsync(chosen, from, to, 25, ct);
            ViewBag.Available = available;
            ViewBag.How = how;
            ViewBag.Country = country?.ToUpperInvariant();
            ViewBag.HasSavedChoice = Request.Cookies.ContainsKey(LanguageCookie) || !string.IsNullOrEmpty(lang) || !string.IsNullOrEmpty(country);
            ViewBag.IsStaff = (await _current.GetAsync(ct))?.CanModerate == true;
            return View(report);
        }

        // GET /api/v1/reports/streamers?lang=tr&top=25
        [HttpGet("/api/v1/reports/streamers")]
        public async Task<IActionResult> Api(string? lang, int top = 25, CancellationToken ct = default)
        {
            var (from, to) = StreamReportService.LastWeek(DateTime.UtcNow);
            var r = await _reports.BuildAsync(lang, from, to, Math.Clamp(top, 1, 100), ct);
            return Json(new
            {
                language = r.Language, from = r.From, to = r.To, r.Streamers, r.PeakViewers, r.ViewerHours, r.Hours,
                top = r.Top.Select(s => new { s.Name, s.Channel, platform = s.Platform.ToString(), s.Url, s.Game, s.PeakViewers, s.AvgViewers, s.Hours, s.ViewerHours }),
                games = r.Games, languages = r.Languages
            });
        }
    }
}
