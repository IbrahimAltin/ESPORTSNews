using ESPORTSNews.Data;
using ESPORTSNews.Services.Live;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ESPORTSNews.Services.Esports.Streams
{
    /// <summary>Arka planda belirli aralıklarla <see cref="LiveStreamCollector"/>'ı çalıştırır.</summary>
    public class LiveStreamWorker : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IEnumerable<ILiveStreamSource> _sources;
        private readonly LiveStreamOptions _options;
        private readonly ILogger<LiveStreamWorker> _logger;

        public LiveStreamWorker(IServiceScopeFactory scopeFactory, IEnumerable<ILiveStreamSource> sources,
            IOptions<LiveStreamOptions> options, ILogger<LiveStreamWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _sources = sources;
            _options = options.Value;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_options.Enabled)
            {
                _logger.LogInformation("Canlı yayın toplayıcı kapalı (LiveStreams:Enabled = false).");
                return;
            }
            if (!_sources.Any(s => s.IsConfigured))
            {
                _logger.LogWarning("Twitch ve Kick kimlik bilgileri tanımlı değil; canlı yayın ve izleyici sayıları toplanmayacak. " +
                                   "appsettings.Local.json'a Twitch:ClientId/ClientSecret ve Kick:ClientId/ClientSecret ekleyin.");
                return;
            }

            // Maç senkronunun ilk turunu bitirmesine fırsat ver.
            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);

            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(30, _options.IntervalSeconds)));
            var nextCleanup = DateTime.UtcNow.AddMinutes(5);
            do
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    await scope.ServiceProvider.GetRequiredService<LiveStreamCollector>().CollectAsync(stoppingToken);
                    await scope.ServiceProvider.GetRequiredService<LiveNotifier>().LiveUpdatedAsync("streams", stoppingToken);

                    if (DateTime.UtcNow >= nextCleanup)
                    {
                        nextCleanup = DateTime.UtcNow.AddHours(6);
                        await CleanupAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), stoppingToken);
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Canlı yayın toplama turu başarısız oldu.");
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }

        /// <summary>Eski izleyici geçmişini siler; tablolar sınırsız büyümez.</summary>
        private async Task CleanupAsync(AppDbContext db, CancellationToken ct)
        {
            var streamCutoff = DateTime.UtcNow.AddDays(-Math.Max(1, _options.StreamSnapshotRetentionDays));
            var gameCutoff = DateTime.UtcNow.AddDays(-Math.Max(1, _options.GameSnapshotRetentionDays));
            var a = await db.StreamSnapshots.Where(s => s.CapturedAt < streamCutoff).ExecuteDeleteAsync(ct);
            var b = await db.GameViewerSnapshots.Where(s => s.CapturedAt < gameCutoff).ExecuteDeleteAsync(ct);
            var dayCutoff = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-Math.Max(14, _options.DailyStatRetentionDays)));
            b += await db.StreamDailyStats.Where(d => d.Day < dayCutoff).ExecuteDeleteAsync(ct);
            if (a + b > 0) _logger.LogInformation("Eski izleyici geçmişi temizlendi: {Streams} yayın, {Games} oyun kaydı.", a, b);

            // Gizlilik politikası: sonuçlanan iletişim mesajları ve başvurular en fazla 1 yıl saklanır.
            var contactCutoff = DateTime.UtcNow.AddDays(-365);
            var c = await db.ContactMessages
                .Where(m => m.Status != ESPORTSNews.Models.Community.ContactStatus.New
                            && m.Status != ESPORTSNews.Models.Community.ContactStatus.InReview
                            && (m.ReviewedAt ?? m.CreatedAt) < contactCutoff)
                .ExecuteDeleteAsync(ct);
            if (c > 0) _logger.LogInformation("Süresi dolan {Count} iletişim mesajı silindi.", c);
        }
    }
}
