using System.Security.Cryptography;
using System.Text.Json;
using ESPORTSNews.Data;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Push
{
    /// <summary>
    /// Web Push için VAPID anahtar çifti (Faz 9). WebPush:PublicKey / WebPush:PrivateKey ayarlıysa onlar,
    /// yoksa App_Data/vapid.json otomatik üretilir (gitignore'da). Anahtar değişirse eski abonelikler geçersiz olur.
    /// </summary>
    public sealed class VapidKeys
    {
        public string PublicKey { get; }
        public string PrivateKey { get; }
        public string Subject { get; }

        public VapidKeys(IConfiguration config, IWebHostEnvironment env, ILogger<VapidKeys> logger)
        {
            Subject = config["WebPush:Subject"] is { Length: > 0 } s ? s : "mailto:iletisim@esportsnews.invalid";
            var pub = config["WebPush:PublicKey"];
            var priv = config["WebPush:PrivateKey"];
            if (!string.IsNullOrWhiteSpace(pub) && !string.IsNullOrWhiteSpace(priv))
            {
                PublicKey = pub.Trim();
                PrivateKey = priv.Trim();
                return;
            }
            var dir = Path.Combine(env.ContentRootPath, "App_Data");
            var path = Path.Combine(dir, "vapid.json");
            if (File.Exists(path))
            {
                var saved = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path))!;
                PublicKey = saved["publicKey"];
                PrivateKey = saved["privateKey"];
                return;
            }
            using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var p = ec.ExportParameters(true);
            var raw = new byte[65];
            raw[0] = 0x04;
            p.Q.X!.CopyTo(raw, 1);
            p.Q.Y!.CopyTo(raw, 33);
            PublicKey = Base64Url(raw);
            PrivateKey = Base64Url(p.D!);
            Directory.CreateDirectory(dir);
            File.WriteAllText(path, JsonSerializer.Serialize(new Dictionary<string, string> { ["publicKey"] = PublicKey, ["privateKey"] = PrivateKey }));
            logger.LogWarning("Web Push (VAPID) anahtarları oluşturuldu: {Path}. Paylaşmayın; canlı ortamda WebPush:PublicKey/PrivateKey ayarlayın.", path);
        }

        private static string Base64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>Site içi bildirimleri, kullanıcı izin verdiyse telefon/masaüstü anlık bildirimi olarak da gönderir.</summary>
    public class WebPushService
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly PushServiceClient _client;
        private readonly ILogger<WebPushService> _logger;

        public WebPushService(IServiceScopeFactory scopes, IHttpClientFactory http, VapidKeys keys, ILogger<WebPushService> logger)
        {
            _scopes = scopes;
            _logger = logger;
            _client = new PushServiceClient(http.CreateClient("webpush"))
            {
                DefaultAuthentication = new VapidAuthentication(keys.PublicKey, keys.PrivateKey) { Subject = keys.Subject }
            };
        }

        public async Task SendAsync(int userId, string title, string? body, string? url, string? tag, CancellationToken ct)
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var subs = await db.PushSubscriptions.Where(s => s.UserId == userId).ToListAsync(ct);
            if (subs.Count == 0) return;

            var payload = JsonSerializer.Serialize(new { title, body, url = url ?? "/Notifications", tag });
            foreach (var s in subs)
            {
                var sub = new PushSubscription { Endpoint = s.Endpoint };
                sub.SetKey(PushEncryptionKeyName.P256DH, s.P256dh);
                sub.SetKey(PushEncryptionKeyName.Auth, s.Auth);
                try
                {
                    await _client.RequestPushMessageDeliveryAsync(sub, new PushMessage(payload)
                    {
                        Topic = tag, Urgency = PushMessageUrgency.Normal, TimeToLive = 6 * 3600
                    }, ct);
                    s.LastSuccessAt = DateTime.UtcNow;
                    s.FailureCount = 0;
                }
                catch (PushServiceClientException ex) when ((int)ex.StatusCode is 404 or 410)
                {
                    db.PushSubscriptions.Remove(s); // tarayıcı aboneliği iptal etmiş
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    s.FailureCount++;
                    if (s.FailureCount >= 10) db.PushSubscriptions.Remove(s);
                    _logger.LogDebug(ex, "Anlık bildirim gönderilemedi (abonelik {Id}).", s.Id);
                }
            }
            await db.SaveChangesAsync(ct);
        }
    }
}
