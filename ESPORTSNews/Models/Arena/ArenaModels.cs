using System.ComponentModel.DataAnnotations;
using ESPORTSNews.Models.Esports;

namespace ESPORTSNews.Models.Arena
{
    // Faz 10a: site takımları (Arena). Profesyonel takımlardan (Team) ayrıdır; üyelerin kendi kurduğu,
    // topluluk turnuvalarına katılan takımlar.

    public enum SquadRole
    {
        Captain = 0,
        Player = 1
    }

    /// <summary>Üyelerin kurduğu takım. Bir oyuna bağlıdır; kaptan davetle oyuncu ekler.</summary>
    public class Squad
    {
        public int Id { get; set; }

        public int GameId { get; set; }
        public Game Game { get; set; } = null!;

        [Required, MaxLength(32)]
        public string Name { get; set; } = "";

        /// <summary>Kısa etiket (2-6 karakter, ör. "ESN").</summary>
        [Required, MaxLength(6)]
        public string Tag { get; set; } = "";

        [MaxLength(300)]
        public string? Description { get; set; }

        public int CaptainId { get; set; }
        public User Captain { get; set; } = null!;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>Takım dağıtıldıysa dolu; dağıtılan takım listelerde görünmez, adı yeniden kullanılabilir.</summary>
        public DateTime? DisbandedAt { get; set; }

        /// <summary>Tek kişilik turnuvalar (EA FC 1v1 gibi) için oyuncu adına otomatik açılan gizli takım.
        /// Takım listelerinde, takım bul panosunda ve oyun başına takım sınırında sayılmaz.</summary>
        public bool IsSolo { get; set; }

        public List<SquadMember> Members { get; set; } = new();
        public List<SquadInvite> Invites { get; set; } = new();
    }

    public class SquadMember
    {
        public int Id { get; set; }

        public int SquadId { get; set; }
        public Squad Squad { get; set; } = null!;

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        public SquadRole Role { get; set; }

        /// <summary>Oyundaki kullanıcı adı (oyun içi ad). İlk aşamada doğrulama yok, elle girilir.</summary>
        [Required, MaxLength(64)]
        public string InGameName { get; set; } = "";

        public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
    }

    public enum InviteKind
    {
        /// <summary>Kaptan bir oyuncuyu davet etti.</summary>
        Invite = 0,
        /// <summary>Oyuncu takıma katılmak istedi (takım bul panosundan); kaptan onaylar.</summary>
        JoinRequest = 1
    }

    public enum InviteStatus
    {
        Pending = 0,
        Accepted = 1,
        Declined = 2,
        Cancelled = 3
    }

    /// <summary>
    /// Takım daveti ya da katılma isteği. Site kullanıcı adıyla yapılan davette UserId doludur;
    /// e-postayla yapılan davette Email doludur, kişi o e-postayla kayıt olunca / giriş yapınca davet ona görünür.
    /// Token ile davet bağlantısı paylaşılabilir.
    /// </summary>
    public class SquadInvite
    {
        public int Id { get; set; }

        public int SquadId { get; set; }
        public Squad Squad { get; set; } = null!;

        public InviteKind Kind { get; set; }

        public int? UserId { get; set; }
        public User? User { get; set; }

        [MaxLength(256)]
        public string? Email { get; set; }

        [Required, MaxLength(32)]
        public string Token { get; set; } = "";

        public int CreatedById { get; set; }

        /// <summary>Katılma isteğinde oyuncunun yazdığı oyun içi ad ve kısa not.</summary>
        [MaxLength(64)]
        public string? InGameName { get; set; }

        [MaxLength(300)]
        public string? Message { get; set; }

        public InviteStatus Status { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddDays(7);
        public DateTime? RespondedAt { get; set; }
    }

    /// <summary>Üyenin bir oyundaki hesabı (oyun içi ad). Turnuva ve takım kaydında otomatik doldurulur.</summary>
    public class GameAccount
    {
        public int Id { get; set; }

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        public int GameId { get; set; }
        public Game Game { get; set; } = null!;

        [Required, MaxLength(64)]
        public string InGameName { get; set; } = "";

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    public enum LfgKind
    {
        /// <summary>Oyuncu takım arıyor.</summary>
        PlayerLookingForTeam = 0,
        /// <summary>Takım oyuncu arıyor.</summary>
        SquadLookingForPlayer = 1
    }

    /// <summary>Takım bul / oyuncu ara ilanı. 14 gün sonra kendiliğinden kapanır.</summary>
    public class LfgPost
    {
        public int Id { get; set; }

        public LfgKind Kind { get; set; }

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        public int GameId { get; set; }
        public Game Game { get; set; } = null!;

        /// <summary>Takım ilanında ilanı veren takım.</summary>
        public int? SquadId { get; set; }
        public Squad? Squad { get; set; }

        /// <summary>Oyuncu ilanında oyun içi ad.</summary>
        [MaxLength(64)]
        public string? InGameName { get; set; }

        /// <summary>Rol/pozisyon (ör. "AWP", "Destek").</summary>
        [MaxLength(64)]
        public string? Role { get; set; }

        /// <summary>Seviye/rank (ör. "Faceit 8", "Immortal").</summary>
        [MaxLength(64)]
        public string? Rank { get; set; }

        /// <summary>Uygun saatler (ör. "Hafta içi 21:00 sonrası").</summary>
        [MaxLength(80)]
        public string? Availability { get; set; }

        [Required, MaxLength(500)]
        public string Message { get; set; } = "";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddDays(14);
        public DateTime? ClosedAt { get; set; }
    }
}
