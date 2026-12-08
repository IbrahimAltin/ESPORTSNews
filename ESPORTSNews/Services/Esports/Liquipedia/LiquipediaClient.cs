using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace ESPORTSNews.Services.Esports.Liquipedia
{
    public class LiquipediaOptions
    {
        public const string SectionName = "Liquipedia";

        /// <summary>LiquipediaDB API anahtarı (https://liquipedia.net/api). Boşsa servis çalışmaz.</summary>
        public string? ApiKey { get; set; }

        public string BaseUrl { get; set; } = "https://api.liquipedia.net/api/v3/";

        /// <summary>User-Agent'ta görünen uygulama adı. Liquipedia trafiği bununla tanır.</summary>
        public string AppName { get; set; } = "ESPORTSNews";

        public bool Enabled { get; set; } = true;

        /// <summary>Bir takımın kadrosu en az bu kadar saatte bir yenilenir.</summary>
        public int RosterRefreshHours { get; set; } = 24;

        /// <summary>Bir turda kadrosu yenilenecek en fazla takım sayısı (istek bütçesini korur).</summary>
        public int MaxTeamsPerRun { get; set; } = 60;

        /// <summary>İki istek arasındaki bekleme (ms). Liquipedia sıkı istek sınırı uygular.</summary>
        public int RequestDelayMs { get; set; } = 2500;

        /// <summary>Oyun slug'ı → Liquipedia wiki adı (ör. cs2 → counterstrike).</summary>
        public Dictionary<string, string> Wikis { get; set; } = new();

        public bool IsConfigured => Enabled && !string.IsNullOrWhiteSpace(ApiKey);
    }

    public class LiquipediaApiException : Exception
    {
        public LiquipediaApiException(string message) : base(message) { }
    }

    /// <summary>LiquipediaDB v3 için ince istemci. Her çağrı "result" dizisindeki kayıtları döner.</summary>
    public class LiquipediaClient
    {
        private readonly HttpClient _http;
        private readonly LiquipediaOptions _options;
        private readonly ILogger<LiquipediaClient> _logger;
        private DateTime _lastRequest = DateTime.MinValue;
        private static readonly SemaphoreSlim Gate = new(1, 1);

        public LiquipediaClient(HttpClient http, IOptions<LiquipediaOptions> options, ILogger<LiquipediaClient> logger)
        {
            _http = http;
            _options = options.Value;
            _logger = logger;
        }

        public bool IsConfigured => _options.IsConfigured;

        public async Task<List<JsonElement>> QueryAsync(string endpoint, string wiki, string conditions, string fields,
            int limit = 1000, string? order = null, CancellationToken ct = default)
        {
            var query = new Dictionary<string, string?>
            {
                ["wiki"] = wiki,
                ["conditions"] = conditions,
                ["query"] = fields,
                ["limit"] = limit.ToString(),
                ["order"] = order
            };
            var qs = string.Join("&", query.Where(kv => !string.IsNullOrEmpty(kv.Value))
                .Select(kv => $"{kv.Key}={Uri.EscapeDataString(kv.Value!)}"));

            await Gate.WaitAsync(ct);
            try
            {
                // Liquipedia isteklerin aralıklı gelmesini bekler; tüm istekler sırayla ve beklemeli gider.
                var wait = _lastRequest.AddMilliseconds(_options.RequestDelayMs) - DateTime.UtcNow;
                if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);

                using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(_options.BaseUrl), $"{endpoint}?{qs}"));
                request.Headers.TryAddWithoutValidation("Authorization", $"Apikey {_options.ApiKey}");
                request.Headers.TryAddWithoutValidation("User-Agent", $"{_options.AppName} (ASP.NET Core)");
                request.Headers.TryAddWithoutValidation("Accept-Encoding", "gzip");

                using var response = await _http.SendAsync(request, ct);
                _lastRequest = DateTime.UtcNow;

                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                    throw new LiquipediaApiException("Liquipedia istek sınırı aşıldı (429). Bu tur atlanıyor.");
                if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                    throw new LiquipediaApiException($"Liquipedia isteği reddedildi ({(int)response.StatusCode}). Liquipedia:ApiKey değerini kontrol edin.");
                response.EnsureSuccessStatusCode();

                await using var stream = await response.Content.ReadAsStreamAsync(ct);
                using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
                var root = doc.RootElement;

                if (root.TryGetProperty("error", out var error) &&
                    (error.ValueKind == JsonValueKind.String && error.GetString() is { Length: > 0 } ||
                     error.ValueKind == JsonValueKind.Array && error.GetArrayLength() > 0))
                    throw new LiquipediaApiException($"Liquipedia hata döndü: {error}");

                if (root.TryGetProperty("warning", out var warning) && warning.ValueKind == JsonValueKind.Array && warning.GetArrayLength() > 0)
                    _logger.LogDebug("Liquipedia uyarısı: {Warning}", warning.ToString());

                return root.TryGetProperty("result", out var result) && result.ValueKind == JsonValueKind.Array
                    ? result.EnumerateArray().Select(e => e.Clone()).ToList()
                    : new List<JsonElement>();
            }
            finally
            {
                Gate.Release();
            }
        }

        /// <summary>LPDB koşul dizesindeki özel karakterleri temizler.</summary>
        public static string Cond(string field, string value) =>
            $"[[{field}::{value.Replace("[", "").Replace("]", "").Replace("::", ":").Trim()}]]";

        public static string? Str(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString())
                ? v.GetString()!.Trim() : null;

        /// <summary>LPDB tarihleri "0000-01-01" ile boş anlamına gelir; ay/gün bilinmiyorsa "2023-00-00" gibi gelebilir.</summary>
        public static DateTime? Date(JsonElement e, string name)
        {
            var s = Str(e, name);
            if (s == null || s.StartsWith("0000") || s.StartsWith("1970-01-01")) return null;
            s = s.Length >= 10 ? s[..10] : s;
            var parts = s.Split('-');
            if (parts.Length < 1 || !int.TryParse(parts[0], out var y) || y < 1990) return null;
            var m = parts.Length > 1 && int.TryParse(parts[1], out var mm) && mm is >= 1 and <= 12 ? mm : 1;
            var d = parts.Length > 2 && int.TryParse(parts[2], out var dd) && dd >= 1 && dd <= DateTime.DaysInMonth(y, m) ? dd : 1;
            return new DateTime(y, m, d, 0, 0, 0, DateTimeKind.Utc);
        }
    }
}
