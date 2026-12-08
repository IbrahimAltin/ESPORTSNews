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
            do
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    await scope.ServiceProvider.GetRequiredService<LiveStreamCollector>().CollectAsync(stoppingToken);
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
    }
}
