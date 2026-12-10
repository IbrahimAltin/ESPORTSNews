using System.Text.Json;
using System.Text.Json.Serialization;
using Anthropic;
using Anthropic.Models.Beta.Messages;
using Microsoft.Extensions.Options;

namespace ESPORTSNews.Services.News
{
    public record NewsGame(string Slug, string Name, IReadOnlyList<string> Aliases);

    public class NewsSummary
    {
        [JsonPropertyName("is_esports")] public bool IsEsports { get; set; } = true;
        [JsonPropertyName("title")] public string Title { get; set; } = "";
        [JsonPropertyName("summary")] public string Summary { get; set; } = "";
        [JsonPropertyName("key_points")] public List<string> KeyPoints { get; set; } = new();
        [JsonPropertyName("tags")] public List<string> Tags { get; set; } = new();
        [JsonPropertyName("game")] public string? Game { get; set; }
        [JsonIgnore] public bool FromAi { get; set; }
    }

    public interface INewsSummarizer
    {
        bool IsAi { get; }
        Task<NewsSummary?> SummarizeAsync(FeedItem item, IReadOnlyList<NewsGame> games, CancellationToken ct);
    }

    /// <summary>Yapay zekâ olmadan: akıştaki başlık ve kısa metin, kategorilerden etiket, anahtar kelimeyle oyun.</summary>
    public class FeedSummarizer : INewsSummarizer
    {
        public bool IsAi => false;

        public Task<NewsSummary?> SummarizeAsync(FeedItem item, IReadOnlyList<NewsGame> games, CancellationToken ct)
        {
            var game = DetectGame(item, games);
            var tags = new List<string>();
            if (game != null) tags.Add(game.Name);
            tags.AddRange(item.Categories.Where(c => c.Length <= 30));
            return Task.FromResult<NewsSummary?>(new NewsSummary
            {
                Title = item.Title,
                Summary = NewsFeedReader.Truncate(item.Excerpt, 400),
                Tags = tags.Distinct(StringComparer.OrdinalIgnoreCase).Take(6).ToList(),
                Game = game?.Slug
            });
        }

        /// <summary>Başlık, kategori ve metinde oyun adı ya da takma adı geçiyorsa o oyun (yoksa akışın varsayılanı).</summary>
        public static NewsGame? DetectGame(FeedItem item, IReadOnlyList<NewsGame> games)
        {
            var hay = " " + (item.Title + " " + string.Join(" ", item.Categories) + " " + NewsFeedReader.Truncate(item.Excerpt, 600)).ToLowerInvariant() + " ";
            NewsGame? best = null; var bestPos = int.MaxValue;
            foreach (var g in games)
                foreach (var key in g.Aliases.Prepend(g.Name).Where(k => k.Length >= 3))
                {
                    var pos = hay.IndexOf(" " + key.ToLowerInvariant(), StringComparison.Ordinal);
                    if (pos >= 0 && pos < bestPos) { best = g; bestPos = pos; }
                }
            return best ?? games.FirstOrDefault(g => g.Slug == item.DefaultGame);
        }
    }

    /// <summary>
    /// Claude ile Türkçe başlık, 2-3 cümlelik özet, can alıcı noktalar ve etiketler (yapılandırılmış JSON çıktısı).
    /// Kaynak metin kopyalanmaz; yalnızca akıştaki kısa metinden özgün bir özet yazılır.
    /// </summary>
    public class ClaudeNewsSummarizer : INewsSummarizer
    {
        private const string SystemPrompt = """
            You write news briefs for ESPORTSNews, a Turkish esports website. You receive one news item from an
            English-language esports news feed (title, excerpt, categories) and return a JSON brief in natural,
            fluent Turkish for Turkish esports fans.

            Rules:
            - Use only facts that appear in the input. Never invent results, quotes, dates or numbers.
            - Write in your own words; do not translate sentences one-to-one and never copy more than a few
              consecutive words from the source.
            - Keep team, player, tournament and game names in their original spelling (e.g. NAVI, Team Vitality, VCT, IEM Katowice).
            - title: an informative Turkish headline, at most 110 characters, no clickbait, no emoji.
            - summary: 2-3 sentences that tell what happened and why it matters.
            - key_points: 2-4 short bullet points with the most striking facts (names, scores, prize money, dates, transfers).
            - tags: 3-6 short tags: the game, teams, players or tournaments named, and one topic tag in Turkish
              such as Transfer, Maç sonucu, Turnuva, Duyuru, Kadro, Yama, Yayın, Sektör.
            - game: the slug of the game the item is mainly about, chosen from the list given in the request, or null.
            - is_esports: false when the item is not about esports or the competitive scene (game deals, buying
              guides, redeem codes, general entertainment). When false, still fill the other fields briefly.
            """;

        private static readonly Dictionary<string, JsonElement> Schema = new()
        {
            ["type"] = JsonSerializer.SerializeToElement("object"),
            ["additionalProperties"] = JsonSerializer.SerializeToElement(false),
            ["required"] = JsonSerializer.SerializeToElement(new[] { "is_esports", "title", "summary", "key_points", "tags", "game" }),
            ["properties"] = JsonSerializer.SerializeToElement(new Dictionary<string, object>
            {
                ["is_esports"] = new { type = "boolean" },
                ["title"] = new { type = "string" },
                ["summary"] = new { type = "string" },
                ["key_points"] = new { type = "array", items = new { type = "string" } },
                ["tags"] = new { type = "array", items = new { type = "string" } },
                ["game"] = new { type = new[] { "string", "null" } },
            }),
        };

        private readonly AnthropicClient _client;
        private readonly NewsAiOptions _options;
        private readonly ILogger<ClaudeNewsSummarizer> _logger;

        public ClaudeNewsSummarizer(AnthropicClient client, IOptions<NewsOptions> options, ILogger<ClaudeNewsSummarizer> logger)
        {
            _client = client;
            _options = options.Value.Ai;
            _logger = logger;
        }

        public bool IsAi => true;

        public async Task<NewsSummary?> SummarizeAsync(FeedItem item, IReadOnlyList<NewsGame> games, CancellationToken ct)
        {
            var input = $"""
                Games (slug: name): {string.Join(", ", games.Select(g => $"{g.Slug}: {g.Name}"))}

                Source: {item.SourceName}
                Title: {item.Title}
                Categories: {string.Join(", ", item.Categories)}
                Excerpt: {NewsFeedReader.Truncate(item.Excerpt, 2500)}
                """;

            var parameters = new MessageCreateParams
            {
                Model = _options.Model,
                MaxTokens = 2000,
                System = SystemPrompt,
                Messages = [new BetaUserMessageParam { Content = input }],
                OutputConfig = new BetaOutputConfig
                {
                    Effort = _options.Effort switch { "medium" => Effort.Medium, "high" => Effort.High, _ => Effort.Low },
                    Format = new BetaJsonOutputFormat { Schema = Schema },
                },
            };
            if (SupportsServerFallback(_options.Model))
            {
                // Güvenlik sınıflandırıcısı reddederse istek aynı çağrıda uygun bir modele yönlendirilir.
                parameters = parameters with { Betas = ["server-side-fallback-2026-07-01"], Fallbacks = new Default() };
            }

            var response = await _client.Beta.Messages.Create(parameters, ct);
            if (response.StopReason == "refusal" || response.StopReason == "max_tokens")
            {
                _logger.LogWarning("Haber özeti üretilemedi ({Reason}): {Title}", response.StopReason, item.Title);
                return null;
            }
            var json = string.Concat(response.Content.Select(b => b.Value).OfType<BetaTextBlock>().Select(t => t.Text));
            var summary = JsonSerializer.Deserialize<NewsSummary>(json);
            if (summary == null || string.IsNullOrWhiteSpace(summary.Title) || string.IsNullOrWhiteSpace(summary.Summary)) return null;
            summary.FromAi = true;
            if (summary.Game != null && games.All(g => g.Slug != summary.Game)) summary.Game = null;
            return summary;
        }

        private static bool SupportsServerFallback(string model) =>
            model.StartsWith("claude-opus-5", StringComparison.Ordinal) || model.StartsWith("claude-fable-5", StringComparison.Ordinal)
            || model == "claude-sonnet-5-5";
    }
}
