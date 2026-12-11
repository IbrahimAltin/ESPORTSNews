using System.Collections.Concurrent;
using System.Text.Json;

namespace ESPORTSNews.Services.I18n
{
    /// <summary>
    /// Çeviri dosyalarını (Resources/i18n/{dil}.json) okur. Anahtar, metnin Türkçe hâlidir; böylece Türkçe için dosya gerekmez
    /// ve çevirisi eksik bir metin Türkçe görünür. Geliştirmede dosya değişince yeniden yüklenir.
    /// </summary>
    public class TranslationStore
    {
        public const string Folder = "Resources/i18n";
        private readonly string _dir;
        private readonly ILogger<TranslationStore> _logger;
        private readonly ConcurrentDictionary<string, (DateTime Stamp, IReadOnlyDictionary<string, string> Map)> _cache = new();

        public TranslationStore(IWebHostEnvironment env, ILogger<TranslationStore> logger)
        {
            _dir = Path.Combine(env.ContentRootPath, Folder);
            _logger = logger;
            JsKeys = ScanJsKeys(env);
        }

        /// <summary>
        /// Tarayıcıda <c>t('...')</c> ile çevrilen anahtarlar. Açılışta JS dosyaları, React adacıkları ve görünümlerdeki
        /// betikler taranır; sayfaya yalnızca bu anahtarların çevirisi gömülür.
        /// </summary>
        public IReadOnlySet<string> JsKeys { get; }

        private static readonly System.Text.RegularExpressions.Regex JsCall =
            new(@"(?<![\w$])esT\(\s*(['`""])((?:(?!\1)[^\\]|\\.)*)\1", System.Text.RegularExpressions.RegexOptions.Compiled);

        private static IReadOnlySet<string> ScanJsKeys(IWebHostEnvironment env)
        {
            var keys = new HashSet<string>();
            var roots = new[] { Path.Combine(env.WebRootPath ?? "", "js"), Path.Combine(env.WebRootPath ?? "", "islands"), Path.Combine(env.ContentRootPath, "Views") };
            foreach (var root in roots.Where(Directory.Exists))
                foreach (var file in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
                             .Where(f => f.EndsWith(".js") || f.EndsWith(".cshtml")))
                    foreach (System.Text.RegularExpressions.Match m in JsCall.Matches(File.ReadAllText(file)))
                        keys.Add(System.Text.RegularExpressions.Regex.Unescape(m.Groups[2].Value));
            return keys;
        }

        /// <summary>Etkin diller: Türkçe + çeviri dosyası olan diller, menü sırasıyla.</summary>
        public IReadOnlyList<LanguageInfo> Enabled =>
            SiteLanguages.All.Where(l => l.Code == SiteLanguages.Default || File.Exists(FileOf(l.Code))).ToList();

        public bool IsEnabled(string? code) => code != null && Enabled.Any(l => l.Code == code);

        private string FileOf(string code) => Path.Combine(_dir, code + ".json");

        public IReadOnlyDictionary<string, string> MapOf(string code)
        {
            var file = FileOf(code);
            if (code == SiteLanguages.Default || !File.Exists(file)) return Empty;
            var stamp = File.GetLastWriteTimeUtc(file);
            if (_cache.TryGetValue(code, out var hit) && hit.Stamp == stamp) return hit.Map;
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(file));
                // "_" ile başlayan alanlar açıklama/işaret içindir; boş çeviriler yok sayılır (Türkçe görünür).
                var map = doc.RootElement.EnumerateObject()
                    .Where(p => !p.Name.StartsWith('_') && p.Value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(p.Value.GetString()))
                    .ToDictionary(p => p.Name, p => p.Value.GetString()!);
                _cache[code] = (stamp, map);
                return map;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Çeviri dosyası okunamadı: {File}", file);
                return Empty;
            }
        }

        private static readonly IReadOnlyDictionary<string, string> Empty = new Dictionary<string, string>();
    }
}
