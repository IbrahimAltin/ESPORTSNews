using ESPORTSNews.Services.Esports.Providers;
using ESPORTSNews.Services.Live;
using Microsoft.Extensions.Options;

namespace ESPORTSNews.Services.Esports
{
    /// <summary>Arka planda belirli aralıklarla <see cref="EsportsSyncService"/>'i çalıştırır.</summary>
    public class EsportsSyncWorker : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly EsportsSyncOptions _options;
        private readonly ILogger<EsportsSyncWorker> _logger;

        public EsportsSyncWorker(IServiceScopeFactory scopeFactory, IOptions<EsportsSyncOptions> options, ILogger<EsportsSyncWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _options = options.Value;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_options.Enabled)
            {
                _logger.LogInformation("E-spor senkronu kapalı (EsportsSync:Enabled = false).");
                return;
            }

            using (var scope = _scopeFactory.CreateScope())
            {
                var providers = scope.ServiceProvider.GetServices<IEsportsDataProvider>();
                if (!providers.Any(p => p.IsConfigured))
                {
                    _logger.LogWarning("Hiçbir e-spor veri sağlayıcısı yapılandırılmamış. PandaScore token'ını appsettings.Local.json içindeki " +
                                       "PandaScore:ApiKey alanına yazın. Site başlangıç verisiyle çalışmaya devam eder.");
                    return;
                }
            }

            // Uygulama açılışını yavaşlatmamak için kısa bir gecikme.
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(Math.Max(1, _options.MatchIntervalMinutes)));
            var nextCatalog = DateTime.UtcNow;
            do
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var sync = scope.ServiceProvider.GetRequiredService<EsportsSyncService>();
                    await sync.SyncAllAsync(stoppingToken);
                    await scope.ServiceProvider.GetRequiredService<MatchNotificationService>().ProcessAsync(stoppingToken);
                    // Turnuva ağaçları ve ağaç tahminlerinin sonuçlandırılması (Faz 11a-1).
                    // Her turnuva en fazla BracketIntervalMinutes'ta bir yenilenir (seçimi servis yapar).
                    await sync.SyncBracketsAsync(stoppingToken);
                    await scope.ServiceProvider.GetRequiredService<ESPORTSNews.Services.Pickem.BracketService>().SettleAsync(stoppingToken);
                    // Biten maçların Pick'em tahminlerini sonuçlandır (Faz 8).
                    var pickem = scope.ServiceProvider.GetRequiredService<ESPORTSNews.Services.Pickem.PickemService>();
                    await pickem.SettleAsync(stoppingToken);
                    await pickem.RemindAsync(stoppingToken);
                    // Önemli maçlar için otomatik topluluk konusu ve haftalık yayıncı raporu (Faz 9).
                    var autoPosts = scope.ServiceProvider.GetRequiredService<ESPORTSNews.Services.Community.AutoPostService>();
                    await autoPosts.ProcessMatchThreadsAsync(stoppingToken);
                    await autoPosts.ProcessWeeklyReportAsync(stoppingToken);
                    await scope.ServiceProvider.GetRequiredService<LiveNotifier>().LiveUpdatedAsync("matches", stoppingToken);

                    if (DateTime.UtcNow >= nextCatalog)
                    {
                        nextCatalog = DateTime.UtcNow.AddHours(Math.Max(1, _options.CatalogIntervalHours));
                        await sync.SyncCatalogAsync(stoppingToken);
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "E-spor senkron turu başarısız oldu.");
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
    }
}
