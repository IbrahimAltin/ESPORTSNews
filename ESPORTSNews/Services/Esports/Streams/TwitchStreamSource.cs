using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using ESPORTSNews.Models.Esports;
using Microsoft.Extensions.Options;

namespace ESPORTSNews.Services.Esports.Streams
{
    public class TwitchOptions
    {
        public const string SectionName = "Twitch";

        /// <summary>https://dev.twitch.tv/console uygulamasının Client ID'si.</summary>
        public string? ClientId { get; set; }

        /// <summary>Uygulamanın Client Secret'ı. appsettings.Local.json'da saklayın.</summary>
        public string? ClientSecret { get; set; }

        public string AuthUrl { get; set; } = "https://id.twitch.tv/oauth2/token";

        public string ApiUrl { get; set; } = "https://api.twitch.tv/helix/";
    }

    /// <summary>
    /// Twitch Helix API: GET /streams (oyuna göre canlı yayınlar, izleyiciye göre sıralı, sayfa başına 100),
    /// GET /games (kategori kimliği). Kimlik doğrulama: App Access Token (client credentials).
    /// </summary>
    public class TwitchStreamSource : ILiveStreamSource
    {
        public const string HttpClientName = "twitch";

        private readonly IHttpClientFactory _httpFactory;
        private readonly TwitchOptions _options;
        private readonly ILogger<TwitchStreamSource> _logger;
        private readonly AppTokenCache _token = new();

        public TwitchStreamSource(IHttpClientFactory httpFactory, IOptions<TwitchOptions> options, ILogger<TwitchStreamSource> logger)
        {
            _httpFactory = httpFactory;
            _options = options.Value;
            _logger = logger;
        }

        public StreamPlatform Platform => StreamPlatform.Twitch;

        public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.ClientId) && !string.IsNullOrWhiteSpace(_options.ClientSecret);

        public async Task<string?> ResolveCategoryIdAsync(string categoryName, CancellationToken ct)
        {
            using var doc = await GetAsync($"games?name={Uri.EscapeDataString(categoryName)}", ct);
            if (doc == null) return null;
            foreach (var g in Data(doc))
                return Str(g, "id");
            return null;
        }

        public async Task<IReadOnlyList<SourceStream>> GetLiveStreamsAsync(string categoryId, int maxStreams, CancellationToken ct)
        {
            var result = new List<SourceStream>();
            string? cursor = null;
            do
            {
                var path = $"streams?game_id={Uri.EscapeDataString(categoryId)}&type=live&first=100"
                           + (cursor == null ? "" : $"&after={Uri.EscapeDataString(cursor)}");
                using var doc = await GetAsync(path, ct);
                if (doc == null) break;
                result.AddRange(Data(doc).Select(Parse));
                cursor = doc.RootElement.TryGetProperty("pagination", out var p) ? Str(p, "cursor") : null;
            } while (cursor != null && result.Count < maxStreams);

            // Sayfalar arasında izleyici sayısı değişirse aynı yayın iki kez gelebilir.
            return result.GroupBy(s => s.Channel).Select(g => g.First()).Take(maxStreams).ToList();
        }

        public async Task<IReadOnlyList<SourceStream>> GetChannelsAsync(IReadOnlyCollection<string> channels, CancellationToken ct)
        {
            var result = new List<SourceStream>();
            foreach (var chunk in channels.Distinct().Chunk(100))
            {
                var path = "streams?type=live&first=100&" + string.Join('&', chunk.Select(c => "user_login=" + Uri.EscapeDataString(c)));
                using var doc = await GetAsync(path, ct);
                if (doc != null) result.AddRange(Data(doc).Select(Parse));
            }
            return result;
        }

        private static SourceStream Parse(JsonElement s)
        {
            var login = (Str(s, "user_login") ?? "").ToLowerInvariant();
            var tags = s.TryGetProperty("tags", out var t) && t.ValueKind == JsonValueKind.Array
                ? t.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToList()
                : new List<string>();
            var thumb = Str(s, "thumbnail_url")?.Replace("{width}", "440").Replace("{height}", "248");
            return new SourceStream(
                login,
                Str(s, "user_name"),
                $"https://www.twitch.tv/{login}",
                Str(s, "title"),
                Str(s, "language"),
                s.TryGetProperty("viewer_count", out var v) && v.TryGetInt32(out var vc) ? vc : 0,
                s.TryGetProperty("started_at", out var st) && st.ValueKind == JsonValueKind.String && st.TryGetDateTime(out var d) ? d.ToUniversalTime() : null,
                thumb,
                tags,
                Str(s, "game_id"));
        }

        private async Task<JsonDocument?> GetAsync(string path, CancellationToken ct, bool retried = false)
        {
            var http = _httpFactory.CreateClient(HttpClientName);
            var token = await _token.GetAsync(FetchTokenAsync, ct);
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(_options.ApiUrl), path));
            request.Headers.Add("Client-Id", _options.ClientId);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            using var response = await http.SendAsync(request, ct);
            if (response.StatusCode == HttpStatusCode.Unauthorized && !retried)
            {
                _token.Invalidate();
                return await GetAsync(path, ct, retried: true);
            }
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                _logger.LogWarning("Twitch rate limit aşıldı ({Path}).", path);
                return null;
            }
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Twitch isteği başarısız: {Status} {Path}", (int)response.StatusCode, path);
                return null;
            }
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            return await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        }

        private async Task<(string, int)> FetchTokenAsync(CancellationToken ct)
        {
            var http = _httpFactory.CreateClient(HttpClientName);
            using var response = await http.PostAsync(_options.AuthUrl, new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = _options.ClientId!,
                ["client_secret"] = _options.ClientSecret!,
                ["grant_type"] = "client_credentials"
            }), ct);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException($"Twitch token alınamadı ({(int)response.StatusCode}). Twitch:ClientId ve Twitch:ClientSecret değerlerini kontrol edin.");
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            return (Str(doc.RootElement, "access_token")!, doc.RootElement.TryGetProperty("expires_in", out var e) && e.TryGetInt32(out var sec) ? sec : 3600);
        }

        private static IEnumerable<JsonElement> Data(JsonDocument doc) =>
            doc.RootElement.TryGetProperty("data", out var d) && d.ValueKind == JsonValueKind.Array ? d.EnumerateArray() : Enumerable.Empty<JsonElement>();

        private static string? Str(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) ? v.ValueKind switch
            {
                JsonValueKind.String => v.GetString(),
                JsonValueKind.Number => v.GetRawText(),
                _ => null
            } : null;
    }
}
