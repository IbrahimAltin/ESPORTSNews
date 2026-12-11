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

        /// <summary>
        /// Telefon numarasının gizli anahtarlı özeti (HMAC-SHA256, PhoneHasher). Numaranın kendisi saklanmaz;
        /// giriş ve "bu numara kullanılıyor mu" kontrolü özet karşılaştırılarak yapılır.
        /// </summary>
        [System.ComponentModel.DataAnnotations.MaxLength(64)]
        public string? PhoneHash { get; set; }

        /// <summary>
        /// Eski kayıtlardaki düz metin numara (sütun adı "PhoneNumber"). Açılışta özete çevrilip silinir; yeni kayıtta hep boş.
        /// </summary>
        public string? LegacyPhoneNumber { get; set; }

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

        /// <summary>Sadakat puanı toplamı (PointTransactions'ın önbelleği, Faz 8). Gerçek para karşılığı yoktur.</summary>
        public int LoyaltyPoints { get; set; }

        /// <summary>Art arda doğru Pick'em tahmini sayısı ve en iyi seri.</summary>
        public int PredictionStreak { get; set; }
        public int BestPredictionStreak { get; set; }

        /// <summary>Hile şüphesiyle Pick'em'den çıkarıldı: tahmin yapamaz, liderlik tablosunda görünmez.</summary>
        public bool PickemBanned { get; set; }

        /// <summary>Sitede seçtiği dil (ör. "en"); bildirimler ve push bu dille yazılır. Boşsa Türkçe.</summary>
        [System.ComponentModel.DataAnnotations.MaxLength(8)]
        public string? PreferredLanguage { get; set; }
    }
}
