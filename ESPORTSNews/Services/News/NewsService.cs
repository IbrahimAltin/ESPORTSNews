using ESPORTSNews.Data;
using ESPORTSNews.Models.News;
using ESPORTSNews.Services.Esports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ESPORTSNews.Services.News
{
    /// <summary>Haber akışlarını okur, yeni haberleri özetleyip kaydeder ve eski haberleri temizler.</summary>
    public class NewsService
    {
        private readonly AppDbContext _db;
        private readonly NewsFeedReader _reader;
        private readonly INewsSummarizer _summarizer;
        private readonly FeedSummarizer _fallback = new();
        private readonly NewsOptions _options;
        private readonly ILogger<NewsService> _logger;

        public NewsService(AppDbContext db, NewsFeedReader reader, INewsSummarizer summarizer, IOptions<NewsOptions> options, ILogger<NewsService> logger)
        {
            _db = db;
            _reader = reader;
            _summarizer = summarizer;
            _options = options.Value;
            _logger = logger;
        }

        /// <summary>Bir toplama turu. Eklenen haber sayısını döner.</summary>
        public async Task<int> RefreshAsync(CancellationToken ct)
        {
            var games = await _db.Games.AsNoTracking().OrderBy(g => g.DisplayOrder)
                .Select(g => new { g.Id, g.Slug, g.Name, g.SearchAliases }).ToListAsync(ct);
            var newsGames = games.Select(g => new NewsGame(g.Slug, g.Name,
                (g.SearchAliases ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))).ToList();

            var minDate = DateTime.UtcNow.AddHours(-_options.MaxAgeHours);
            var candidates = new List<FeedItem>();
            foreach (var feed in _options.Feeds.Where(f => !string.IsNullOrWhiteSpace(f.Url)))
                candidates.AddRange((await _reader.ReadAsync(feed, ct)).Where(i => i.PublishedAt >= minDate));

            var urls = candidates.Select(c => c.Url).Distinct().ToList();
            var known = (await _db.NewsArticles.Where(n => urls.Contains(n.SourceUrl)).Select(n => n.SourceUrl).ToListAsync(ct)).ToHashSet();
            var fresh = candidates.Where(c => !known.Contains(c.Url)).GroupBy(c => c.Url).Select(g => g.First())
                .OrderByDescending(c => c.PublishedAt).Take(_options.MaxNewPerRun).ToList();

            var added = 0;
            foreach (var item in fresh)
            {
                NewsSummary? summary = null;
                try
                {
                    summary = await _summarizer.SummarizeAsync(item, newsGames, ct);
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    _logger.LogWarning(ex, "Haber özetlenemedi, akıştaki metin kullanılacak: {Title}", item.Title);
                }
                summary ??= await _fallback.SummarizeAsync(item, newsGames, ct);
                if (summary == null) continue;

                var gameSlug = summary.Game ?? FeedSummarizer.DetectGame(item, newsGames)?.Slug;
                var title = Trim(summary.Title, 300);
                _db.NewsArticles.Add(new NewsArticle
                {
                    SourceName = Trim(item.SourceName, 80),
                    SourceUrl = Trim(item.Url, 600),
                    OriginalTitle = Trim(item.Title, 300),
                    Title = title,
                    Slug = Trim(Slug.From(title), 200),
                    Summary = Trim(summary.Summary, 1500),
                    KeyPoints = Trim(string.Join("\n", summary.KeyPoints.Select(k => k.Replace('\n', ' ').Trim()).Where(k => k.Length > 0).Take(5)), 1500),
                    Tags = Trim(string.Join(",", summary.Tags.Select(t => t.Replace(",", " ").Trim()).Where(t => t.Length is > 0 and <= 40)
                        .Distinct(StringComparer.OrdinalIgnoreCase).Take(6)), 400),
                    GameId = games.FirstOrDefault(g => g.Slug == gameSlug)?.Id,
                    SummarySource = summary.FromAi ? NewsSummarySource.Ai : NewsSummarySource.Feed,
                    // Yapay zekâ e-sporla ilgisiz bulduğu haberleri gizli kaydeder (bir daha işlenmesin diye).
                    IsHidden = !summary.IsEsports,
                    PublishedAt = item.PublishedAt > DateTime.UtcNow ? DateTime.UtcNow : item.PublishedAt,
                });
                await _db.SaveChangesAsync(ct);
                if (summary.IsEsports) added++;
            }

            var cutoff = DateTime.UtcNow.AddDays(-_options.RetentionDays);
            await _db.NewsArticles.Where(n => n.PublishedAt < cutoff).ExecuteDeleteAsync(ct);
            return added;
        }

        private static string Trim(string s, int max) => s.Length <= max ? s : s[..max];
    }

    public class NewsWorker : BackgroundService
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly NewsOptions _options;
        private readonly ILogger<NewsWorker> _logger;

        public NewsWorker(IServiceScopeFactory scopes, IOptions<NewsOptions> options, ILogger<NewsWorker> logger)
        {
            _scopes = scopes;
            _options = options.Value;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_options.Enabled || _options.Feeds.Count == 0)
            {
                _logger.LogInformation("Haber toplama kapalı (News:Enabled ya da News:Feeds).");
                return;
            }
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopes.CreateScope();
                    var service = scope.ServiceProvider.GetRequiredService<NewsService>();
                    var summarizer = scope.ServiceProvider.GetRequiredService<INewsSummarizer>();
                    var added = await service.RefreshAsync(stoppingToken);
                    _logger.LogInformation("Haberler: {Count} yeni haber eklendi ({Mode}).", added, summarizer.IsAi ? "Claude özeti" : "akış özeti");
                    if (added > 0)
                        await scope.ServiceProvider.GetRequiredService<ESPORTSNews.Services.Live.LiveNotifier>().LiveUpdatedAsync("news", stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    _logger.LogError(ex, "Haber toplama turu başarısız oldu.");
                }
                await Task.Delay(TimeSpan.FromMinutes(Math.Max(5, _options.IntervalMinutes)), stoppingToken);
            }
        }
    }
}
