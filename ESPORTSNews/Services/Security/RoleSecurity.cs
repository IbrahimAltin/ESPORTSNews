using System.Security.Cryptography;
using System.Text;
using ESPORTSNews.Data;
using ESPORTSNews.Models;
using ESPORTSNews.Models.Community;
using ESPORTSNews.Models.Esports;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Security
{
    /// <summary>
    /// Rol imzalama anahtarı. "Security:RoleSigningKey" (base64, en az 32 bayt) ayarlıysa o kullanılır;
    /// yoksa ilk açılışta App_Data/role-signing.key dosyasına rastgele bir anahtar üretilir (git'e girmez).
    /// Anahtar kaybolursa tüm yetkiler geçersiz olur ve süper admin kurulum kodu yeniden üretilir.
    /// </summary>
    public sealed class RoleSigningKey
    {
        public byte[] Key { get; }

        public RoleSigningKey(IConfiguration config, IWebHostEnvironment env, ILogger<RoleSigningKey> logger)
        {
            var configured = config["Security:RoleSigningKey"];
            if (!string.IsNullOrWhiteSpace(configured))
            {
                Key = Convert.FromBase64String(configured.Trim());
                if (Key.Length < 32) throw new InvalidOperationException("Security:RoleSigningKey en az 32 bayt (base64) olmalı.");
                return;
            }
            var dir = Path.Combine(env.ContentRootPath, "App_Data");
            var path = Path.Combine(dir, "role-signing.key");
            if (File.Exists(path))
            {
                Key = Convert.FromBase64String(File.ReadAllText(path).Trim());
                return;
            }
            Directory.CreateDirectory(dir);
            Key = RandomNumberGenerator.GetBytes(64);
            File.WriteAllText(path, Convert.ToBase64String(Key));
            logger.LogWarning("Rol imzalama anahtarı oluşturuldu: {Path}. Bu dosyayı paylaşmayın; canlı ortamda Security:RoleSigningKey ayarlayın.", path);
        }
    }

    /// <summary>
    /// Rolleri veritabanında HMAC-SHA256 ile imzalar ve doğrular. Rol yalnızca buradan değiştirilir;
    /// her değişiklik RoleAudits tablosuna yazılır.
    /// </summary>
    public class RoleSecurity
    {
        private readonly RoleSigningKey _key;
        private readonly AppDbContext _db;
        private readonly ILogger<RoleSecurity> _logger;

        public RoleSecurity(RoleSigningKey key, AppDbContext db, ILogger<RoleSecurity> logger)
        {
            _key = key;
            _db = db;
            _logger = logger;
        }

        public string Sign(int userId, string username, UserRole role)
        {
            var payload = Encoding.UTF8.GetBytes($"esn-role-v1|{userId}|{username.ToLowerInvariant()}|{(int)role}");
            return Convert.ToHexString(HMACSHA256.HashData(_key.Key, payload));
        }

        public bool IsValid(int userId, string username, UserRole role, string? signature)
        {
            if (role == UserRole.Member) return true;
            if (string.IsNullOrEmpty(signature)) return false;
            var expected = Encoding.ASCII.GetBytes(Sign(userId, username, role));
            var actual = Encoding.ASCII.GetBytes(signature);
            return CryptographicOperations.FixedTimeEquals(expected, actual);
        }

        /// <summary>İmzası tutan rolü döner; tutmuyorsa Üye.</summary>
        public UserRole Effective(int userId, string username, UserRole role, string? signature)
            => IsValid(userId, username, role, signature) ? role : UserRole.Member;

        /// <summary>Rolü imzalayarak atar, denetim kaydı ve bildirim ekler. SaveChanges çağırır.</summary>
        public async Task SetRoleAsync(User target, UserRole role, int? changedById, string reason, CancellationToken ct = default)
        {
            var old = Effective(target.Id, target.Username, target.Role, target.RoleSignature);
            target.Role = role;
            target.RoleSignature = role == UserRole.Member ? null : Sign(target.Id, target.Username, role);
            _db.RoleAudits.Add(new RoleAudit
            {
                UserId = target.Id, OldRole = old, NewRole = role, ChangedById = changedById,
                Reason = reason.Length > 200 ? reason[..200] : reason
            });
            if (old != role)
                _db.Notifications.Add(new Notification
                {
                    UserId = target.Id, Type = NotificationType.Moderation,
                    Title = L.For(target.PreferredLanguage, "Rolün güncellendi: {0}", L.For(target.PreferredLanguage, CommunityDisplay.RoleKey(role))),
                    Body = role >= UserRole.Moderator ? L.For(target.PreferredLanguage, "Artık toplulukta konu ve anket açabilirsin.") : null,
                    Url = "/Community"
                });
            await _db.SaveChangesAsync(ct);
        }

        public async Task<bool> HasSuperAdminAsync(CancellationToken ct = default)
        {
            var candidates = await _db.Users.AsNoTracking().Where(u => u.Role == UserRole.SuperAdmin)
                .Select(u => new { u.Id, u.Username, u.RoleSignature }).ToListAsync(ct);
            return candidates.Any(u => IsValid(u.Id, u.Username, UserRole.SuperAdmin, u.RoleSignature));
        }

        /// <summary>İmzası tutmayan (elle yazılmış ya da eski) rolleri Üye'ye düşürür.</summary>
        public async Task<int> RevokeInvalidAsync(CancellationToken ct = default)
        {
            var staff = await _db.Users.Where(u => u.Role != UserRole.Member).ToListAsync(ct);
            var invalid = staff.Where(u => !IsValid(u.Id, u.Username, u.Role, u.RoleSignature)).ToList();
            foreach (var u in invalid)
            {
                _logger.LogWarning("Geçersiz rol imzası: {User} ({Role}) Üye'ye düşürüldü.", u.Username, u.Role);
                _db.RoleAudits.Add(new RoleAudit { UserId = u.Id, OldRole = u.Role, NewRole = UserRole.Member, Reason = "İmza geçersiz" });
                u.Role = UserRole.Member;
                u.RoleSignature = null;
            }
            if (invalid.Count > 0) await _db.SaveChangesAsync(ct);
            return invalid.Count;
        }
    }

    /// <summary>
    /// İlk süper admin kurulumu. Geçerli bir süper admin yokken açılışta tek kullanımlık bir kod üretilir ve
    /// yalnızca sunucu konsoluna yazılır; giriş yapmış kullanıcı /Admin/Kurulum sayfasında bu kodu girerek
    /// süper admin olur. 5 hatalı denemede kod yenilenir.
    /// </summary>
    public sealed class AdminSetupState
    {
        private readonly object _lock = new();
        private readonly ILogger<AdminSetupState> _logger;
        private string? _code;
        private int _failures;

        public AdminSetupState(ILogger<AdminSetupState> logger) => _logger = logger;

        public bool IsOpen { get { lock (_lock) return _code != null; } }

        public void Open()
        {
            lock (_lock)
            {
                _code = Convert.ToHexString(RandomNumberGenerator.GetBytes(6));
                _failures = 0;
                _logger.LogWarning("Süper admin yok. Kurulum kodu: {Code}  →  giriş yapıp /Admin/Kurulum sayfasına girin.", _code);
            }
        }

        public void Close() { lock (_lock) { _code = null; _failures = 0; } }

        /// <summary>Kodu doğrular; doğruysa kod kapanır (tek kullanımlık).</summary>
        public bool TryConsume(string? code)
        {
            lock (_lock)
            {
                if (_code == null || string.IsNullOrWhiteSpace(code)) return false;
                var ok = CryptographicOperations.FixedTimeEquals(
                    Encoding.ASCII.GetBytes(_code), Encoding.ASCII.GetBytes(code.Trim().ToUpperInvariant()));
                if (ok) { _code = null; return true; }
                if (++_failures >= 5)
                {
                    _logger.LogWarning("Kurulum kodu 5 kez yanlış girildi, yeni kod üretiliyor.");
                    _code = null;
                }
            }
            if (!IsOpen) Open();
            return false;
        }
    }
}
