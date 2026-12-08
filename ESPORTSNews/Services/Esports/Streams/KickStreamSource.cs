using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using ESPORTSNews.Models.Esports;
using Microsoft.Extensions.Options;

namespace ESPORTSNews.Services.Esports.Streams
{
    public class KickOptions
    {
        public const string SectionName = "Kick";

        /// <summary>https://kick.com/settings/developer uygulamasının Client ID'si.</summary>
        public string? ClientId { get; set; }

        /// <summary>Uygulamanın Client Secret'ı. appsettings.Local.json'da saklayın.</summary>
        public string? ClientSecret { get; set; }

        public string AuthUrl { get; set; } = "https://id.kick.com/oauth/token";

        public string ApiUrl { get; set; } = "https://api.kick.com/public/";
    }

    /// <summary>
    /// Kick Public API: GET /v2/livestreams (kategoriye göre canlı yayınlar), GET /v2/categories (kategori kimliği),
    /// GET /v1/channels (kanal durumları). Kimlik doğrulama: App Access Token (client credentials).
    /// Kick rate limit sayılarını yayınlamıyor; 429 gelirse tur atlanır.
    /// </summary>
    public class KickStreamSource : ILiveStreamSource
    {
        public const string HttpClientName = "kick";

        private readonly IHttpClientFactory _httpFactory;
        private readonly KickOptions _options;
        private readonly ILogger<KickStreamSource> _logger;
        private readonly AppTokenCache _token = new();

        public KickStreamSource(IHttpClientFactory httpFactory, IOptions<KickOptions> options, ILogger<KickStreamSource> logger)
        {
            _httpFactory = httpFactory;
            _options = options.Value;
            _logger = logger;
        }

        public StreamPlatform Platform => StreamPlatform.Kick;

        public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.ClientId) && !string.IsNullOrWhiteSpace(_options.ClientSecret);

        public async Task<string?> ResolveCategoryIdAsync(string categoryName, CancellationToken ct)
        {
            // 1) v2: isimle birebir arama
            using (var doc = await GetAsync($"v2/categories?name={Uri.EscapeDataString(categoryName)}&limit=25", ct))
            {
                var id = doc == null ? null : PickCategory(Data(doc), categoryName);
                if (id != null) return id;
            }
            // 2) v1 (eski) serbest metin araması: "Counter-Strike 2" / "Counter Strike 2" gibi yazım farklarını yakalar
            using (var doc = await GetAsync($"v1/categories?q={Uri.EscapeDataString(categoryName)}", ct))
            {
                return doc == null ? null : PickCategory(Data(doc), categoryName);
            }
        }

        private static string? PickCategory(IEnumerable<JsonElement> categories, string wanted)
        {
            static string Norm(string? s) => new string((s ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
            var list = categories.ToList();
            var exact = list.FirstOrDefault(c => Norm(Str(c, "name")) == Norm(wanted));
            var chosen = exact.ValueKind == JsonValueKind.Object ? exact : list.FirstOrDefault();
            return chosen.ValueKind == JsonValueKind.Object ? Str(chosen, "id") : null;
        }

        public async Task<IReadOnlyList<SourceStream>> GetLiveStreamsAsync(string categoryId, int maxStreams, CancellationToken ct)
        {
            var result = new List<SourceStream>();
            string? cursor = null;
            do
            {
                var limit = Math.Clamp(maxStreams - result.Count, 1, 1000);
                var path = $"v2/livestreams?category_id={Uri.EscapeDataString(categoryId)}&limit={limit}"
                           + (string.IsNullOrEmpty(cursor) ? "" : $"&cursor={Uri.EscapeDataString(cursor)}");
                using var doc = await GetAsync(path, ct);
                if (doc == null) break;
                result.AddRange(Data(doc).Select(ParseLivestream).Where(s => s != null)!);
                cursor = doc.RootElement.TryGetProperty("pagination", out var p) ? Str(p, "next_cursor") : null;
            } while (!string.IsNullOrEmpty(cursor) && result.Count < maxStreams);

            // Kick bu uçta izleyiciye göre sıralama garanti etmiyor; burada sıralıyoruz.
            return result.GroupBy(s => s.Channel).Select(g => g.First())
                .OrderByDescending(s => s.ViewerCount).Take(maxStreams).ToList();
        }

        public async Task<IReadOnlyList<SourceStream>> GetChannelsAsync(IReadOnlyCollection<string> channels, CancellationToken ct)
        {
            var result = new List<SourceStream>();
            foreach (var chunk in channels.Distinct().Chunk(50))
            {
                var path = "v1/channels?" + string.Join('&', chunk.Select(c => "slug=" + Uri.EscapeDataString(c)));
                using var doc = await GetAsync(path, ct);
                if (doc == null) continue;
                foreach (var c in Data(doc))
                {
                    if (!c.TryGetProperty("stream", out var st) || st.ValueKind != JsonValueKind.Object) continue;
                    if (!(st.TryGetProperty("is_live", out var live) && live.ValueKind == JsonValueKind.True)) continue;
                    var slug = (Str(c, "slug") ?? "").ToLowerInvariant();
                    if (slug.Length == 0) continue;
                    string? categoryId = c.TryGetProperty("category", out var cat) && cat.ValueKind == JsonValueKind.Object ? Str(cat, "id") : null;
                    result.Add(new SourceStream(
                        slug, slug, $"https://kick.com/{slug}", Str(c, "stream_title"), Str(st, "language"),
                        Int(st, "viewer_count"), Date(st, "start_time"), Str(st, "thumbnail"), Tags(st, "custom_tags"), categoryId));
                }
            }
            return result;
        }

        private static SourceStream? ParseLivestream(JsonElement s)
        {
            var slug = s.TryGetProperty("channel", out var ch) && ch.ValueKind == JsonValueKind.Object ? Str(ch, "slug") : null;
            if (string.IsNullOrWhiteSpace(slug)) return null;
            slug = slug.ToLowerInvariant();
            var displayName = s.TryGetProperty("broadcaster_user", out var bu) && bu.ValueKind == JsonValueKind.Object ? Str(bu, "username") : slug;
            string? categoryId = s.TryGetProperty("category", out var cat) && cat.ValueKind == JsonValueKind.Object ? Str(cat, "id") : null;
            return new SourceStream(
                slug, displayName, $"https://kick.com/{slug}", Str(s, "title"), Str(s, "language_code"),
                Int(s, "viewer_count"), Date(s, "started_at"), Str(s, "thumbnail"), Tags(s, "tags"), categoryId);
        }

        private async Task<JsonDocument?> GetAsync(string path, CancellationToken ct, bool retried = false)
        {
            var http = _httpFactory.CreateClient(HttpClientName);
            var token = await _token.GetAsync(FetchTokenAsync, ct);
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(_options.ApiUrl), path));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await http.SendAsync(request, ct);
            if (response.StatusCode == HttpStatusCode.Unauthorized && !retried)
            {
                _token.Invalidate();
                return await GetAsync(path, ct, retried: true);
            }
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                _logger.LogWarning("Kick rate limit aşıldı ({Path}).", path);
                return null;
            }
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Kick isteği başarısız: {Status} {Path}", (int)response.StatusCode, path);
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
                throw new InvalidOperationException($"Kick token alınamadı ({(int)response.StatusCode}). Kick:ClientId ve Kick:ClientSecret değerlerini kontrol edin.");
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var root = doc.RootElement;
            var expires = 3600;
            if (root.TryGetProperty("expires_in", out var e))
            {
                if (e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out var n)) expires = n;
                else if (e.ValueKind == JsonValueKind.String && int.TryParse(e.GetString(), out var m)) expires = m;
            }
            return (Str(root, "access_token")!, expires);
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

        private static int Int(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : 0;

        private static DateTime? Date(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && v.TryGetDateTime(out var d) ? d.ToUniversalTime() : null;

        private static IReadOnlyList<string> Tags(JsonElement e, string name) =>
            e.TryGetProperty(name, out var t) && t.ValueKind == JsonValueKind.Array
                ? t.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToList()
                : new List<string>();
    }
}
