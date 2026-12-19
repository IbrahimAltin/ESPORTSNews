using ESPORTSNews.Data;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Live
{
    /// <summary>
    /// Canlı güncelleme kanalı (Faz 4). Herkes "liveUpdated" olayını alır; giriş yapmış kullanıcı kendi
    /// "user-{id}" grubuna eklenir ve favori takım bildirimlerini anında görür.
    /// </summary>
    public class LiveHub : Hub
    {
        public const string Path = "/hubs/live";

        private readonly AppDbContext _db;

        public LiveHub(AppDbContext db) => _db = db;

        public static string UserGroup(int userId) => $"user-{userId}";
        public static string ArenaTournamentGroup(int id) => $"arena-t-{id}";
        public static string ArenaMatchGroup(int id) => $"arena-m-{id}";
        public static string QuizGroup(int id) => $"quiz-{id}";
        public static string WatchGroup(int id) => $"watch-{id}";

        /// <summary>Ortak yayın sayfası açık (Faz 11a-6): sohbet ve mini tahmin haberleri.</summary>
        public Task WatchParty(int partyId) =>
            partyId > 0 ? Groups.AddToGroupAsync(Context.ConnectionId, WatchGroup(partyId)) : Task.CompletedTask;

        /// <summary>Quiz sayfası açık (Faz 11a-4): cevap sayısı ve değişiklik haberleri.</summary>
        public Task WatchQuiz(int quizId) =>
            quizId > 0 ? Groups.AddToGroupAsync(Context.ConnectionId, QuizGroup(quizId)) : Task.CompletedTask;

        /// <summary>Arena turnuva ya da maç sayfası açık: değişiklik haberlerini almak için gruba katıl (Faz 10c).
        /// Haber yalnızca "değişti" der; sayfa içeriği yetkiye göre sunucudan yeniden alınır.</summary>
        public async Task WatchArena(int tournamentId, int matchId)
        {
            if (tournamentId > 0) await Groups.AddToGroupAsync(Context.ConnectionId, ArenaTournamentGroup(tournamentId));
            if (matchId > 0) await Groups.AddToGroupAsync(Context.ConnectionId, ArenaMatchGroup(matchId));
        }

        public override async Task OnConnectedAsync()
        {
            var username = Context.GetHttpContext()?.Session.GetString("Username");
            if (!string.IsNullOrEmpty(username))
            {
                var userId = await _db.Users.Where(u => u.Username == username).Select(u => (int?)u.Id).FirstOrDefaultAsync();
                if (userId != null)
                    await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId.Value));
            }
            await base.OnConnectedAsync();
        }
    }

    /// <summary>Arka plan işçilerinin sayfalara haber vermesi için küçük yardımcı.</summary>
    public class LiveNotifier
    {
        private readonly IHubContext<LiveHub> _hub;
        private readonly ILogger<LiveNotifier> _logger;
        private readonly ESPORTSNews.Services.Push.WebPushService? _push;

        public LiveNotifier(IHubContext<LiveHub> hub, ILogger<LiveNotifier> logger, IServiceProvider services)
        {
            _hub = hub;
            _logger = logger;
            _push = services.GetService<ESPORTSNews.Services.Push.WebPushService>();
        }

        /// <summary>Maç ya da izleyici verisi değişti: açık sayfalar kendini yeniler.</summary>
        public async Task LiveUpdatedAsync(string source, CancellationToken ct = default)
        {
            try
            {
                await _hub.Clients.All.SendAsync("liveUpdated", new { source, at = DateTime.UtcNow }, ct);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "liveUpdated gönderilemedi.");
            }
        }

        /// <summary>Arena turnuvası ya da maçı değişti (Faz 10c): açık sayfalar kendini yeniler.</summary>
        public async Task ArenaChangedAsync(int tournamentId, int? matchId, CancellationToken ct = default)
        {
            try
            {
                var payload = new { t = tournamentId, m = matchId ?? 0 };
                var groups = new List<string> { LiveHub.ArenaTournamentGroup(tournamentId) };
                if (matchId > 0) groups.Add(LiveHub.ArenaMatchGroup(matchId.Value));
                await _hub.Clients.Groups(groups).SendAsync("arenaUpdated", payload, ct);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "arenaUpdated gönderilemedi.");
            }
        }

        /// <summary>Quiz değişti ya da yeni cevap geldi (Faz 11a-4).</summary>
        public async Task QuizChangedAsync(int quizId, object payload, CancellationToken ct = default)
        {
            try { await _hub.Clients.Group(LiveHub.QuizGroup(quizId)).SendAsync("quizUpdated", payload, ct); }
            catch (Exception ex) { _logger.LogDebug(ex, "quizUpdated gönderilemedi."); }
        }

        /// <summary>Ortak yayın olayı (Faz 11a-6): "watchChat" (yeni/silinen mesaj) ya da "watchUpdated" (tahmin, durum).</summary>
        public async Task WatchAsync(int partyId, string evt, object payload, CancellationToken ct = default)
        {
            try { await _hub.Clients.Group(LiveHub.WatchGroup(partyId)).SendAsync(evt, payload, ct); }
            catch (Exception ex) { _logger.LogDebug(ex, "{Event} gönderilemedi.", evt); }
        }

        public async Task NotifyUserAsync(int userId, object payload, CancellationToken ct = default)
        {
            try
            {
                await _hub.Clients.Group(LiveHub.UserGroup(userId)).SendAsync("notification", payload, ct);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Bildirim gönderilemedi.");
            }

            // Kullanıcı tarayıcı bildirimine izin verdiyse telefon/masaüstüne de gönder (Faz 9). Bekletmez.
            if (_push == null) return;
            var json = System.Text.Json.JsonSerializer.SerializeToElement(payload);
            string? Get(string name) => json.TryGetProperty(name, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString()
                : json.TryGetProperty(char.ToLowerInvariant(name[0]) + name[1..], out v) && v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString() : null;
            var title = Get("Title");
            if (string.IsNullOrEmpty(title)) return;
            var id = json.TryGetProperty("Id", out var idEl) ? idEl.ToString() : null;
            var url = id != null ? $"/Notifications/Open/{id}" : Get("Url");
            _ = Task.Run(async () =>
            {
                try { await _push.SendAsync(userId, title, Get("Body"), url, Get("type"), CancellationToken.None); }
                catch (Exception ex) { _logger.LogDebug(ex, "Anlık bildirim gönderilemedi."); }
            });
        }
    }
}
