using System.ComponentModel.DataAnnotations;
using ESPORTSNews.Models.Esports;

namespace ESPORTSNews.Models.Community
{
    /// <summary>Klibin barındığı site. Dosya yüklenmez; yalnızca bağlantı saklanır.</summary>
    public enum ClipPlatform
    {
        Twitch = 0,
        YouTube = 1,
        /// <summary>Kick'in resmi klip gömme oynatıcısı yok: klip Kick'te açılır.</summary>
        Kick = 2
    }

    /// <summary>
    /// Faz 11a-3: haftanın klibi. Üyeler oyun kliplerini bağlantıyla paylaşır, topluluk oylar. Hafta (pazartesi 00:00 TSİ)
    /// bitince en çok oy alan klipler sıralanır, sahiplerine sadakat puanı verilir, kazanan ana sayfada ve toplulukta öne çıkar.
    /// </summary>
    public class Clip
    {
        public int Id { get; set; }

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        public int? GameId { get; set; }
        public Game? Game { get; set; }

        [Required, MaxLength(80)]
        public string Title { get; set; } = "";

        public ClipPlatform Platform { get; set; }

        /// <summary>Twitch klip adı, YouTube video kimliği ya da Kick klip kimliği (yalnızca güvenli karakterler).</summary>
        [Required, MaxLength(120)]
        public string VideoKey { get; set; } = "";

        /// <summary>Kanal adı (Kick'te bağlantı için gerekli; Twitch'te varsa).</summary>
        [MaxLength(60)]
        public string? Channel { get; set; }

        /// <summary>Doğrulanmış kaynaktan yeniden kurulan bağlantı (üyenin yazdığı metin değil).</summary>
        [Required, MaxLength(300)]
        public string SourceUrl { get; set; } = "";

        /// <summary>Klibin yarıştığı haftanın başlangıcı (pazartesi 00:00 TSİ, UTC olarak).</summary>
        public DateTime WeekStart { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public int VoteCount { get; set; }

        /// <summary>Hafta sonuçlanınca ilk üçe girdiyse sırası (1-3).</summary>
        public int? Rank { get; set; }
        public int PointsAwarded { get; set; }

        /// <summary>Moderatör kaldırdıysa (oylamada ve listelerde görünmez).</summary>
        public DateTime? HiddenAt { get; set; }
        public int? HiddenById { get; set; }

        public List<ClipVote> Votes { get; set; } = new();
    }

    public class ClipVote
    {
        public int Id { get; set; }

        public int ClipId { get; set; }
        public Clip Clip { get; set; } = null!;

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        /// <summary>Haftalık oy sınırını saymak için klibin haftası.</summary>
        public DateTime WeekStart { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Sonuçlanmış hafta (bir kez sonuçlandırılır).</summary>
    public class ClipWeek
    {
        public int Id { get; set; }
        public DateTime WeekStart { get; set; }
        public DateTime SettledAt { get; set; } = DateTime.UtcNow;
        public int? WinnerClipId { get; set; }
        public int? PostId { get; set; }
    }
}
