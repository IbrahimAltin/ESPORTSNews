using System.ComponentModel.DataAnnotations;

namespace ESPORTSNews.Models.Community
{
    /// <summary>Öne çıkarılabilen etkinlik türü (Faz 11a-5).</summary>
    public enum FeaturedKind
    {
        /// <summary>Başlık ve bağlantıyla özel duyuru.</summary>
        Custom = 0,
        Quiz = 1,
        ArenaTournament = 2,
        Season = 3,
        /// <summary>Turnuva ağacı tahmini (RefId: PandaScore turnuvasının yerel kimliği).</summary>
        Bracket = 4,
        /// <summary>Haftanın klibi (her zaman o haftanın oylaması).</summary>
        ClipWeek = 5,
        /// <summary>Tahmin Ligi (maç tahmini).</summary>
        Pickem = 6,
        /// <summary>Ortak yayın (Faz 11a-6).</summary>
        WatchParty = 7
    }

    /// <summary>
    /// Faz 11a-5: yöneticinin ana sayfanın ve Etkinlikler sayfasının en üstüne yerleştirdiği etkinlik. Hedef etkinlik bitince
    /// ya da görünürlük süresi dolunca kendiliğinden gösterilmez. En fazla üç tanesi, sıraya göre gösterilir.
    /// </summary>
    public class FeaturedEvent
    {
        public int Id { get; set; }

        public FeaturedKind Kind { get; set; }

        /// <summary>Hedef etkinliğin kimliği (quiz, Arena turnuvası, sezon, ağaç); klip haftası, Tahmin Ligi ve özelde boş.</summary>
        public int? RefId { get; set; }

        /// <summary>Özel duyuruda başlık; diğerlerinde isteğe bağlı başlık değişikliği.</summary>
        [MaxLength(80)]
        public string? Title { get; set; }

        /// <summary>Kartta kısa açıklama (isteğe bağlı).</summary>
        [MaxLength(160)]
        public string? Subtitle { get; set; }

        /// <summary>Özel duyurunun bağlantısı: site içi yol ya da https adresi.</summary>
        [MaxLength(300)]
        public string? Url { get; set; }

        /// <summary>Görünür olma aralığı (UTC); boşsa sınırsız.</summary>
        public DateTime? ShowFrom { get; set; }
        public DateTime? ShowUntil { get; set; }

        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;

        public int CreatedById { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
