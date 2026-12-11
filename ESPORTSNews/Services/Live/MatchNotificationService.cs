using ESPORTSNews.Data;
using ESPORTSNews.Models.Esports;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Live
{
    /// <summary>
    /// Favori takımların maçları başladığında ve bittiğinde site içi bildirim üretir (Faz 4).
    /// Durum geçişleri maç tablosundaki LiveNotifiedAt / FinishedNotifiedAt alanlarıyla izlenir,
    /// böylece her maç için bildirim yalnızca bir kez gider.
    /// </summary>
    public class MatchNotificationService
    {
        /// <summary>Bundan eski başlamış maçlar için "başladı" bildirimi gönderilmez (ilk kurulumda bildirim yağmurunu önler).</summary>
        private static readonly TimeSpan MaxLiveAge = TimeSpan.FromHours(6);

        private readonly AppDbContext _db;
        private readonly LiveNotifier _notifier;
        private readonly ILogger<MatchNotificationService> _logger;

        public MatchNotificationService(AppDbContext db, LiveNotifier notifier, ILogger<MatchNotificationService> logger)
        {
            _db = db;
            _notifier = notifier;
            _logger = logger;
        }

        public async Task<int> ProcessAsync(CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var sent = 0;

            var started = await _db.Matches
                .Include(m => m.Tournament)
                .Include(m => m.Opponents).ThenInclude(o => o.Team)
                .Where(m => m.Status == MatchStatus.Live && m.LiveNotifiedAt == null)
                .ToListAsync(ct);

            foreach (var m in started)
            {
                m.LiveNotifiedAt = now;
                var began = m.BeginAt ?? m.ScheduledAt;
                if (began != null && now - began > MaxLiveAge) continue;
                sent += await CreateAsync(m, NotificationType.MatchStarted, ct);
            }

            // Yalnızca canlıyken gördüğümüz maçların sonucu bildirilir.
            var finished = await _db.Matches
                .Include(m => m.Tournament)
                .Include(m => m.Opponents).ThenInclude(o => o.Team)
                .Where(m => m.Status == MatchStatus.Finished && m.LiveNotifiedAt != null && m.FinishedNotifiedAt == null)
                .ToListAsync(ct);

            foreach (var m in finished)
            {
                m.FinishedNotifiedAt = now;
                sent += await CreateAsync(m, NotificationType.MatchFinished, ct);
            }

            if (started.Count > 0 || finished.Count > 0)
                await _db.SaveChangesAsync(ct);

            if (sent > 0) _logger.LogInformation("{Count} favori takım bildirimi gönderildi.", sent);
            return sent;
        }

        private async Task<int> CreateAsync(Match m, NotificationType type, CancellationToken ct)
        {
            var teamIds = m.Opponents.Select(o => o.TeamId).ToList();
            if (teamIds.Count == 0) return 0;

            var favorites = await _db.FavoriteTeams
                .Where(f => teamIds.Contains(f.TeamId))
                .Select(f => new { f.UserId, f.TeamId })
                .ToListAsync(ct);
            if (favorites.Count == 0) return 0;

            var ordered = m.Opponents.OrderBy(o => o.Position).ToList();
            var vs = string.Join(" vs ", ordered.Select(o => o.Team.Acronym ?? o.Team.Name));
            var score = string.Join(" : ", ordered.Select(o => o.Score?.ToString() ?? "-"));
            var tournament = m.Tournament?.DisplayName;

            var created = new List<Notification>();
            var favUserIds = favorites.Select(f => f.UserId).Distinct().ToList();
            var langs = await _db.Users.Where(u => favUserIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.PreferredLanguage, ct);
            foreach (var userFavs in favorites.GroupBy(f => f.UserId))
            {
                var teamId = userFavs.First().TeamId;
                var n = new Notification
                {
                    UserId = userFavs.Key,
                    Type = type,
                    MatchId = m.Id,
                    Title = type == NotificationType.MatchStarted ? L.For(langs.GetValueOrDefault(userFavs.Key), "Maç başladı: {0}", vs)
                        : L.For(langs.GetValueOrDefault(userFavs.Key), "Maç bitti: {0} ({1})", vs, score),
                    Body = tournament,
                    Url = $"/Teams/Details/{teamId}"
                };
                _db.Notifications.Add(n);
                created.Add(n);
            }
            await _db.SaveChangesAsync(ct);

            foreach (var n in created)
            {
                var unread = await _db.Notifications.CountAsync(x => x.UserId == n.UserId && x.ReadAt == null, ct);
                await _notifier.NotifyUserAsync(n.UserId, new { n.Id, n.Title, n.Body, n.Url, type = n.Type.ToString(), unread }, ct);
            }
            return created.Count;
        }
    }
}
