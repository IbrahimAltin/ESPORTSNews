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
        private readonly ESPORTSNews.Services.Security.PhoneHasher _phones;

        public UserService(AppDbContext context, IPasswordHasher<User> passwordHasher, ESPORTSNews.Services.Security.PhoneHasher phones)
        {
            _context = context;
            _passwordHasher = passwordHasher;
            _phones = phones;
        }

        /// <summary>Hesabı e-posta, telefon numarası ya da kullanıcı adıyla bulur (telefon özetiyle karşılaştırılır).</summary>
        public async Task<User?> FindByLoginAsync(string? identifier)
        {
            var id = identifier?.Trim();
            if (string.IsNullOrEmpty(id)) return null;
            if (id.Contains('@'))
                return await _context.Users.FirstOrDefaultAsync(u => u.Email == id);
            var phoneHash = _phones.Hash(id);
            if (phoneHash != null)
            {
                var byPhone = await _context.Users.FirstOrDefaultAsync(u => u.PhoneHash == phoneHash);
                if (byPhone != null) return byPhone;
            }
            return await _context.Users.FirstOrDefaultAsync(u => u.Username == id);
        }

        public async Task<User?> Authenticate(string identifier, string password)
        {
            if (string.IsNullOrWhiteSpace(identifier) || string.IsNullOrEmpty(password))
                return null;

            var user = await FindByLoginAsync(identifier);
            if (user == null || user.Email.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase))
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

        private static readonly System.Text.RegularExpressions.Regex UsernamePattern =
            new(@"^(?=.*\p{L})[\p{L}\p{N}_.\-]{3,24}$", System.Text.RegularExpressions.RegexOptions.Compiled);

        /// <summary>
        /// Kayıt formunu doğrular ve hesabı açar. Hatalar alan adıyla döner (ör. "username"); boşsa kayıt başarılıdır.
        /// Telefon numarası yalnızca özet olarak saklanır.
        /// </summary>
        public async Task<(User? User, Dictionary<string, string> Errors)> RegisterAsync(RegisterForm f)
        {
            var errors = new Dictionary<string, string>();
            var username = (f.Username ?? "").Trim();
            var fullName = (f.FullName ?? "").Trim();
            var email = (f.Email ?? "").Trim();
            var phoneHash = _phones.Hash(f.PhoneNumber);

            if (!UsernamePattern.IsMatch(username))
                errors["username"] = L.T("Kullanıcı adı 3-24 karakter olmalı; harf, rakam, nokta, tire ve alt çizgi kullanabilirsin.");
            else if (ReservedNames.Contains(username.ToLowerInvariant()))
                errors["username"] = L.T("Bu kullanıcı adı ayrılmış, başka bir ad seç.");
            else if (await _context.Users.AnyAsync(u => u.Username == username))
                errors["username"] = L.T("Kullanıcı adı zaten kullanılıyor.");

            if (fullName.Length < 2 || fullName.Length > 100)
                errors["fullName"] = L.T("Adını ve soyadını gir.");

            if (email.Length > 256 || !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email)
                || email.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase))
                errors["email"] = L.T("Geçerli bir e-posta adresi gir.");
            else if (await _context.Users.AnyAsync(u => u.Email == email))
                errors["email"] = L.T("E-posta zaten kullanılıyor.");

            if (phoneHash == null)
                errors["phoneNumber"] = L.T("Geçerli bir telefon numarası gir (ör. 0532 123 45 67 ya da +49 151 2345678).");
            else if (await _context.Users.AnyAsync(u => u.PhoneHash == phoneHash))
                errors["phoneNumber"] = L.T("Telefon numarası zaten kullanılıyor.");

            var password = f.Password ?? "";
            if (password.Length < 8 || password.Length > 128)
                errors["password"] = L.T("Şifre en az 8 karakter olmalı.");
            else if (password != f.ConfirmPassword)
                errors["confirmPassword"] = L.T("Şifreler uyuşmuyor.");

            if (!f.Consent)
                errors["consent"] = L.T("Devam etmek için onay kutusunu işaretle.");

            if (errors.Count > 0) return (null, errors);

            var user = new User
            {
                Username = username,
                FullName = fullName,
                Email = email,
                PhoneHash = phoneHash,
                EnrollmentDate = DateTime.UtcNow,
                PreferredLanguage = L.Lang
            };
            user.Password = _passwordHasher.HashPassword(user, password);
            _context.Users.Add(user);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Aynı anda iki kayıt: benzersiz indeks yakaladı.
                _context.Entry(user).State = EntityState.Detached;
                errors["username"] = L.T("Kullanıcı adı zaten kullanılıyor.");
                return (null, errors);
            }
            return (user, errors);
        }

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
