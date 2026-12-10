using System.ComponentModel.DataAnnotations;
using ESPORTSNews.Models.Esports;

namespace ESPORTSNews.Models.News
{
    /// <summary>Özetin nasıl üretildiği.</summary>
    public enum NewsSummarySource
    {
        /// <summary>Akıştaki (RSS) kısa açıklama; çeviri ve yapay zekâ yok.</summary>
        Feed = 0,
        /// <summary>Claude ile Türkçe başlık, özet, öne çıkanlar ve etiketler.</summary>
        Ai = 1
    }

    /// <summary>
    /// Dış kaynaklardan (RSS) toplanan e-spor haberi. Haberin tam metni saklanmaz; yalnızca kendi
    /// özetimiz, öne çıkan noktalar, etiketler ve kaynağa bağlantı tutulur.
    /// </summary>
    public class NewsArticle
    {
        public int Id { get; set; }

        [MaxLength(80)]
        public string SourceName { get; set; } = "";

        /// <summary>Haberin kaynaktaki adresi (tekil).</summary>
        [MaxLength(600)]
        public string SourceUrl { get; set; } = "";

        [MaxLength(300)]
        public string OriginalTitle { get; set; } = "";

        [MaxLength(300)]
        public string Title { get; set; } = "";

        [MaxLength(220)]
        public string Slug { get; set; } = "";

        [MaxLength(1500)]
        public string Summary { get; set; } = "";

        /// <summary>Can alıcı noktalar, satır satır.</summary>
        [MaxLength(1500)]
        public string KeyPoints { get; set; } = "";

        /// <summary>Etiketler, virgülle ayrılmış (ör. "CS2,NAVI,Transfer").</summary>
        [MaxLength(400)]
        public string Tags { get; set; } = "";

        public int? GameId { get; set; }
        public Game? Game { get; set; }

        public NewsSummarySource SummarySource { get; set; }
        public bool IsHidden { get; set; }

        public DateTime PublishedAt { get; set; }
        public DateTime FetchedAt { get; set; } = DateTime.UtcNow;

        public IEnumerable<string> TagList => Tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        public IEnumerable<string> KeyPointList => KeyPoints.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}
