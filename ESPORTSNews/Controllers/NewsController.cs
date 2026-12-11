using ESPORTSNews.Data;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Models.News;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Controllers
{
    public class NewsListViewModel
    {
        public List<NewsArticle> Items { get; set; } = new();
        public List<Game> Games { get; set; } = new();
        public List<(string Tag, int Count)> PopularTags { get; set; } = new();
        public string? Game { get; set; }
        public string? Tag { get; set; }
        public string? Query { get; set; }
        public int Page { get; set; } = 1;
        public int TotalPages { get; set; }
        public int Total { get; set; }
    }

    public class NewsDetailsViewModel
    {
        public NewsArticle Article { get; set; } = null!;
        public List<NewsArticle> Related { get; set; } = new();
    }

    /// <summary>Otomatik toplanan e-spor haberleri: liste, detay ve JSON API.</summary>
    public class NewsController : Controller
    {
        private const int PageSize = 18;
        private readonly AppDbContext _db;

        public NewsController(AppDbContext db) => _db = db;

        private IQueryable<NewsArticle> Visible() => _db.NewsArticles.AsNoTracking().Include(n => n.Game).Where(n => !n.IsHidden);

        private IQueryable<NewsArticle> Filter(string? game, string? tag, string? q)
        {
            var query = Visible();
            if (!string.IsNullOrWhiteSpace(game)) query = query.Where(n => n.Game != null && n.Game.Slug == game);
            if (!string.IsNullOrWhiteSpace(tag))
            {
                var t = tag.Trim();
                query = query.Where(n => ("," + n.Tags + ",").Contains("," + t + ","));
            }
            if (!string.IsNullOrWhiteSpace(q))
            {
                var s = q.Trim();
                query = query.Where(n => n.Title.Contains(s) || n.Summary.Contains(s) || n.Tags.Contains(s) || n.OriginalTitle.Contains(s));
            }
            return query;
        }

        // GET /News?game=&tag=&q=&page=
        public async Task<IActionResult> Index(string? game, string? tag, string? q, int page = 1, CancellationToken ct = default)
        {
            ViewData["Title"] = L.T("Haberler");
            var query = Filter(game, tag, q);
            var total = await query.CountAsync(ct);
            var pages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
            page = Math.Clamp(page, 1, pages);
            var items = await query.OrderByDescending(n => n.PublishedAt).Skip((page - 1) * PageSize).Take(PageSize).ToListAsync(ct);

            var since = DateTime.UtcNow.AddDays(-14);
            var recentTags = await Visible().Where(n => n.PublishedAt >= since).Select(n => n.Tags).ToListAsync(ct);
            var popular = recentTags.SelectMany(t => t.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .GroupBy(t => t, StringComparer.OrdinalIgnoreCase).Select(g => (g.First(), g.Count()))
                .OrderByDescending(x => x.Item2).Take(16).ToList();

            return View(new NewsListViewModel
            {
                Items = items, Game = game, Tag = tag, Query = q, Page = page, TotalPages = pages, Total = total, PopularTags = popular,
                Games = await _db.Games.AsNoTracking().Where(g => _db.NewsArticles.Any(n => n.GameId == g.Id && !n.IsHidden))
                    .OrderBy(g => g.DisplayOrder).ToListAsync(ct)
            });
        }

        // GET /News/{id}/{slug?}
        [HttpGet("News/{id:int}/{slug?}")]
        public async Task<IActionResult> Details(int id, string? slug, CancellationToken ct)
        {
            var article = await Visible().FirstOrDefaultAsync(n => n.Id == id, ct);
            if (article == null) return NotFound();
            if (slug != article.Slug) return RedirectToActionPermanent(nameof(Details), new { id, slug = article.Slug });
            ViewData["Title"] = article.Title;
            ViewData["Description"] = article.Summary;

            var tags = article.TagList.ToList();
            var candidates = await Visible().Where(n => n.Id != id && (n.GameId == article.GameId || tags.Any(t => n.Tags.Contains(t))))
                .OrderByDescending(n => n.PublishedAt).Take(40).ToListAsync(ct);
            var related = candidates.OrderByDescending(n => n.TagList.Count(t => tags.Contains(t, StringComparer.OrdinalIgnoreCase)))
                .ThenByDescending(n => n.PublishedAt).Take(6).ToList();
            return View(new NewsDetailsViewModel { Article = article, Related = related });
        }

        // GET /api/v1/news?game=&tag=&q=&take=
        [HttpGet("api/v1/news")]
        public async Task<IActionResult> Api(string? game, string? tag, string? q, int take = 20, CancellationToken ct = default)
        {
            var items = await Filter(game, tag, q).OrderByDescending(n => n.PublishedAt).Take(Math.Clamp(take, 1, 100)).ToListAsync(ct);
            return Json(items.Select(n => new
            {
                n.Id, n.Title, n.Summary, keyPoints = n.KeyPointList, tags = n.TagList, game = n.Game?.Slug,
                source = n.SourceName, sourceUrl = n.SourceUrl, n.PublishedAt,
                url = Url.Action(nameof(Details), "News", new { id = n.Id, slug = n.Slug }),
                summarizedBy = n.SummarySource.ToString()
            }));
        }
    }
}
