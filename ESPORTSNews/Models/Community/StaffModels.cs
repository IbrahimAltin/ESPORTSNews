using System.ComponentModel.DataAnnotations;

namespace ESPORTSNews.Models.Community
{
    /// <summary>Rol değişikliklerinin denetim kaydı (kim, kimi, hangi rolden hangisine, ne zaman).</summary>
    public class RoleAudit
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public User User { get; set; } = null!;
        public UserRole OldRole { get; set; }
        public UserRole NewRole { get; set; }
        /// <summary>Değiştiren süper admin; sistem (kurulum, imza kontrolü) ise null.</summary>
        public int? ChangedById { get; set; }
        public User? ChangedBy { get; set; }
        [MaxLength(200)]
        public string Reason { get; set; } = "";
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    public enum ContactType
    {
        General = 0,
        EditorApplication = 1,
        Advertising = 2,
        Partnership = 3,
        Media = 4,
        Api = 5,
        DataCorrection = 6,
        Bug = 7
    }

    public enum ContactStatus
    {
        New = 0,
        InReview = 1,
        Approved = 2,
        Rejected = 3,
        Closed = 4
    }

    /// <summary>İletişim formundan gelen mesaj ya da topluluk editörü (Moderatör) başvurusu.</summary>
    public class ContactMessage
    {
        public int Id { get; set; }
        public ContactType Type { get; set; }
        public ContactStatus Status { get; set; }

        [MaxLength(100)]
        public string Name { get; set; } = "";
        [MaxLength(200)]
        public string Email { get; set; } = "";
        [MaxLength(120)]
        public string? Company { get; set; }
        [MaxLength(150)]
        public string Subject { get; set; } = "";
        [MaxLength(3000)]
        public string Message { get; set; } = "";

        /// <summary>Gönderen giriş yapmışsa (editör başvurusunda zorunlu).</summary>
        public int? UserId { get; set; }
        public User? User { get; set; }

        // Editör başvurusu alanları
        [MaxLength(200)]
        public string? Games { get; set; }
        [MaxLength(1500)]
        public string? Experience { get; set; }
        [MaxLength(300)]
        public string? SampleUrl { get; set; }

        /// <summary>Gönderenin IP adresinin anahtarlı özeti (yalnızca hız sınırı için; IP'nin kendisi saklanmaz).</summary>
        [MaxLength(64)]
        public string? SenderHash { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public int? ReviewedById { get; set; }
        public User? ReviewedBy { get; set; }
        public DateTime? ReviewedAt { get; set; }
        [MaxLength(1000)]
        public string? ReviewNote { get; set; }
    }
}
