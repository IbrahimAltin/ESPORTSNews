using System.ComponentModel.DataAnnotations;
using ESPORTSNews.Models.Esports;

namespace ESPORTSNews.Models.Reports
{
    /// <summary>
    /// Bir yayının bir gündeki (UTC) izleyici özeti (Faz 9). Toplayıcı her turda günceller; ham anlık kayıt tutulmaz.
    /// Haftalık yayıncı raporu bu tablodan hesaplanır.
    /// </summary>
    public class StreamDailyStat
    {
        public long Id { get; set; }

        public int StreamId { get; set; }
        public LiveStream Stream { get; set; } = null!;

        public DateOnly Day { get; set; }

        /// <summary>Yayın dili (Twitch/Kick dil kodu, ör. "tr"). Gün içinde değişirse son değer.</summary>
        [MaxLength(16)]
        public string? Language { get; set; }

        public int? GameId { get; set; }

        public int PeakViewers { get; set; }
        public long ViewerSum { get; set; }

        /// <summary>Kaç turda canlı görüldü (ortalama = ViewerSum / Samples).</summary>
        public int Samples { get; set; }

        /// <summary>Yaklaşık yayın süresi (her turda tur aralığı kadar eklenir).</summary>
        public int LiveSeconds { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Tarayıcı anlık bildirim (Web Push) aboneliği (Faz 9). Kullanıcı izin verirse tarayıcı başına bir kayıt.</summary>
    public class PushSubscriptionEntity
    {
        public int Id { get; set; }

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        [MaxLength(600)]
        public string Endpoint { get; set; } = "";

        [MaxLength(200)]
        public string P256dh { get; set; } = "";

        [MaxLength(100)]
        public string Auth { get; set; } = "";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? LastSuccessAt { get; set; }
        public int FailureCount { get; set; }
    }
}
