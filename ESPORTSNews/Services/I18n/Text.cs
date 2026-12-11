using System.Globalization;
using Microsoft.AspNetCore.Html;

namespace ESPORTSNews.Services.I18n
{
    /// <summary>
    /// Görünümlerde ve servislerde metin çevirisi: <c>@T["Canlı maçlar"]</c>, <c>@T["{0} yayıncı", n]</c>.
    /// Dil, isteğin dilidir (<see cref="LanguageMiddleware"/>); istek dışında <see cref="For"/> ile belirli dil seçilir.
    /// </summary>
    public class Text
    {
        private readonly TranslationStore _store;
        private readonly IHttpContextAccessor _http;

        public Text(TranslationStore store, IHttpContextAccessor http)
        {
            _store = store;
            _http = http;
        }

        /// <summary>İsteğin dili (ör. "tr", "en").</summary>
        public string Lang => _http.HttpContext?.Items[LanguageMiddleware.ItemKey] as string ?? SiteLanguages.Default;

        public string this[string key] => Translate(Lang, key);

        public string this[string key, params object?[] args] =>
            string.Format(SiteLanguages.CultureOf(Lang), Translate(Lang, key), args);

        /// <summary>Çeviride HTML (ör. &lt;b&gt;) bulunan güvenilir, sabit metinler için.</summary>
        public IHtmlContent Html(string key, params object?[] args) =>
            new HtmlString(args.Length == 0 ? Translate(Lang, key) : string.Format(SiteLanguages.CultureOf(Lang), Translate(Lang, key), args));

        /// <summary>İstekten bağımsız çeviri (bildirim, push, e-posta gibi kullanıcının kendi diliyle giden metinler).</summary>
        public string For(string? lang, string key, params object?[] args)
        {
            var code = _store.IsEnabled(lang) ? lang! : SiteLanguages.Default;
            var text = Translate(code, key);
            return args.Length == 0 ? text : string.Format(SiteLanguages.CultureOf(code), text, args);
        }

        private string Translate(string lang, string key) =>
            lang != SiteLanguages.Default && _store.MapOf(lang).TryGetValue(key, out var value) ? value : key;

        /// <summary>Sayfaya gömülecek JS sözlüğü: yalnızca tarayıcıda kullanılan ve bu dilde çevirisi olan anahtarlar.</summary>
        public IReadOnlyDictionary<string, string> JsDictionary()
        {
            if (Lang == SiteLanguages.Default) return new Dictionary<string, string>();
            var map = _store.MapOf(Lang);
            return _store.JsKeys.Where(map.ContainsKey).ToDictionary(k => k, k => map[k]);
        }

        public CultureInfo Culture => SiteLanguages.CultureOf(Lang);
    }
}
