using Microsoft.Extensions.Options;

namespace ESPORTSNews.Services.Esports.Liquipedia
{
    /// <summary>Saatte bir, kadrosu yenilenme zamanı gelen takımları Liquipedia'dan günceller.</summary>
    public class LiquipediaWorker : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly LiquipediaOptions _options;
        private readonly ILogger<LiquipediaWorker> _logger;

        public LiquipediaWorker(IServiceScopeFactory scopeFactory, IOptions<LiquipediaOptions> options, ILogger<LiquipediaWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _options = options.Value;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_options.IsConfigured)
            {
                _logger.LogInformation("Liquipedia anahtarı tanımlı değil; koç ve kadro geçmişi Liquipedia'dan çekilmeyecek.");
                return;
            }

            // PandaScore senkronu takımları oluştursun diye ilk tur biraz bekler.
            await Task.Delay(TimeSpan.FromSeconds(45), stoppingToken);
            using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
            do
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    await scope.ServiceProvider.GetRequiredService<LiquipediaRosterSync>().RunAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Liquipedia kadro turu başarısız oldu.");
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
    }
}
