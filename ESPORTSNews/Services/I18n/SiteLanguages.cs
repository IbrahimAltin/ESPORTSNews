using System.Globalization;

namespace ESPORTSNews.Services.I18n
{
    public record LanguageInfo(string Code, string Culture, string NativeName, string TurkishName);

    /// <summary>
    /// Sitenin dilleri (Faz 9c). Türkçe ana dildir ve kök adreste durur; diğerleri /en/, /ru/ ... önekiyle açılır.
    /// Bir dil, <c>Resources/i18n/{kod}.json</c> çeviri dosyası olduğunda etkinleşir.
    /// </summary>
    public static class SiteLanguages
    {
        public const string Default = "tr";
        public const string Fallback = "en";
        public const string CookieName = "es-lang";

        /// <summary>Planlanan tüm diller (sıra dil menüsündeki sıradır).</summary>
        public static readonly IReadOnlyList<LanguageInfo> All = new[]
        {
            new LanguageInfo("tr", "tr-TR", "Türkçe", "Türkçe"),
            new LanguageInfo("en", "en-US", "English", "İngilizce"),
            new LanguageInfo("ru", "ru-RU", "Русский", "Rusça"),
            new LanguageInfo("pt", "pt-BR", "Português", "Portekizce"),
            new LanguageInfo("es", "es-ES", "Español", "İspanyolca"),
            new LanguageInfo("fr", "fr-FR", "Français", "Fransızca"),
            new LanguageInfo("de", "de-DE", "Deutsch", "Almanca"),
            new LanguageInfo("pl", "pl-PL", "Polski", "Lehçe"),
            new LanguageInfo("uk", "uk-UA", "Українська", "Ukraynaca"),
            new LanguageInfo("ja", "ja-JP", "日本語", "Japonca"),
            new LanguageInfo("zh", "zh-CN", "简体中文", "Çince (Basitleştirilmiş)"),
        };

        private static readonly Dictionary<string, CultureInfo> Cultures =
            All.ToDictionary(l => l.Code, l => CultureInfo.GetCultureInfo(l.Culture));

        public static LanguageInfo? Find(string? code) =>
            code == null ? null : All.FirstOrDefault(l => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase));

        public static CultureInfo CultureOf(string code) => Cultures.TryGetValue(code, out var c) ? c : Cultures[Default];
    }
}
