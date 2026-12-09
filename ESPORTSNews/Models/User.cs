using System.ComponentModel.DataAnnotations;

namespace ESPORTSNews.Models
{
    public class User
    {
        public int Id { get; set; }

        [Required]
        public string Username { get; set; } = "";

        [Required]
        public string FullName { get; set; } = "";

        [Required]
        [EmailAddress]
        public string Email { get; set; } = "";

        [Required]
        [Phone]
        public string PhoneNumber { get; set; } = "";

        /// <summary>
        /// ASP.NET Core PasswordHasher ile üretilmiş şifre özeti (hash). Düz metin şifre tutulmaz.
        /// Sütun adı geriye dönük uyumluluk için "Password" olarak kalır.
        /// </summary>
        [Required]
        public string Password { get; set; } = "";

        public DateTime EnrollmentDate { get; set; }

        /// <summary>Topluluk rolü: Üye, Moderatör, Admin, Süper Admin. Yalnızca RoleSecurity üzerinden değiştirilir.</summary>
        public ESPORTSNews.Models.Community.UserRole Role { get; set; }

        /// <summary>
        /// Rolün HMAC-SHA256 imzası (kullanıcı kimliği + kullanıcı adı + rol, sunucudaki gizli anahtarla).
        /// Veritabanında Role sütunu elle değiştirilirse imza tutmaz ve yetki verilmez.
        /// </summary>
        [System.ComponentModel.DataAnnotations.MaxLength(64)]
        public string? RoleSignature { get; set; }

        /// <summary>Moderatör tarafından susturulduysa bu tarihe kadar yorum yazamaz.</summary>
        public DateTime? MutedUntil { get; set; }
    }
}
