namespace ESPORTSNews.Services.I18n
{
    /// <summary>
    /// Görünüm dışındaki kodlar (servisler, denetleyiciler, yardımcılar) için çeviri kısayolu.
    /// <list type="bullet">
    /// <item><c>L.T("Maç bulunamadı.")</c>: isteğin diliyle çevirir (istek yoksa Türkçe).</item>
    /// <item><c>L.For(user.PreferredLanguage, "Maç başladı: {0}", vs)</c>: belirli bir kullanıcının diliyle (bildirimler, push).</item>
    /// <item><c>L.Key("Çaylak")</c>: metni değiştirmeden döndürür; yalnızca çeviri aracının anahtarı bulması içindir.
    /// Veritabanına ya da sabit listelere Türkçe yazılan, görünümde <c>@T[...]</c> ile çevrilen metinlerde kullanılır.</item>
    /// </list>
    /// Anahtar her zaman Türkçe metnin kendisidir; <c>dotnet run -- i18n sync</c> bu çağrıları tarar.
    /// </summary>
    public static class L
    {
        private static IHttpContextAccessor? _http;
        private static TranslationStore? _store;

        public static void Init(IServiceProvider services)
        {
            _http = services.GetRequiredService<IHttpContextAccessor>();
            _store = services.GetRequiredService<TranslationStore>();
        }

        /// <summary>İsteğin dili; istek dışında Türkçe.</summary>
        public static string Lang => _http?.HttpContext?.Items[LanguageMiddleware.ItemKey] as string ?? SiteLanguages.Default;

        public static string T(string key, params object?[] args) => For(Lang, key, args);

        public static string For(string? lang, string key, params object?[] args)
        {
            var code = _store != null && _store.IsEnabled(lang) ? lang! : SiteLanguages.Default;
            var text = code != SiteLanguages.Default && _store!.MapOf(code).TryGetValue(key, out var v) ? v : key;
            return args.Length == 0 ? text : string.Format(SiteLanguages.CultureOf(code), text, args);
        }

        public static string Key(string key) => key;
    }
}
