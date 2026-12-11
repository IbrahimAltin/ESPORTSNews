using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;

namespace ESPORTSNews.Services.Security
{
    /// <summary>
    /// Şifre deneme saldırılarına karşı hatalı giriş sınırı. Aynı hesap adına 15 dakikada 5, aynı bağlantıdan
    /// 15 dakikada 20 hatalı denemeden sonra giriş 15 dakika kapanır. Sayaçlar yalnızca bellekte tutulur ve
    /// IP adresi ile hesap adı anahtarlı özet olarak saklanır (veritabanına yazılmaz).
    /// </summary>
    public sealed class LoginThrottle
    {
        public const int MaxPerAccount = 5;
        public const int MaxPerIp = 20;
        public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

        private readonly IMemoryCache _cache;
        private readonly byte[] _salt = RandomNumberGenerator.GetBytes(32);

        public LoginThrottle(IMemoryCache cache) => _cache = cache;

        private sealed class Counter { public int Count; public DateTimeOffset Expires; }

        private string Key(string kind, string? value) =>
            "login:" + kind + ":" + Convert.ToHexString(HMACSHA256.HashData(_salt, Encoding.UTF8.GetBytes((value ?? "").Trim().ToLowerInvariant())));

        /// <summary>Giriş kapalıysa kalan süre (dakika, yukarı yuvarlanmış); açıksa null.</summary>
        public int? BlockedMinutes(string? ip, string? account)
        {
            var now = DateTimeOffset.UtcNow;
            foreach (var (key, max) in new[] { (Key("ip", ip), MaxPerIp), (Key("acc", account), MaxPerAccount) })
            {
                if (_cache.TryGetValue(key, out Counter? c) && c!.Count >= max && c.Expires > now)
                    return Math.Max(1, (int)Math.Ceiling((c.Expires - now).TotalMinutes));
            }
            return null;
        }

        public void Fail(string? ip, string? account)
        {
            foreach (var key in new[] { Key("ip", ip), Key("acc", account) })
            {
                var c = _cache.GetOrCreate(key, e =>
                {
                    e.AbsoluteExpirationRelativeToNow = Window;
                    return new Counter { Expires = DateTimeOffset.UtcNow + Window };
                })!;
                Interlocked.Increment(ref c.Count);
            }
        }

        public void Success(string? account) => _cache.Remove(Key("acc", account));
    }
}
