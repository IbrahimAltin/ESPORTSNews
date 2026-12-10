using ESPORTSNews.Data;
using ESPORTSNews.Models.Reports;
using ESPORTSNews.Services.Live;
using ESPORTSNews.Services.Push;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Controllers
{
    /// <summary>Tarayıcı anlık bildirim (Web Push) aboneliği (Faz 9). Yalnızca giriş yapmış ve izin vermiş kullanıcılar.</summary>
    [Route("Push")]
    public class PushController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CurrentUser _current;
        private readonly VapidKeys _keys;

        public PushController(AppDbContext db, CurrentUser current, VapidKeys keys)
        {
            _db = db;
            _current = current;
            _keys = keys;
        }

        public record SubscriptionInput(string Endpoint, SubscriptionKeys Keys);
        public record SubscriptionKeys(string P256dh, string Auth);

        [HttpGet("PublicKey")]
        public IActionResult PublicKey() => Json(new { publicKey = _keys.PublicKey });

        [HttpPost("Subscribe")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Subscribe([FromBody] SubscriptionInput input, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return Unauthorized();
            if (input?.Keys == null || !Uri.TryCreate(input.Endpoint, UriKind.Absolute, out var uri) || uri.Scheme != "https"
                || input.Endpoint.Length > 600 || string.IsNullOrEmpty(input.Keys.P256dh) || string.IsNullOrEmpty(input.Keys.Auth))
                return BadRequest();

            var existing = await _db.PushSubscriptions.FirstOrDefaultAsync(s => s.Endpoint == input.Endpoint, ct);
            if (existing == null)
            {
                // Kullanıcı başına en fazla 10 tarayıcı; en eskisi silinir.
                var mine = await _db.PushSubscriptions.Where(s => s.UserId == user.Id).OrderBy(s => s.CreatedAt).ToListAsync(ct);
                if (mine.Count >= 10) _db.PushSubscriptions.Remove(mine[0]);
                _db.PushSubscriptions.Add(new PushSubscriptionEntity
                {
                    UserId = user.Id, Endpoint = input.Endpoint, P256dh = input.Keys.P256dh[..Math.Min(200, input.Keys.P256dh.Length)],
                    Auth = input.Keys.Auth[..Math.Min(100, input.Keys.Auth.Length)]
                });
            }
            else
            {
                existing.UserId = user.Id;
                existing.P256dh = input.Keys.P256dh;
                existing.Auth = input.Keys.Auth;
                existing.FailureCount = 0;
            }
            await _db.SaveChangesAsync(ct);
            return Ok(new { ok = true });
        }

        [HttpPost("Unsubscribe")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Unsubscribe([FromBody] SubscriptionInput input, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return Unauthorized();
            await _db.PushSubscriptions.Where(s => s.UserId == user.Id && s.Endpoint == input.Endpoint).ExecuteDeleteAsync(ct);
            return Ok(new { ok = true });
        }
    }
}
