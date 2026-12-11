using System.Security.Cryptography;
using System.Text.RegularExpressions;
using ESPORTSNews.Services.I18n;

namespace ESPORTSNews.Services.Arena
{
    /// <summary>
    /// Arena görselleri: ödül görselleri (herkese açık) ve skor ekran görüntüleri (yalnızca maçın takımları ve yöneticiler).
    /// Dosyalar wwwroot dışında, App_Data/arena-uploads altında saklanır (git'e girmez; sunucuda yedeklenmeli).
    /// Yalnızca PNG, JPEG ve WebP kabul edilir; tür dosyanın ilk baytlarından anlaşılır, uzantıya güvenilmez.
    /// </summary>
    public partial class ArenaUploads
    {
        public const long MaxBytes = 3 * 1024 * 1024;
        private readonly string _root;

        public ArenaUploads(IWebHostEnvironment env)
        {
            _root = Path.Combine(env.ContentRootPath, "App_Data", "arena-uploads");
        }

        [GeneratedRegex(@"^[a-f0-9]{32}\.(png|jpg|webp)$")]
        private static partial Regex NameRegex();

        private string Dir(bool isPublic) => Path.Combine(_root, isPublic ? "public" : "private");

        /// <summary>Dosyayı kaydeder. Hata metni (çevrilmiş) ya da dosya adı döner.</summary>
        public async Task<(string? Error, string? Name)> SaveAsync(IFormFile? file, bool isPublic, CancellationToken ct)
        {
            if (file == null || file.Length == 0) return (null, null);
            if (file.Length > MaxBytes) return (L.T("Görsel en fazla 3 MB olabilir."), null);
            var head = new byte[12];
            await using (var s = file.OpenReadStream())
            {
                var read = await s.ReadAsync(head, ct);
                if (read < 12) return (L.T("Yalnızca PNG, JPEG ya da WebP görsel yüklenebilir."), null);
            }
            var ext = Detect(head);
            if (ext == null) return (L.T("Yalnızca PNG, JPEG ya da WebP görsel yüklenebilir."), null);
            var name = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant() + "." + ext;
            var dir = Dir(isPublic);
            Directory.CreateDirectory(dir);
            await using (var outStream = File.Create(Path.Combine(dir, name)))
            await using (var s = file.OpenReadStream())
                await s.CopyToAsync(outStream, ct);
            return (null, name);
        }

        private static string? Detect(byte[] h)
        {
            if (h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47) return "png";
            if (h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) return "jpg";
            if (h[0] == 'R' && h[1] == 'I' && h[2] == 'F' && h[3] == 'F' && h[8] == 'W' && h[9] == 'E' && h[10] == 'B' && h[11] == 'P') return "webp";
            return null;
        }

        /// <summary>Kayıtlı dosyanın yolu ve türü; ad geçersizse ya da dosya yoksa null.</summary>
        public (string Path, string ContentType)? Find(string? name, bool isPublic)
        {
            if (name == null || !NameRegex().IsMatch(name)) return null;
            var path = Path.Combine(Dir(isPublic), name);
            if (!File.Exists(path)) return null;
            var type = name.EndsWith(".png") ? "image/png" : name.EndsWith(".webp") ? "image/webp" : "image/jpeg";
            return (path, type);
        }

        public void Delete(string? name, bool isPublic)
        {
            var f = Find(name, isPublic);
            if (f != null) try { File.Delete(f.Value.Path); } catch { /* yoksay */ }
        }
    }
}
