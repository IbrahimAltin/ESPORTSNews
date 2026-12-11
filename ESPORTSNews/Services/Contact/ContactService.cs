using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using ESPORTSNews.Data;
using ESPORTSNews.Models.Community;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Services.Live;
using ESPORTSNews.Services.Security;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Contact
{
    /// <summary>İletişim formu girdisi.</summary>
    public class ContactForm
    {
        public ContactType Type { get; set; } = ContactType.General;
        public string? Name { get; set; }
        public string? Email { get; set; }
        public string? Company { get; set; }
        public string? Subject { get; set; }
        public string? Message { get; set; }
        public string? Games { get; set; }
        public string? Experience { get; set; }
        public string? SampleUrl { get; set; }
        /// <summary>Bot tuzağı: görünmez alan, doluysa mesaj sessizce yok sayılır.</summary>
        public string? Website { get; set; }
        public bool Consent { get; set; }
    }

    public static class ContactDisplay
    {
        public static string TypeName(ContactType t) => t switch
        {
            ContactType.EditorApplication => L.T("Topluluk editörü başvurusu"),
            ContactType.Advertising => L.T("Reklam ve sponsorluk"),
            ContactType.Partnership => L.T("İş birliği"),
            ContactType.Media => L.T("Basın ve medya"),
            ContactType.Api => L.T("API ve veri erişimi"),
            ContactType.DataCorrection => L.T("Veri düzeltme (takım, kadro, maç)"),
            ContactType.Bug => L.T("Hata bildirimi"),
            _ => L.T("Genel soru ve öneri")
        };

        public static string StatusName(ContactStatus s) => s switch
        {
            ContactStatus.InReview => L.T("İnceleniyor"),
            ContactStatus.Approved => L.T("Onaylandı"),
            ContactStatus.Rejected => L.T("Reddedildi"),
            ContactStatus.Closed => L.T("Kapatıldı"),
            _ => L.T("Yeni")
        };
    }

    public class ContactService
    {
        private readonly AppDbContext _db;
        private readonly RoleSecurity _roles;
        private readonly RoleSigningKey _key;
        private readonly int _maxPerHour;

        public ContactService(AppDbContext db, RoleSecurity roles, RoleSigningKey key, IConfiguration config)
        {
            _db = db;
            _roles = roles;
            _key = key;
            _maxPerHour = Math.Max(1, config.GetValue("Contact:MaxPerHour", 3));
        }

        private string? HashSender(string? ip) => string.IsNullOrEmpty(ip) ? null
            : Convert.ToHexString(HMACSHA256.HashData(_key.Key, Encoding.UTF8.GetBytes("contact|" + ip)));

        private static string Clean(string? s, int max)
        {
            s = (s ?? "").Trim();
            return s.Length > max ? s[..max] : s;
        }

        /// <summary>Kullanıcının bekleyen (yeni ya da incelenen) editör başvurusu.</summary>
        public Task<ContactMessage?> PendingApplicationAsync(int userId, CancellationToken ct = default)
            => _db.ContactMessages.AsNoTracking()
                .Where(m => m.UserId == userId && m.Type == ContactType.EditorApplication
                            && (m.Status == ContactStatus.New || m.Status == ContactStatus.InReview))
                .OrderByDescending(m => m.CreatedAt).FirstOrDefaultAsync(ct);

        /// <summary>Mesajı doğrular ve kaydeder. Hata varsa açıklamasını döner.</summary>
        public async Task<string?> SubmitAsync(ContactForm f, SessionUser? user, string? ip, CancellationToken ct = default)
        {
            if (!string.IsNullOrEmpty(f.Website)) return null; // bot: başarılı gibi davran
            if (!Enum.IsDefined(f.Type)) return L.T("Geçersiz konu.");

            var name = Clean(f.Name, 100);
            var email = Clean(f.Email, 200);
            var message = Clean(f.Message, 3000);
            if (name.Length < 2) return L.T("Adınızı yazın.");
            if (!new EmailAddressAttribute().IsValid(email) || !email.Contains('.')) return L.T("Geçerli bir e-posta adresi yazın.");
            if (!f.Consent) return L.T("Bilgilerinizin bu mesajı yanıtlamak için kullanılmasını onaylamanız gerekiyor.");

            var sender = HashSender(ip);
            var since = DateTime.UtcNow.AddHours(-1);
            // Üyeler hesap başına, misafirler (anahtarlı IP özeti ile) bağlantı başına sınırlanır.
            var recent = user != null
                ? await _db.ContactMessages.CountAsync(m => m.CreatedAt >= since && m.UserId == user.Id, ct)
                : await _db.ContactMessages.CountAsync(m => m.CreatedAt >= since && m.UserId == null && sender != null && m.SenderHash == sender, ct);
            if (recent >= _maxPerHour) return L.T("Kısa sürede çok fazla mesaj gönderdiniz. Lütfen bir saat sonra tekrar deneyin.");

            var msg = new ContactMessage
            {
                Type = f.Type, Name = name, Email = email, Company = NullIfEmpty(Clean(f.Company, 120)),
                Subject = Clean(f.Subject, 150), Message = message, UserId = user?.Id, SenderHash = sender
            };

            if (f.Type == ContactType.EditorApplication)
            {
                if (user == null) return L.T("Editör başvurusu için giriş yapmalısınız.");
                if (user.CanPost) return L.T("Zaten konu açabiliyorsunuz.");
                if (await PendingApplicationAsync(user.Id, ct) != null) return L.T("İncelenmeyi bekleyen bir başvurunuz zaten var.");
                msg.Games = Clean(f.Games, 200);
                msg.Experience = Clean(f.Experience, 1500);
                msg.SampleUrl = NullIfEmpty(Clean(f.SampleUrl, 300));
                if (msg.Games.Length < 2) return L.T("Hangi oyunlar hakkında yazacağınızı belirtin.");
                if (msg.Experience.Length < 30) return L.T("Deneyiminizi biraz daha ayrıntılı anlatın (en az 30 karakter).");
                if (msg.SampleUrl != null && !(Uri.TryCreate(msg.SampleUrl, UriKind.Absolute, out var u) && (u.Scheme == "https" || u.Scheme == "http")))
                    return L.T("Örnek bağlantı http(s) ile başlamalı.");
                if (message.Length < 20) return L.T("Neden editör olmak istediğinizi birkaç cümleyle yazın.");
                msg.Subject = $"Editör başvurusu: {user.Username}";
            }
            else
            {
                if (msg.Subject.Length < 3) return L.T("Bir konu başlığı yazın.");
                if (message.Length < 10) return L.T("Mesajınız en az 10 karakter olmalı.");
            }

            _db.ContactMessages.Add(msg);
            if (f.Type == ContactType.EditorApplication)
            {
                // Başvuruyu inceleyebilecek ekibe (Admin ve üstü) bildirim.
                var staff = await _db.Users.AsNoTracking().Where(u => u.Role >= UserRole.Admin)
                    .Select(u => new { u.Id, u.Username, u.Role, u.RoleSignature }).ToListAsync(ct);
                foreach (var s in staff.Where(s => _roles.IsValid(s.Id, s.Username, s.Role, s.RoleSignature)))
                    _db.Notifications.Add(new Notification
                    {
                        UserId = s.Id, Type = NotificationType.Moderation,
                        Title = $"Yeni editör başvurusu: {user!.Username}", Url = "/Admin/Messages?type=EditorApplication"
                    });
            }
            await _db.SaveChangesAsync(ct);
            return null;
        }

        /// <summary>
        /// Mesajın durumunu günceller. Editör başvurusunu onaylamak yalnızca süper admine açıktır ve
        /// başvurana Moderatör rolünü (imzalı) verir.
        /// </summary>
        public async Task<string> ReviewAsync(int id, ContactStatus status, string? note, SessionUser reviewer, CancellationToken ct = default)
        {
            var msg = await _db.ContactMessages.Include(m => m.User).FirstOrDefaultAsync(m => m.Id == id, ct);
            if (msg == null) return L.T("Mesaj bulunamadı.");
            if (status == ContactStatus.Approved)
            {
                if (msg.Type != ContactType.EditorApplication) return L.T("Yalnızca başvurular onaylanabilir.");
                if (!reviewer.IsSuperAdmin) return L.T("Başvuruyu onaylayıp rol vermek süper admine aittir.");
                if (msg.User == null) return L.T("Başvuran üye silinmiş.");
            }
            var previous = msg.Status;
            msg.Status = status;
            msg.ReviewNote = NullIfEmpty(Clean(note, 1000)) ?? msg.ReviewNote;
            msg.ReviewedById = reviewer.Id;
            msg.ReviewedAt = DateTime.UtcNow;

            if (msg.Type == ContactType.EditorApplication && msg.User != null && previous != status)
            {
                if (status == ContactStatus.Approved)
                {
                    var current = _roles.Effective(msg.User.Id, msg.User.Username, msg.User.Role, msg.User.RoleSignature);
                    if (current < UserRole.Moderator)
                    {
                        await _roles.SetRoleAsync(msg.User, UserRole.Moderator, reviewer.Id, $"Editör başvurusu #{msg.Id} onaylandı", ct);
                        return $"{msg.User.Username} artık Moderatör (editör).";
                    }
                }
                else if (status == ContactStatus.Rejected)
                    _db.Notifications.Add(new Notification
                    {
                        UserId = msg.User.Id, Type = NotificationType.Moderation,
                        Title = L.For(msg.User.PreferredLanguage, "Editör başvurun bu sefer olumlu sonuçlanmadı"),
                        Body = msg.ReviewNote, Url = "/Contact"
                    });
            }
            await _db.SaveChangesAsync(ct);
            return $"#{msg.Id} durumu: {ContactDisplay.StatusName(status)}.";
        }

        private static string? NullIfEmpty(string s) => string.IsNullOrWhiteSpace(s) ? null : s;
    }
}
