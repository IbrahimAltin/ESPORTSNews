using System.ComponentModel.DataAnnotations;
using ESPORTSNews.Models.Esports;

namespace ESPORTSNews.Models.Community
{
    public enum WatchPlatform { Twitch = 0, Kick = 1 }

    /// <summary>
    /// Faz 11a-6: ortak yayın (yayıncıyla birlikte izleme etkinliği). Yönetici yayıncının Twitch ya da Kick kanalını,
    /// isteğe bağlı bir maçı ve saatleri girer. Sayfada gömülü yayın, canlı skor, sohbet ve mini tahminler bulunur.
    /// Yayıncıya para ya da puan aktarılmaz.
    /// </summary>
    public class WatchParty
    {
        public int Id { get; set; }

        [Required, MaxLength(100)]
        public string Title { get; set; } = "";

        [MaxLength(1000)]
        public string? Description { get; set; }

        public int? GameId { get; set; }
        public Game? Game { get; set; }

        /// <summary>İzlenen maç (PandaScore). Boş olabilir.</summary>
        public int? MatchId { get; set; }
        public Match? Match { get; set; }

        public WatchPlatform Platform { get; set; }

        /// <summary>Yayıncının kanal adı (ör. "wtcn").</summary>
        [Required, MaxLength(40)]
        public string Channel { get; set; } = "";

        /// <summary>Görünen yayıncı adı (isteğe bağlı).</summary>
        [MaxLength(60)]
        public string? StreamerName { get; set; }

        /// <summary>Kapak görseli: site içi yol ya da https adresi.</summary>
        [MaxLength(300)]
        public string? CoverUrl { get; set; }

        public DateTime StartsAt { get; set; }
        public DateTime EndsAt { get; set; }

        public bool IsPublished { get; set; }
        public DateTime? CancelledAt { get; set; }

        /// <summary>En az 15 dakika izleyen ya da sohbete yazan üyeye katılım puanı.</summary>
        public int ParticipationPoints { get; set; } = 5;

        public DateTime? StartedPostAt { get; set; }
        public DateTime? SettledAt { get; set; }
        public int? PostId { get; set; }

        public int CreatedById { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public List<WatchPrediction> Predictions { get; set; } = new();
    }

    /// <summary>Ortak yayın sohbet mesajı. Düz metin; silinen mesaj gösterilmez.</summary>
    public class WatchMessage
    {
        public long Id { get; set; }

        public int WatchPartyId { get; set; }
        public WatchParty WatchParty { get; set; } = null!;

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        [Required, MaxLength(300)]
        public string Body { get; set; } = "";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? DeletedAt { get; set; }
        public int? DeletedById { get; set; }
    }

    /// <summary>Üyenin yayın sırasında sayfada kaldığı süre ve yazdığı mesaj sayısı (katılım puanı için).</summary>
    public class WatchPresence
    {
        public int Id { get; set; }

        public int WatchPartyId { get; set; }
        public WatchParty WatchParty { get; set; } = null!;

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        public int Seconds { get; set; }
        public int Messages { get; set; }
        public DateTime FirstSeenAt { get; set; } = DateTime.UtcNow;
        public DateTime LastPingAt { get; set; } = DateTime.UtcNow;

        /// <summary>Sonuçlandırmada katılım şartını sağladı mı (rozetler bundan sayılır).</summary>
        public bool Qualified { get; set; }
        public int PointsAwarded { get; set; }
    }

    public class WatchReminder
    {
        public int Id { get; set; }
        public int WatchPartyId { get; set; }
        public WatchParty WatchParty { get; set; } = null!;
        public int UserId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? NotifiedAt { get; set; }
    }

    /// <summary>
    /// Mini tahmin: yönetici yayın sırasında hızlı bir soru açar ("İlk haritayı kim alır?"). Süre dolunca ya da elle
    /// kapanır; yönetici doğru seçeneği işaretleyince doğru bilenlere puan verilir. Yanlışa ceza yok, puan yatırılmaz.
    /// </summary>
    public class WatchPrediction
    {
        public int Id { get; set; }

        public int WatchPartyId { get; set; }
        public WatchParty WatchParty { get; set; } = null!;

        [Required, MaxLength(200)]
        public string Question { get; set; } = "";

        [Required, MaxLength(80)]
        public string Option1 { get; set; } = "";
        [Required, MaxLength(80)]
        public string Option2 { get; set; } = "";
        [MaxLength(80)]
        public string? Option3 { get; set; }
        [MaxLength(80)]
        public string? Option4 { get; set; }

        public DateTime OpensAt { get; set; } = DateTime.UtcNow;
        public DateTime ClosesAt { get; set; }

        /// <summary>Doğru bilene verilecek sadakat puanı.</summary>
        public int Points { get; set; } = 10;

        /// <summary>Doğru seçenek (1-4); sonuç girilene kadar boş.</summary>
        public int? Correct { get; set; }
        public DateTime? ResolvedAt { get; set; }
        public DateTime? CancelledAt { get; set; }

        public List<WatchPredictionPick> Picks { get; set; } = new();

        public List<string> Options()
        {
            var list = new List<string> { Option1, Option2 };
            if (!string.IsNullOrWhiteSpace(Option3)) list.Add(Option3!);
            if (!string.IsNullOrWhiteSpace(Option4)) list.Add(Option4!);
            return list;
        }
    }

    public class WatchPredictionPick
    {
        public int Id { get; set; }

        public int WatchPredictionId { get; set; }
        public WatchPrediction WatchPrediction { get; set; } = null!;

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        public int Choice { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public int PointsAwarded { get; set; }
    }
}
