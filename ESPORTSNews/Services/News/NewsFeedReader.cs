using System.Net;
using System.ServiceModel.Syndication;
using System.Text.RegularExpressions;
using System.Xml;

namespace ESPORTSNews.Services.News
{
    public record FeedItem(string SourceName, string Url, string Title, string Excerpt, DateTime PublishedAt, IReadOnlyList<string> Categories, string? DefaultGame);

    /// <summary>RSS 2.0 ve Atom akışlarını okur. Yalnızca başlık, bağlantı, tarih, kategori ve kısa metin alınır.</summary>
    public class NewsFeedReader
    {
        private readonly HttpClient _http;
        private readonly ILogger<NewsFeedReader> _logger;

        public NewsFeedReader(HttpClient http, ILogger<NewsFeedReader> logger)
        {
            _http = http;
            _logger = logger;
        }

        public async Task<IReadOnlyList<FeedItem>> ReadAsync(NewsFeed feed, CancellationToken ct)
        {
            try
            {
                using var response = await _http.GetAsync(feed.Url, ct);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Haber akışı okunamadı: {Feed} ({Status})", feed.Name, (int)response.StatusCode);
                    return Array.Empty<FeedItem>();
                }
                await using var stream = await response.Content.ReadAsStreamAsync(ct);
                using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, Async = false });
                var syndication = SyndicationFeed.Load(reader);
                var items = new List<FeedItem>();
                foreach (var i in syndication.Items)
                {
                    var link = i.Links.FirstOrDefault(l => l.RelationshipType is null or "alternate")?.Uri?.ToString() ?? i.Id;
                    if (string.IsNullOrWhiteSpace(link) || !Uri.TryCreate(link, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) continue;
                    var title = Clean(i.Title?.Text);
                    if (title.Length == 0) continue;
                    var text = Clean((i.Content as TextSyndicationContent)?.Text ?? i.Summary?.Text);
                    var published = i.PublishDate != default ? i.PublishDate.UtcDateTime
                        : i.LastUpdatedTime != default ? i.LastUpdatedTime.UtcDateTime : DateTime.UtcNow;
                    items.Add(new FeedItem(feed.Name, uri.ToString(), title, Truncate(text, 4000), published,
                        i.Categories.Select(c => Clean(c.Name)).Where(c => c.Length > 0).Distinct().Take(10).ToList(), feed.Game));
                }
                return items;
            }
            catch (Exception ex) when (ex is HttpRequestException or XmlException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Haber akışı okunamadı: {Feed}", feed.Name);
                return Array.Empty<FeedItem>();
            }
        }

        /// <summary>HTML etiketlerini ve fazla boşlukları temizler.</summary>
        public static string Clean(string? html)
        {
            if (string.IsNullOrWhiteSpace(html)) return "";
            var s = Regex.Replace(html, @"<(script|style)[^>]*>.*?</\1>", " ", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            s = Regex.Replace(s, "<[^>]+>", " ");
            s = WebUtility.HtmlDecode(s);
            s = Regex.Replace(s, @"\s+", " ").Trim();
            // WordPress akışlarının sonundaki "The post X appeared first on Y." satırı
            s = Regex.Replace(s, @"The post .{1,300}? appeared first on .{1,80}?\.?$", "").Trim();
            return s;
        }

        public static string Truncate(string s, int max) => s.Length <= max ? s : s[..max].TrimEnd() + "…";
    }
}
