using System.Text.RegularExpressions;
using ESPORTSNews.Data;
using ESPORTSNews.Models.Esports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ESPORTSNews.Services.Esports.Streams
{
    public class LiveStreamOptions
    {
        public const string SectionName = "LiveStreams";

        public bool Enabled { get; set; } = true;

        /// <summary>Kaç saniyede bir yayınların taranacağı.</summary>
        public int IntervalSeconds { get; set; } = 60;

        /// <summary>Oyun başına platformdan en fazla kaç yayın okunacağı (izleyici toplamı bu yayınlardan hesaplanır).</summary>
        public int MaxStreamsPerGame { get; set; } = 500;

        /// <summary>Maça bağlı olmayan yayınlar bu izleyici sayısının altındaysa veritabanına yazılmaz.</summary>
        public int MinViewersToStore { get; set; } = 50;

        /// <summary>Başlıktan maç eşleştirme (co-stream'ler için) açık mı?</summary>
        public bool MatchByTitle { get; set; } = true;

        /// <summary>Oyun slug'ı → platformdaki kategori adı. Kategori kimliği ilk turda bulunup Games tablosuna yazılır.</summary>
        public Dictionary<string, PlatformCategoryNames> Categories { get; set; } = new();

        /// <summary>Yayın bazlı izleyici geçmişi (maç grafikleri) kaç gün saklanır.</summary>
        public int StreamSnapshotRetentionDays { get; set; } = 14;

        /// <summary>Oyun bazlı izleyici geçmişi (oyun grafikleri) kaç gün saklanır.</summary>
        public int GameSnapshotRetentionDays { get; set; } = 90;

        /// <summary>Yayıncı raporu için günlük yayın özetleri kaç gün saklanır (Faz 9).</summary>
        public int DailyStatRetentionDays { get; set; } = 180;
    }

    public class PlatformCategoryNames
    {
        public string? Twitch { get; set; }
        public string? Kick { get; set; }
    }

    /// <summary>
    /// Twitch ve Kick'teki canlı yayınları toplar: oyun kategorisindeki yayınları okur, maçlarla eşleştirir,
    /// yayın ve oyun bazında izleyici sayılarını kaydeder.
    /// </summary>
    public class LiveStreamCollector
    {
        private readonly AppDbContext _db;
        private readonly IEnumerable<ILiveStreamSource> _sources;
        private readonly LiveStreamOptions _options;
        private readonly ILogger<LiveStreamCollector> _logger;

        public LiveStreamCollector(AppDbContext db, IEnumerable<ILiveStreamSource> sources,
            IOptions<LiveStreamOptions> options, ILogger<LiveStreamCollector> logger)
        {
            _db = db;
            _sources = sources;
            _options = options.Value;
            _logger = logger;
        }

        public async Task CollectAsync(CancellationToken ct)
        {
            var games = await _db.Games.ToListAsync(ct);
            foreach (var source in _sources.Where(s => s.IsConfigured))
            {
                try
                {
                    await CollectPlatformAsync(source, games, ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "{Platform} yayın toplama turu başarısız oldu.", source.Platform);
                    _db.ChangeTracker.Clear();
                }
            }
        }

        private async Task CollectPlatformAsync(ILiveStreamSource source, List<Game> games, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var platform = source.Platform;
            var seen = new HashSet<string>();

            foreach (var game in games)
            {
                var categoryId = await GetCategoryIdAsync(source, game, ct);
                if (categoryId == null) continue;

                var streams = await source.GetLiveStreamsAsync(categoryId, _options.MaxStreamsPerGame, ct);

                _db.GameViewerSnapshots.Add(new GameViewerSnapshot
                {
                    GameId = game.Id,
                    Platform = platform,
                    CapturedAt = now,
                    ViewerCount = streams.Sum(s => s.ViewerCount),
                    StreamCount = streams.Count
                });

                var liveMatches = await LoadLiveMatchesAsync(game.Id, ct);
                var channels = streams.Select(s => s.Channel).ToList();
                var existing = await _db.Streams
                    .Where(s => s.Platform == platform && channels.Contains(s.Channel))
                    .ToDictionaryAsync(s => s.Channel, ct);

                foreach (var s in streams)
                {
                    existing.TryGetValue(s.Channel, out var stream);
                    var match = stream?.MatchId is int mid ? liveMatches.FirstOrDefault(m => m.Id == mid) : null;
                    if (match == null && _options.MatchByTitle)
                        match = FindMatchByTitle(s.Title, liveMatches);

                    // Bilinmeyen, maçsız ve küçük yayınları saklamaya gerek yok; toplama zaten dahil edildi.
                    if (stream == null && match == null && s.ViewerCount < _options.MinViewersToStore)
                        continue;

                    if (stream == null)
                    {
                        stream = new LiveStream { Platform = platform, Channel = s.Channel };
                        _db.Streams.Add(stream);
                        existing[s.Channel] = stream;
                    }

                    Apply(stream, s, now);
                    stream.GameId = game.Id;
                    seen.Add(s.Channel);

                    if (match != null && stream.MatchId != match.Id)
                    {
                        stream.MatchId = match.Id;
                        stream.LinkSource = StreamLinkSource.TitleMatch;
                    }
                }
                await _db.SaveChangesAsync(ct);
            }

            // Canlı maçlara bağlı olup kategori taramasında görünmeyen kanalları (ör. başka kategoride yayın yapan
            // resmi kanallar) tek tek sorgula.
            var linkedChannels = await _db.Streams
                .Where(s => s.Platform == platform && s.Match != null && s.Match.Status == MatchStatus.Live)
                .Select(s => s.Channel)
                .ToListAsync(ct);
            var missing = linkedChannels.Where(c => !seen.Contains(c)).ToList();
            if (missing.Count > 0)
            {
                var direct = await source.GetChannelsAsync(missing, ct);
                var byChannel = await _db.Streams.Where(s => s.Platform == platform && missing.Contains(s.Channel))
                    .ToDictionaryAsync(s => s.Channel, ct);
                foreach (var s in direct)
                {
                    if (!byChannel.TryGetValue(s.Channel, out var stream)) continue;
                    Apply(stream, s, now);
                    seen.Add(s.Channel);
                }
            }

            // Bu turda görülmeyen yayınlar kapandı.
            var stale = await _db.Streams.Where(s => s.Platform == platform && s.IsLive && (s.LastSeenAt == null || s.LastSeenAt < now)).ToListAsync(ct);
            foreach (var s in stale.Where(s => !seen.Contains(s.Channel)))
                s.IsLive = false;

            // Maça bağlı canlı yayınlar için izleyici geçmişi
            var matchStreams = await _db.Streams
                .Where(s => s.Platform == platform && s.IsLive && s.MatchId != null && s.LastSeenAt == now)
                .Select(s => new { s.Id, s.ViewerCount })
                .ToListAsync(ct);
            foreach (var ms in matchStreams)
                _db.StreamSnapshots.Add(new StreamSnapshot { StreamId = ms.Id, CapturedAt = now, ViewerCount = ms.ViewerCount ?? 0 });

            await _db.SaveChangesAsync(ct);
            await UpdateDailyStatsAsync(platform, now, ct);
            _logger.LogInformation("{Platform}: {Count} canlı yayın işlendi, {Matched} yayın maçlara bağlı.", platform, seen.Count, matchStreams.Count);
        }

        /// <summary>
        /// Haftalık yayıncı raporu için bu turda canlı görülen her yayının günlük özetini günceller (Faz 9).
        /// Ham anlık kayıt tutulmaz; yayın başına günde tek satır.
        /// </summary>
        private async Task UpdateDailyStatsAsync(StreamPlatform platform, DateTime now, CancellationToken ct)
        {
            var live = await _db.Streams.AsNoTracking()
                .Where(s => s.Platform == platform && s.IsLive && s.LastSeenAt == now)
                .Select(s => new { s.Id, s.ViewerCount, s.Language, s.GameId })
                .ToListAsync(ct);
            if (live.Count == 0) return;

            var day = DateOnly.FromDateTime(now);
            var ids = live.Select(l => l.Id).ToList();
            var existing = await _db.StreamDailyStats.Where(d => d.Day == day && ids.Contains(d.StreamId))
                .ToDictionaryAsync(d => d.StreamId, ct);
            var seconds = Math.Max(30, _options.IntervalSeconds);
            foreach (var l in live)
            {
                var viewers = l.ViewerCount ?? 0;
                if (!existing.TryGetValue(l.Id, out var stat))
                {
                    stat = new ESPORTSNews.Models.Reports.StreamDailyStat { StreamId = l.Id, Day = day };
                    _db.StreamDailyStats.Add(stat);
                }
                stat.Language = string.IsNullOrWhiteSpace(l.Language) ? stat.Language : l.Language.Trim().ToLowerInvariant();
                stat.GameId = l.GameId ?? stat.GameId;
                stat.PeakViewers = Math.Max(stat.PeakViewers, viewers);
                stat.ViewerSum += viewers;
                stat.Samples++;
                stat.LiveSeconds += seconds;
                stat.UpdatedAt = now;
            }
            await _db.SaveChangesAsync(ct);
        }

        private static void Apply(LiveStream stream, SourceStream s, DateTime now)
        {
            stream.Url = s.Url;
            stream.DisplayName = s.DisplayName ?? stream.DisplayName;
            stream.Title = Truncate(s.Title, 512) ?? stream.Title;
            stream.Language = Truncate(s.Language, 16) ?? stream.Language;
            stream.ViewerCount = s.ViewerCount;
            stream.StartedAt = s.StartedAt ?? stream.StartedAt;
            stream.ThumbnailUrl = Truncate(s.ThumbnailUrl, 512) ?? stream.ThumbnailUrl;
            stream.Tags = s.Tags.Count > 0 ? Truncate(string.Join(",", s.Tags), 512) : stream.Tags;
            stream.IsLive = true;
            stream.LastSeenAt = now;
        }

        private async Task<string?> GetCategoryIdAsync(ILiveStreamSource source, Game game, CancellationToken ct)
        {
            var known = source.Platform == StreamPlatform.Twitch ? game.TwitchGameId : game.KickCategoryId;
            if (!string.IsNullOrWhiteSpace(known)) return known;

            if (!_options.Categories.TryGetValue(game.Slug, out var names)) return null;
            var name = source.Platform == StreamPlatform.Twitch ? names.Twitch : names.Kick;
            if (string.IsNullOrWhiteSpace(name)) return null;

            var id = await source.ResolveCategoryIdAsync(name, ct);
            if (id == null)
            {
                _logger.LogWarning("{Platform}: \"{Name}\" kategorisi bulunamadı ({Game}). LiveStreams:Categories ayarını kontrol edin.",
                    source.Platform, name, game.Name);
                return null;
            }

            if (source.Platform == StreamPlatform.Twitch) game.TwitchGameId = id; else game.KickCategoryId = id;
            await _db.SaveChangesAsync(ct);
            _logger.LogInformation("{Platform}: {Game} kategorisi {Id} olarak kaydedildi.", source.Platform, game.Name, id);
            return id;
        }

        private record LiveMatchInfo(int Id, List<Regex> TeamA, List<Regex> TeamB);

        private async Task<List<LiveMatchInfo>> LoadLiveMatchesAsync(int gameId, CancellationToken ct)
        {
            var matches = await _db.Matches.AsNoTracking()
                .Where(m => m.Status == MatchStatus.Live && m.Tournament.GameId == gameId)
                .Select(m => new
                {
                    m.Id,
                    Teams = m.Opponents.OrderBy(o => o.Position).Select(o => new { o.Team.Name, o.Team.Acronym, o.Team.SearchAliases }).ToList()
                })
                .ToListAsync(ct);

            return matches.Where(m => m.Teams.Count == 2)
                .Select(m => new LiveMatchInfo(m.Id,
                    TeamPatterns(m.Teams[0].Name, m.Teams[0].Acronym, m.Teams[0].SearchAliases),
                    TeamPatterns(m.Teams[1].Name, m.Teams[1].Acronym, m.Teams[1].SearchAliases)))
                .ToList();
        }

        /// <summary>Takımın adı, kısaltması ve takma adlarından kelime sınırlı arama kalıpları üretir.</summary>
        private static List<Regex> TeamPatterns(string name, string? acronym, string? aliases)
        {
            var variants = new List<string> { name };
            if (!string.IsNullOrWhiteSpace(acronym)) variants.Add(acronym);
            if (!string.IsNullOrWhiteSpace(aliases)) variants.AddRange(aliases.Split(' ', StringSplitOptions.RemoveEmptyEntries));
            return variants
                .Select(v => v.Trim())
                .Where(v => v.Length >= 2)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(v => new Regex($@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(v)}(?![\p{{L}}\p{{N}}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                .ToList();
        }

        /// <summary>Başlıkta iki takım da geçiyorsa o maçı döndürür. Birden fazla maç eşleşirse belirsiz sayılır.</summary>
        private static LiveMatchInfo? FindMatchByTitle(string? title, List<LiveMatchInfo> matches)
        {
            if (string.IsNullOrWhiteSpace(title) || matches.Count == 0) return null;
            var hits = matches.Where(m => m.TeamA.Any(r => r.IsMatch(title)) && m.TeamB.Any(r => r.IsMatch(title))).Take(2).ToList();
            return hits.Count == 1 ? hits[0] : null;
        }

        private static string? Truncate(string? s, int max) => s == null ? null : s.Length <= max ? s : s[..max];
    }
}
