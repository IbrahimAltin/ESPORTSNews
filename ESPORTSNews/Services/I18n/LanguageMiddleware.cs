using System.Globalization;
using Microsoft.Net.Http.Headers;

namespace ESPORTSNews.Services.I18n
{
    /// <summary>
    /// İsteğin dilini belirler (Faz 9c):
    /// 1. Adres öneki (/en/..., /ru/...): o dil. Önek PathBase'e taşınır; böylece Url.Action, asp-* ve "~/" bağlantıları
    ///    kendiliğinden aynı dilde kalır.
    /// 2. Öneksiz adres Türkçedir. Sayfa gezintisinde (GET, tarayıcıda açılan sayfa) kullanıcının seçtiği dil (çerez) ya da
    ///    seçim yoksa tarayıcı/işletim sistemi dili Türkçe değilse ilgili öneke yönlendirilir. Desteklenmeyen dillerde İngilizce.
    /// API, SignalR ve dosya istekleri yönlendirilmez.
    /// </summary>
    public class LanguageMiddleware
    {
        public const string ItemKey = "es-lang";
        private static readonly string[] SkipPrefixes = { "/api", "/hubs", "/swagger", "/dil", "/Push", "/Sidebar", "/manifest.webmanifest", "/sw.js" };
        private readonly RequestDelegate _next;

        public LanguageMiddleware(RequestDelegate next) => _next = next;

        public async Task InvokeAsync(HttpContext ctx, TranslationStore store)
        {
            var path = ctx.Request.Path.Value ?? "/";
            var lang = SiteLanguages.Default;

            var seg = path.Length > 1 ? path[1..].Split('/', 2)[0] : "";
            var prefixed = seg.Length is 2 && seg != SiteLanguages.Default && store.IsEnabled(seg.ToLowerInvariant()) && seg == seg.ToLowerInvariant();
            if (prefixed)
            {
                lang = seg;
                var rest = path.Length > seg.Length + 1 ? path[(seg.Length + 1)..] : "";
                if (rest.Length == 0)
                {
                    // "/en" -> "/en/" (göreli bağlantılar ve önbellek için tek bir adres)
                    ctx.Response.Redirect($"{ctx.Request.PathBase}/{lang}/{ctx.Request.QueryString}", permanent: true);
                    return;
                }
                ctx.Request.PathBase = ctx.Request.PathBase.Add("/" + lang);
                ctx.Request.Path = rest;
            }
            else if (IsPageNavigation(ctx, path))
            {
                var preferred = Preferred(ctx, store);
                if (preferred != SiteLanguages.Default)
                {
                    ctx.Response.Headers.Vary = "Accept-Language, Cookie";
                    ctx.Response.Redirect($"{ctx.Request.PathBase}/{preferred}{path}{ctx.Request.QueryString}");
                    return;
                }
            }

            ctx.Items[ItemKey] = lang;
            var culture = SiteLanguages.CultureOf(lang);
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
            ctx.Response.Headers.ContentLanguage = lang;
            await _next(ctx);
        }

        /// <summary>Kullanıcının tercih ettiği etkin dil: çerez, yoksa Accept-Language; hiçbiri yoksa Türkçe (arama motorları dahil).</summary>
        public static string Preferred(HttpContext ctx, TranslationStore store)
        {
            var cookie = ctx.Request.Cookies[SiteLanguages.CookieName];
            if (cookie != null) return store.IsEnabled(cookie) ? cookie : SiteLanguages.Default;

            var header = ctx.Request.GetTypedHeaders().AcceptLanguage;
            if (header == null || header.Count == 0) return SiteLanguages.Default;
            foreach (var item in header.OrderByDescending(h => h.Quality ?? 1))
            {
                var code = item.Value.Value?.Split('-')[0].ToLowerInvariant();
                if (code == "*" ) break;
                if (store.IsEnabled(code)) return code!;
            }
            return store.IsEnabled(SiteLanguages.Fallback) ? SiteLanguages.Fallback : SiteLanguages.Default;
        }

        private static bool IsPageNavigation(HttpContext ctx, string path)
        {
            if (!HttpMethods.IsGet(ctx.Request.Method)) return false;
            if (Path.HasExtension(path)) return false;
            if (SkipPrefixes.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase))) return false;
            var mode = ctx.Request.Headers["Sec-Fetch-Mode"].ToString();
            if (mode.Length > 0) return mode == "navigate";
            return ctx.Request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase);
        }
    }
}
