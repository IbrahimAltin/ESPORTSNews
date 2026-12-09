using System.Text.RegularExpressions;
using Ganss.Xss;
using Markdig;
using Microsoft.AspNetCore.Html;
using Microsoft.Extensions.Options;

namespace ESPORTSNews.Services.Community
{
    /// <summary>
    /// Kullanıcı metnini güvenli HTML'e çevirir: Markdown (ham HTML kapalı) → HTML temizleyici →
    /// dış bağlantılara nofollow/noopener. Yasaklı kelimeler yıldızlanır.
    /// </summary>
    public class ContentFormatter
    {
        private static readonly MarkdownPipeline PostPipeline = new MarkdownPipelineBuilder()
            .DisableHtml()
            .UseAutoLinks()
            .UseEmphasisExtras()
            .UsePipeTables()
            .UseSoftlineBreakAsHardlineBreak()
            .Build();

        private static readonly MarkdownPipeline CommentPipeline = new MarkdownPipelineBuilder()
            .DisableHtml()
            .UseAutoLinks()
            .UseSoftlineBreakAsHardlineBreak()
            .Build();

        private readonly HtmlSanitizer _sanitizer;
        private readonly Regex? _banned;

        public ContentFormatter(IOptions<CommunityOptions> options)
        {
            _sanitizer = new HtmlSanitizer();
            _sanitizer.AllowedTags.Clear();
            foreach (var t in new[] { "p", "br", "strong", "em", "del", "code", "pre", "blockquote", "ul", "ol", "li",
                                      "h2", "h3", "h4", "a", "hr", "table", "thead", "tbody", "tr", "th", "td" })
                _sanitizer.AllowedTags.Add(t);
            _sanitizer.AllowedAttributes.Clear();
            _sanitizer.AllowedAttributes.Add("href");
            _sanitizer.AllowedSchemes.Clear();
            _sanitizer.AllowedSchemes.Add("https");
            _sanitizer.AllowedSchemes.Add("http");
            _sanitizer.PostProcessNode += (_, e) =>
            {
                if (e.Node is AngleSharp.Dom.IElement el && el.TagName.Equals("a", StringComparison.OrdinalIgnoreCase))
                {
                    el.SetAttribute("rel", "nofollow noopener noreferrer ugc");
                    el.SetAttribute("target", "_blank");
                }
            };

            var words = options.Value.BannedWords.Where(w => !string.IsNullOrWhiteSpace(w)).Select(w => Regex.Escape(w.Trim())).ToList();
            if (words.Count > 0)
                _banned = new Regex(@"(?<![\p{L}\p{N}])(" + string.Join("|", words) + @")(?![\p{L}\p{N}])",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
        }

        /// <summary>Kaydetmeden önce: boşlukları toparlar ve yasaklı kelimeleri yıldızlar.</summary>
        public string Clean(string? text)
        {
            text = (text ?? "").Replace("\r\n", "\n").Trim();
            text = Regex.Replace(text, @"\n{3,}", "\n\n");
            return _banned == null ? text : _banned.Replace(text, m => new string('*', m.Value.Length));
        }

        public IHtmlContent RenderPost(string markdown) => Render(markdown, PostPipeline);

        public IHtmlContent RenderComment(string markdown) => Render(markdown, CommentPipeline);

        private IHtmlContent Render(string markdown, MarkdownPipeline pipeline)
        {
            var html = Markdown.ToHtml(markdown ?? "", pipeline);
            return new HtmlString(_sanitizer.Sanitize(html));
        }

        /// <summary>Listeler için düz metin özet.</summary>
        public static string Excerpt(string markdown, int max = 220)
        {
            var text = Markdown.ToPlainText(markdown ?? "").Replace('\n', ' ').Trim();
            text = Regex.Replace(text, @"\s{2,}", " ");
            return text.Length <= max ? text : text[..max].TrimEnd() + "…";
        }
    }
}
