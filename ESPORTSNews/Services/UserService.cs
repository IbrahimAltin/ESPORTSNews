using ESPORTSNews.Data;
using ESPORTSNews.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

namespace ESPORTSNews.Services
{
    public class UserService
    {
        private readonly AppDbContext _context;
        private readonly IPasswordHasher<User> _passwordHasher;

        public UserService(AppDbContext context, IPasswordHasher<User> passwordHasher)
        {
            _context = context;
            _passwordHasher = passwordHasher;
        }

        public async Task<User?> Authenticate(string emailOrPhone, string password)
        {
            if (string.IsNullOrWhiteSpace(emailOrPhone) || string.IsNullOrEmpty(password))
                return null;

            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.Email == emailOrPhone || u.PhoneNumber == emailOrPhone);
            if (user == null)
                return null;

            var result = VerifyPassword(user, password);
            if (result == PasswordVerificationResult.Failed)
                return null;

            if (result == PasswordVerificationResult.SuccessRehashNeeded)
            {
                // Eski (düz metin) kayıtları ya da eski hash formatını ilk başarılı girişte güncelle.
                user.Password = _passwordHasher.HashPassword(user, password);
            }
            // Bildirimler kullanıcının sitede kullandığı dille yazılır.
            user.PreferredLanguage = L.Lang;
            await _context.SaveChangesAsync();

            return user;
        }

        /// <summary>Sistem ve yönetim için ayrılmış kullanıcı adları (taklit edilmesin).</summary>
        private static readonly string[] ReservedNames = { "esportsnews", "esportsnews-sistem", "admin", "administrator", "yonetim", "yönetim", "sistem", "moderator", "moderatör" };

        public async Task<string> Register(User user, string plainPassword)
        {
            if (ReservedNames.Contains(user.Username.Trim().ToLowerInvariant()))
                return L.T("Bu kullanıcı adı ayrılmış, başka bir ad seç.");

            if (await _context.Users.AnyAsync(u => u.Username == user.Username))
                return L.T("Kullanıcı adı zaten kullanılıyor.");

            if (user.Email.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase))
                return L.T("Geçerli bir e-posta adresi gir.");

            if (await _context.Users.AnyAsync(u => u.Email == user.Email))
                return L.T("E-posta zaten kullanılıyor.");

            if (await _context.Users.AnyAsync(u => u.PhoneNumber == user.PhoneNumber))
                return L.T("Telefon numarası zaten kullanılıyor.");

            user.Password = _passwordHasher.HashPassword(user, plainPassword);
            user.EnrollmentDate = DateTime.Now;
            user.PreferredLanguage = L.Lang;
            _context.Users.Add(user);
            await _context.SaveChangesAsync();
            return RegisterSuccess;
        }

        public const string RegisterSuccess = "Kayıt başarılı!";

        /// <summary>Dil menüsünden seçilen dili üyeye kaydeder (bildirim ve push dili).</summary>
        public async Task SetLanguageAsync(string username, string lang)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == username);
            if (user == null || user.PreferredLanguage == lang) return;
            user.PreferredLanguage = lang;
            await _context.SaveChangesAsync();
        }

        private PasswordVerificationResult VerifyPassword(User user, string password)
        {
            if (LooksHashed(user.Password))
                return _passwordHasher.VerifyHashedPassword(user, user.Password, password);

            // Hash'lenmemiş eski kayıt: düz metinle karşılaştır, eşleşirse ilk girişte hash'lenir.
            return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(user.Password), Encoding.UTF8.GetBytes(password))
                ? PasswordVerificationResult.SuccessRehashNeeded
                : PasswordVerificationResult.Failed;
        }

        /// <summary>PasswordHasher çıktısı mı? (Base64; v3 formatı 0x01, v2 formatı 0x00 ile başlar.)</summary>
        private static bool LooksHashed(string stored)
        {
            var buffer = new byte[stored.Length];
            if (!Convert.TryFromBase64String(stored, buffer, out var len)) return false;
            return (len >= 61 && buffer[0] == 0x01) || (len == 49 && buffer[0] == 0x00);
        }
    }
}
