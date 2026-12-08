using ESPORTSNews.Models.Esports;

namespace ESPORTSNews.Services.Esports.Streams
{
    /// <summary>
    /// Canlı yayın platformu (Twitch, Kick...) soyutlaması. Yeni bir platform eklemek için bu arayüzü
    /// uygulayan bir sınıf yazıp Program.cs'te kaydetmek yeterlidir.
    /// </summary>
    public interface ILiveStreamSource
    {
        StreamPlatform Platform { get; }

        /// <summary>İstemci kimliği/sırrı tanımlı mı? Değilse toplayıcı bu platformu atlar.</summary>
        bool IsConfigured { get; }

        /// <summary>Kategori adından ("VALORANT") platformdaki kategori kimliğini bulur.</summary>
        Task<string?> ResolveCategoryIdAsync(string categoryName, CancellationToken ct);

        /// <summary>Kategorideki canlı yayınları (en çok izlenenden başlayarak) en fazla <paramref name="maxStreams"/> adet getirir.</summary>
        Task<IReadOnlyList<SourceStream>> GetLiveStreamsAsync(string categoryId, int maxStreams, CancellationToken ct);

        /// <summary>Belirli kanalların (ör. maçın resmi yayınları) canlı olup olmadığını ve izleyici sayısını getirir.
        /// Sadece canlı olanlar döner.</summary>
        Task<IReadOnlyList<SourceStream>> GetChannelsAsync(IReadOnlyCollection<string> channels, CancellationToken ct);
    }

    public record SourceStream(
        string Channel,
        string? DisplayName,
        string Url,
        string? Title,
        string? Language,
        int ViewerCount,
        DateTime? StartedAt,
        string? ThumbnailUrl,
        IReadOnlyList<string> Tags,
        string? CategoryId);

    /// <summary>Client-credentials ile alınan uygulama token'ını süresi dolana kadar saklar.</summary>
    internal sealed class AppTokenCache
    {
        private readonly SemaphoreSlim _lock = new(1, 1);
        private string? _token;
        private DateTime _expiresAt;

        public async Task<string> GetAsync(Func<CancellationToken, Task<(string token, int expiresIn)>> fetch, CancellationToken ct)
        {
            if (_token != null && DateTime.UtcNow < _expiresAt) return _token;
            await _lock.WaitAsync(ct);
            try
            {
                if (_token != null && DateTime.UtcNow < _expiresAt) return _token;
                var (token, expiresIn) = await fetch(ct);
                _token = token;
                // Süre dolmadan 5 dakika önce yenile
                _expiresAt = DateTime.UtcNow.AddSeconds(Math.Max(60, expiresIn - 300));
                return token;
            }
            finally
            {
                _lock.Release();
            }
        }

        public void Invalidate() => _token = null;
    }
}
