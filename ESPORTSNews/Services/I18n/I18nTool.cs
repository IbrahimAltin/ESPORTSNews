using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Anthropic;
using Anthropic.Models.Beta.Messages;

namespace ESPORTSNews.Services.I18n
{
    /// <summary>
    /// Çeviri aracı (Faz 9c). ESPORTSNews klasöründe çalıştırılır:
    ///   dotnet run -- i18n check              eksik/fazla anahtarları listeler; eksik varsa çıkış kodu 1 (CI için)
    ///   dotnet run -- i18n sync               dil dosyalarına eksik anahtarları boş ekler, kullanılmayanları siler
    ///   dotnet run -- i18n translate [dil]    boş çevirileri Claude ile doldurur ("_unreviewed" listesine ekler)
    ///   dotnet run -- i18n add [dil]          yeni dil dosyası açar (ör. "ru"), sonra translate çalıştırılır
    /// Anahtar = metnin Türkçe hâli. Kodda yalnızca düz metinli çağrılar taranır: T["..."], T.Html("..."),
    /// T.For(dil, "..."), _t["..."] ve tarayıcıda t('...').
    /// </summary>
    public static class I18nTool
    {
        private static readonly Regex[] CsPatterns =
        {
            new(@"(?<![\w.])(?:T|_t)\[\s*""((?:[^""\\]|\\.)*)""", RegexOptions.Compiled),
            new(@"(?<![\w])(?:T|_t)\.Html\(\s*""((?:[^""\\]|\\.)*)""", RegexOptions.Compiled),
            new(@"(?<![\w.])L\.(?:T|Key)\(\s*""((?:[^""\\]|\\.)*)""", RegexOptions.Compiled),
            new(@"(?<![\w])(?:T|_t|L)\.For\(\s*[^,()]+(?:\([^()]*\))?[^,()]*,\s*""((?:[^""\\]|\\.)*)""", RegexOptions.Compiled),
        };
        private static readonly Regex JsPattern = new(@"(?<![\w$])esT\(\s*(['`""])((?:(?!\1)[^\\]|\\.)*)\1", RegexOptions.Compiled);

        private static readonly JsonSerializerOptions Json = new()
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        public static async Task<int> RunAsync(string[] args, IConfiguration config)
        {
            var root = Directory.GetCurrentDirectory();
            if (!Directory.Exists(Path.Combine(root, "Views"))) root = Path.Combine(root, "ESPORTSNews");
            var dir = Path.Combine(root, TranslationStore.Folder);
            Directory.CreateDirectory(dir);
            var cmd = args.FirstOrDefault() ?? "check";
            var keys = CollectKeys(root);
            Console.WriteLine($"Kodda {keys.Count} çevrilecek metin bulundu.");

            switch (cmd)
            {
                case "check":
                {
                    var bad = 0;
                    foreach (var (code, file) in LanguageFiles(dir))
                    {
                        var obj = Load(file);
                        var missing = keys.Where(k => obj[k] is not JsonValue v || string.IsNullOrWhiteSpace(v.GetValue<string>())).ToList();
                        var extra = obj.Select(p => p.Key).Where(k => !k.StartsWith('_') && !keys.Contains(k)).ToList();
                        var unreviewed = (obj["_unreviewed"] as JsonArray)?.Count ?? 0;
                        Console.WriteLine($"{code}: {keys.Count - missing.Count}/{keys.Count} çevrili, {missing.Count} eksik, {extra.Count} kullanılmayan, {unreviewed} gözden geçirilmemiş");
                        foreach (var k in missing.Take(20)) Console.WriteLine($"   eksik: {k}");
                        if (missing.Count > 20) Console.WriteLine($"   ... ve {missing.Count - 20} tane daha");
                        bad += missing.Count;
                    }
                    return bad == 0 ? 0 : 1;
                }
                case "sync":
                    foreach (var (code, file) in LanguageFiles(dir)) Save(file, Sync(Load(file), keys));
                    Console.WriteLine("Dil dosyaları güncellendi.");
                    return 0;
                case "add":
                {
                    var code = args.ElementAtOrDefault(1);
                    if (SiteLanguages.Find(code) is not { } lang || lang.Code == SiteLanguages.Default)
                    {
                        Console.WriteLine("Geçerli diller: " + string.Join(", ", SiteLanguages.All.Skip(1).Select(l => l.Code)));
                        return 2;
                    }
                    var file = Path.Combine(dir, lang.Code + ".json");
                    if (!File.Exists(file)) Save(file, Sync(new JsonObject(), keys));
                    Console.WriteLine($"{file} hazır. Şimdi: dotnet run -- i18n translate {lang.Code}");
                    return 0;
                }
                case "translate":
                    return await TranslateAsync(dir, keys, args.ElementAtOrDefault(1), config);
                default:
                    Console.WriteLine("Komutlar: check | sync | add <dil> | translate [dil]");
                    return 2;
            }
        }

        /// <summary>Koddaki tüm çevrilecek metinler (Türkçe anahtarlar).</summary>
        public static SortedSet<string> CollectKeys(string root)
        {
            var keys = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var file in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(root, file).Replace('\\', '/');
                if (rel.StartsWith("bin/") || rel.StartsWith("obj/") || rel.StartsWith("Migrations/") || rel.StartsWith("wwwroot/lib/")) continue;
                var isCs = file.EndsWith(".cs") || file.EndsWith(".cshtml");
                var isJs = file.EndsWith(".js") || file.EndsWith(".cshtml");
                if (!isCs && !isJs) continue;
                if (rel.EndsWith("I18nTool.cs")) continue;
                var text = File.ReadAllText(file);
                if (isCs)
                    foreach (var re in CsPatterns)
                        foreach (Match m in re.Matches(text))
                            keys.Add(UnescapeCs(m.Groups[1].Value));
                if (isJs)
                    foreach (Match m in JsPattern.Matches(text))
                        keys.Add(Regex.Unescape(m.Groups[2].Value));
            }
            // Koddan dinamik olarak çevrilen sabit listeler
            foreach (var name in ESPORTSNews.Services.Reports.Languages.Names.Values) keys.Add(name);
            foreach (var k in DynamicKeys.All) keys.Add(k);
            keys.RemoveWhere(string.IsNullOrWhiteSpace);
            return keys;
        }

        private static string UnescapeCs(string s) => s.Replace("\\\"", "\"").Replace("\\\\", "\\").Replace("\\n", "\n");

        private static IEnumerable<(string Code, string File)> LanguageFiles(string dir) =>
            SiteLanguages.All.Where(l => l.Code != SiteLanguages.Default)
                .Select(l => (l.Code, Path.Combine(dir, l.Code + ".json")))
                .Where(x => File.Exists(x.Item2));

        private static JsonObject Load(string file) => JsonNode.Parse(File.ReadAllText(file)) as JsonObject ?? new JsonObject();

        private static void Save(string file, JsonObject obj) => File.WriteAllText(file, obj.ToJsonString(Json) + Environment.NewLine);

        /// <summary>Anahtarları koddakilerle eşitler (sıralı); "_" ile başlayan alanlar korunur.</summary>
        private static JsonObject Sync(JsonObject obj, SortedSet<string> keys)
        {
            var result = new JsonObject();
            foreach (var meta in obj.Where(p => p.Key.StartsWith('_')).ToList())
            {
                var value = meta.Value?.DeepClone();
                if (meta.Key == "_unreviewed" && value is JsonArray arr)
                    value = new JsonArray(arr.Select(x => x?.GetValue<string>()).Where(k => k != null && keys.Contains(k)).Select(k => (JsonNode?)JsonValue.Create(k)).ToArray());
                result[meta.Key] = value;
            }
            if (!result.ContainsKey("_comment"))
                result["_comment"] = "Anahtar: Türkçe metin. Değer: çevirisi. Boş değer = Türkçe görünür. {0} gibi yer tutucular ve HTML etiketleri korunmalı.";
            foreach (var k in keys) result[k] = obj[k] is JsonValue v ? v.GetValue<string>() : "";
            return result;
        }

        private record Item(string key, string text);
        private record Batch(List<Item> translations);

        private static async Task<int> TranslateAsync(string dir, SortedSet<string> keys, string? only, IConfiguration config)
        {
            var apiKey = config["Anthropic:ApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                Console.WriteLine("Anthropic:ApiKey tanımlı değil (appsettings.Local.json). Çeviri yapılamadı.");
                return 2;
            }
            var client = string.IsNullOrWhiteSpace(config["Anthropic:BaseUrl"])
                ? new AnthropicClient { ApiKey = apiKey }
                : new AnthropicClient { ApiKey = apiKey, BaseUrl = config["Anthropic:BaseUrl"]! };
            var model = config["I18n:Model"] ?? "claude-opus-5-5";

            foreach (var (code, file) in LanguageFiles(dir).Where(x => only == null || only == "all" || x.Code == only))
            {
                var lang = SiteLanguages.Find(code)!;
                var obj = Sync(Load(file), keys);
                var todo = keys.Where(k => obj[k] is not JsonValue v || string.IsNullOrWhiteSpace(v.GetValue<string>())).ToList();
                Console.WriteLine($"{code}: {todo.Count} metin çevrilecek ({model}).");
                var unreviewed = (obj["_unreviewed"] as JsonArray)?.Select(x => x!.GetValue<string>()).ToHashSet() ?? new HashSet<string>();
                foreach (var chunk in todo.Chunk(60))
                {
                    var done = await TranslateBatchAsync(client, model, lang, chunk);
                    foreach (var (k, v) in done)
                    {
                        if (!chunk.Contains(k) || string.IsNullOrWhiteSpace(v)) continue;
                        obj[k] = v;
                        unreviewed.Add(k);
                    }
                    obj["_unreviewed"] = new JsonArray(unreviewed.OrderBy(x => x, StringComparer.Ordinal).Select(k => (JsonNode?)JsonValue.Create(k)).ToArray());
                    Save(file, obj); // her partiden sonra kaydet: yarıda kesilirse emek kaybolmaz
                    Console.WriteLine($"   {done.Count}/{chunk.Length} çevrildi");
                }
            }
            return 0;
        }

        private static readonly Dictionary<string, JsonElement> BatchSchema = new()
        {
            ["type"] = JsonSerializer.SerializeToElement("object"),
            ["additionalProperties"] = JsonSerializer.SerializeToElement(false),
            ["required"] = JsonSerializer.SerializeToElement(new[] { "translations" }),
            ["properties"] = JsonSerializer.SerializeToElement(new Dictionary<string, object>
            {
                ["translations"] = new
                {
                    type = "array",
                    items = new
                    {
                        type = "object",
                        additionalProperties = false,
                        required = new[] { "key", "text" },
                        properties = new { key = new { type = "string" }, text = new { type = "string" } }
                    }
                }
            }),
        };

        private static async Task<Dictionary<string, string>> TranslateBatchAsync(AnthropicClient client, string model, LanguageInfo lang, string[] chunk)
        {
            var system = $"""
                You translate the user interface of ESPORTSNews, an esports website (live matches, teams, tournaments,
                Twitch/Kick viewer statistics, a community forum and a free prediction league with loyalty points), from Turkish
                into {lang.TurkishName} ({lang.Culture}, natively "{lang.NativeName}").
                Rules:
                - Return every input key exactly as given, with its translation in "text".
                - Keep placeholders such as {"{0}"}, {"{1:N0}"} and HTML tags/attributes exactly; you may reorder placeholders.
                - Keep emoji, arrows (→ ↗), symbols, brand and product names (ESPORTSNews, Twitch, Kick, PandaScore, CS2, VALORANT...).
                - Use natural, concise UI wording a native gamer would expect; informal "you" where the Turkish is informal.
                - "Türkiye saati" means Turkey time (UTC+3). Turkish language names become the language name in the target language.
                """;
            var input = JsonSerializer.Serialize(chunk, Json);
            var parameters = new MessageCreateParams
            {
                Model = model,
                MaxTokens = 16000,
                System = system,
                Messages = [new BetaUserMessageParam { Content = "Translate these UI strings:\n" + input }],
                OutputConfig = new BetaOutputConfig { Effort = Effort.Medium, Format = new BetaJsonOutputFormat { Schema = BatchSchema } },
            };
            if (model.StartsWith("claude-opus-5", StringComparison.Ordinal) || model.StartsWith("claude-fable-5", StringComparison.Ordinal) || model == "claude-sonnet-5-5")
                parameters = parameters with { Betas = ["server-side-fallback-2026-07-01"], Fallbacks = new Default() };

            var response = await client.Beta.Messages.Create(parameters);
            if (response.StopReason == "refusal" || response.StopReason == "max_tokens")
            {
                Console.WriteLine($"   parti atlandı ({response.StopReason})");
                return new();
            }
            var json = string.Concat(response.Content.Select(b => b.Value).OfType<BetaTextBlock>().Select(t => t.Text));
            var batch = JsonSerializer.Deserialize<Batch>(json);
            return batch?.translations.GroupBy(t => t.key).ToDictionary(g => g.Key, g => g.First().text) ?? new();
        }
    }

    /// <summary>Kodda değişkenle çevrilen (taranamayan) sabit metinler. Yeni bir dinamik metin eklerken buraya da yazın.</summary>
    public static class DynamicKeys
    {
        public static readonly string[] All = Array.Empty<string>();
    }
}
