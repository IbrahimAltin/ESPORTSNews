using System.Security.Cryptography;
using System.Text;
using ESPORTSNews.Data;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Security
{
    /// <summary>
    /// Telefon numaralarını düz metin olarak saklamamak için gizli anahtarlı özet (HMAC-SHA256).
    /// Telefon numaraları az sayıda olasılıktan oluştuğu için anahtarsız bir hash denenerek çözülebilir; anahtar bunu engeller.
    /// Anahtar: "Security:PhoneHashKey" (base64, en az 32 bayt) ya da ilk açılışta üretilen App_Data/phone-hash.key (git'e girmez).
    /// Anahtar kaybolursa telefonla giriş çalışmaz (e-posta ve kullanıcı adıyla giriş etkilenmez); bu yüzden yedeklenmelidir.
    /// </summary>
    public sealed class PhoneHasher
    {
        private readonly byte[] _key;

        public PhoneHasher(IConfiguration config, IWebHostEnvironment env, ILogger<PhoneHasher> logger)
        {
            var configured = config["Security:PhoneHashKey"];
            if (!string.IsNullOrWhiteSpace(configured))
            {
                _key = Convert.FromBase64String(configured.Trim());
                if (_key.Length < 32) throw new InvalidOperationException("Security:PhoneHashKey en az 32 bayt (base64) olmalı.");
                return;
            }
            var dir = Path.Combine(env.ContentRootPath, "App_Data");
            var path = Path.Combine(dir, "phone-hash.key");
            if (File.Exists(path))
            {
                _key = Convert.FromBase64String(File.ReadAllText(path).Trim());
                return;
            }
            Directory.CreateDirectory(dir);
            _key = RandomNumberGenerator.GetBytes(64);
            File.WriteAllText(path, Convert.ToBase64String(_key));
            logger.LogWarning("Telefon özet anahtarı oluşturuldu: {Path}. Bu dosyayı yedekleyin ve paylaşmayın; canlı ortamda Security:PhoneHashKey ayarlayın.", path);
        }

        /// <summary>
        /// Numarayı tek biçime getirir (+905321234567). Türkiye numaraları başında + olmadan da yazılabilir
        /// (0532..., 532..., 90532...); diğer ülkeler + ya da 00 ile başlamalı. Geçersizse null.
        /// </summary>
        public static string? Normalize(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var s = raw.Trim();
            if (s.Any(c => char.IsLetter(c) || c == '@')) return null;
            var international = s.StartsWith('+') || s.StartsWith("00");
            var digits = new string(s.Where(char.IsAsciiDigit).ToArray());
            if (s.StartsWith("00")) digits = digits[2..];
            if (!international)
            {
                if (digits.Length == 11 && digits[0] == '0') digits = "90" + digits[1..];
                else if (digits.Length == 10 && digits[0] != '0') digits = "90" + digits;
                else if (!(digits.Length == 12 && digits.StartsWith("90"))) return null;
            }
            if (digits.Length < 8 || digits.Length > 15 || digits[0] == '0') return null;
            return "+" + digits;
        }

        /// <summary>Biçimlenmiş numaranın özeti (64 karakter, küçük harf onaltılık). Geçersiz numarada null.</summary>
        public string? Hash(string? raw)
        {
            var normalized = Normalize(raw);
            if (normalized == null) return null;
            return Convert.ToHexString(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(normalized))).ToLowerInvariant();
        }

        /// <summary>
        /// Eski kayıtlardaki düz metin telefon numaralarını özete çevirir ve düz metni siler (her açılışta, iş kalmadıysa hiçbir şey yapmaz).
        /// Aynı numara iki hesapta varsa ilki numarayı tutar; geçersiz numaralar yalnızca silinir.
        /// </summary>
        public async Task<int> MigrateLegacyAsync(AppDbContext db, ILogger logger, CancellationToken ct = default)
        {
            var users = await db.Users.Where(u => u.LegacyPhoneNumber != null).OrderBy(u => u.Id).ToListAsync(ct);
            if (users.Count == 0) return 0;
            var taken = (await db.Users.Where(u => u.PhoneHash != null).Select(u => u.PhoneHash!).ToListAsync(ct)).ToHashSet();
            foreach (var u in users)
            {
                var hash = Hash(u.LegacyPhoneNumber);
                if (u.PhoneHash == null && hash != null && taken.Add(hash)) u.PhoneHash = hash;
                u.LegacyPhoneNumber = null;
            }
            await db.SaveChangesAsync(ct);
            logger.LogInformation("{Count} hesabın telefon numarası özete çevrildi, düz metin silindi.", users.Count);
            return users.Count;
        }
    }
}
