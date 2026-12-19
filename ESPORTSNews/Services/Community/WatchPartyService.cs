using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using ESPORTSNews.Data;
using ESPORTSNews.Models;
using ESPORTSNews.Models.Community;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Models.Pickem;
using ESPORTSNews.Services.Arena;
using ESPORTSNews.Services.I18n;
using ESPORTSNews.Services.Live;
using ESPORTSNews.Services.Pickem;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Community
{
    public enum WatchState { Draft, Upcoming, Live, Done, Cancelled }
    public enum WatchPredState { Open, Closed, Resolved, Cancelled }

    /// <summary>Yönetim formu (saatler TSİ olarak girilir).</summary>
    public class WatchPartyForm
    {
        public string? Title { get; set; }
        public string? Description { get; set; }
        public int? GameId { get; set; }
        public int? MatchId { get; set; }
        public WatchPlatform Platform { get; set; }
        public string? Channel { get; set; }
        public string? StreamerName { get; set; }
        public string? CoverUrl { get; set; }
        public DateTime StartsAtLocal { get; set; }
        public DateTime EndsAtLocal { get; set; }
        public int ParticipationPoints { get; set; } = 5;
    }

    public class WatchPredictionForm
    {
        public string? Question { get; set; }
        public string? Option1 { get; set; }
        public string? Option2 { get; set; }
        public string? Option3 { get; set; }
        public string? Option4 { get; set; }
        public int Seconds { get; set; } = 120;
        public int Points { get; set; } = 10;
    }

    /// <summary>
    /// Ortak yayınlar (Faz 11a-6): gömülü yayın, canlı sohbet, mini tahminler, katılım puanı ve rozetler.
    /// Sohbet düz metindir ve yalnızca giriş yapmış, susturulmamış üyeler yazar (5 saniyede bir).
    /// </summary>
    public class WatchPartyService
    {
        /// <summary>Katılım puanı için gereken izleme süresi.</summary>
        public const int QualifySeconds = 15 * 60;
        /// <summary>Sohbet, yayından bu kadar önce açılır.</summary>
        public static readonly TimeSpan ChatEarly = TimeSpan.FromMinutes(30);
        public static readonly TimeSpan SlowMode = TimeSpan.FromSeconds(5);
        public const int MaxMessage = 300, MaxPredictions = 30;
        /// <summary>İki nabız arasında sayılan en uzun süre (sayfa arka planda kalırsa süre sayılmaz).</summary>
        private static readonly TimeSpan MaxPingGap = TimeSpan.FromSeconds(90);

        private static readonly ConcurrentDictionary<int, DateTime> LastPredPing = new();

        private readonly AppDbContext _db;
        private readonly PickemService _pickem;
        private readonly LiveNotifier _notifier;
        private readonly AutoPostService _autoPosts;
        private readonly ILogger<WatchPartyService> _logger;

        public WatchPartyService(AppDbContext db, PickemService pickem, LiveNotifier notifier, AutoPostService autoPosts, ILogger<WatchPartyService> logger)
        {
            _db = db;
            _pickem = pickem;
            _notifier = notifier;
            _autoPosts = autoPosts;
            _logger = logger;
        }

        // ---------- Yardımcılar ----------

        public static WatchState StateOf(WatchParty p, DateTime now)
        {
            if (p.CancelledAt != null) return WatchState.Cancelled;
            if (!p.IsPublished) return WatchState.Draft;
            if (now < p.StartsAt) return WatchState.Upcoming;
            return now < p.EndsAt ? WatchState.Live : WatchState.Done;
        }

        public static string StateName(WatchState s) => s switch
        {
            WatchState.Draft => L.T("Taslak"),
            WatchState.Upcoming => L.T("Yakında"),
            WatchState.Live => L.T("Canlı"),
            WatchState.Done => L.T("Bitti"),
            _ => L.T("İptal edildi")
        };

        public static bool ChatOpen(WatchParty p, DateTime now) =>
            p.IsPublished && p.CancelledAt == null && now >= p.StartsAt - ChatEarly && now < p.EndsAt;

        public static WatchPredState PredStateOf(WatchPrediction w, DateTime now) =>
            w.CancelledAt != null ? WatchPredState.Cancelled
            : w.ResolvedAt != null ? WatchPredState.Resolved
            : now < w.ClosesAt ? WatchPredState.Open : WatchPredState.Closed;

        public static string Url(WatchParty p) => $"/OrtakYayin/{p.Id}/{ESPORTSNews.Services.Esports.Slug.From(p.Title)}";

        public static string PlatformName(WatchPlatform p) => p == WatchPlatform.Kick ? "Kick" : "Twitch";

        public static string Streamer(WatchParty p) => string.IsNullOrWhiteSpace(p.StreamerName) ? p.Channel : p.StreamerName!;

        public static string ChannelUrl(WatchParty p) => p.Platform == WatchPlatform.Kick
            ? $"https://kick.com/{Uri.EscapeDataString(p.Channel)}"
            : $"https://www.twitch.tv/{Uri.EscapeDataString(p.Channel)}";

        /// <summary>Gömülü oynatıcı adresi. Twitch, sayfanın alan adını (parent) ister.</summary>
        public static string EmbedUrl(WatchParty p, string parentHost) => p.Platform == WatchPlatform.Kick
            ? $"https://player.kick.com/{Uri.EscapeDataString(p.Channel)}?autoplay=true"
            : $"https://player.twitch.tv/?channel={Uri.EscapeDataString(p.Channel)}&parent={Uri.EscapeDataString(parentHost)}&autoplay=true";

        /// <summary>Kanal adı ya da kanal bağlantısı → temiz kanal adı (geçersizse null).</summary>
        public static string? ParseChannel(WatchPlatform platform, string? input)
        {
            var s = (input ?? "").Trim();
            if (s.Length == 0) return null;
            if (Uri.TryCreate(s.Contains("://") ? s : "https://" + s, UriKind.Absolute, out var u) && u.Host.Contains('.'))
            {
                var host = u.Host.ToLowerInvariant();
                var ok = platform == WatchPlatform.Kick ? host is "kick.com" or "www.kick.com" : host is "twitch.tv" or "www.twitch.tv" or "m.twitch.tv";
                if (!ok) return null;
                s = u.AbsolutePath.Trim('/').Split('/')[0];
            }
            s = s.TrimStart('@');
            var re = platform == WatchPlatform.Kick ? @"^[A-Za-z0-9_\-]{3,30}$" : @"^[A-Za-z0-9_]{3,25}$";
            return Regex.IsMatch(s, re) ? s.ToLowerInvariant() : null;
        }

        private static string? Clean(string? s, int max)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            s = string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            return s.Length > max ? null : s;
        }

        private static string Plain(string s) => Regex.Replace(s, @"[\[\]\(\)\*_`#>|]", "");

        // ---------- Sorgular ----------

        public Task<WatchParty?> LoadAsync(int id, CancellationToken ct) =>
            _db.WatchParties.Include(p => p.Game)
                .Include(p => p.Match!).ThenInclude(m => m.Opponents).ThenInclude(o => o.Team)
                .Include(p => p.Match!).ThenInclude(m => m.Tournament)
                .Include(p => p.Predictions.OrderBy(x => x.OpensAt))
                .AsSplitQuery().FirstOrDefaultAsync(p => p.Id == id, ct);

        public async Task<List<(WatchParty Party, WatchState State)>> ListAsync(bool includeDrafts, int pastTake, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var q = _db.WatchParties.AsNoTracking().Include(p => p.Game).AsQueryable();
            if (!includeDrafts) q = q.Where(p => p.IsPublished);
            var list = await q.OrderByDescending(p => p.StartsAt).Take(includeDrafts ? 200 : 80).ToListAsync(ct);
            var rows = list.Select(p => (p, StateOf(p, now))).ToList();
            if (includeDrafts) return rows;
            var upcoming = rows.Where(r => r.Item2 is WatchState.Live or WatchState.Upcoming).OrderBy(r => r.p.StartsAt);
            var past = rows.Where(r => r.Item2 == WatchState.Done).OrderByDescending(r => r.p.StartsAt).Take(pastTake);
            return upcoming.Concat(past).ToList();
        }

        /// <summary>Canlı ya da 3 gün içinde başlayacak ilk ortak yayın.</summary>
        public async Task<WatchParty?> NextAsync(CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            return await _db.WatchParties.AsNoTracking().Include(p => p.Game)
                .Where(p => p.IsPublished && p.CancelledAt == null && p.EndsAt > now && p.StartsAt < now.AddDays(3))
                .OrderBy(p => p.StartsAt).FirstOrDefaultAsync(ct);
        }

        public async Task<List<object>> MessagesAsync(int partyId, long afterId, CancellationToken ct)
        {
            var rows = await _db.WatchMessages.AsNoTracking()
                .Where(m => m.WatchPartyId == partyId && m.DeletedAt == null && m.Id > afterId)
                .OrderByDescending(m => m.Id).Take(60)
                .Select(m => new { m.Id, m.UserId, m.User.Username, m.User.Role, m.Body, m.CreatedAt }).ToListAsync(ct);
            return rows.OrderBy(m => m.Id).Select(m => (object)new
            {
                id = m.Id, uid = m.UserId, user = m.Username, staff = m.Role >= UserRole.Moderator, body = m.Body, at = m.CreatedAt
            }).ToList();
        }

        public Task<bool> HasReminderAsync(int partyId, int userId, CancellationToken ct) =>
            _db.WatchReminders.AnyAsync(r => r.WatchPartyId == partyId && r.UserId == userId, ct);

        public Task<int> ReminderCountAsync(int partyId, CancellationToken ct) =>
            _db.WatchReminders.CountAsync(r => r.WatchPartyId == partyId, ct);

        /// <summary>Yayıncının kanalı canlıysa izleyici sayısı (toplayıcının son verisi).</summary>
        public Task<int?> ChannelViewersAsync(WatchParty p, CancellationToken ct)
        {
            var platform = p.Platform == WatchPlatform.Kick ? StreamPlatform.Kick : StreamPlatform.Twitch;
            var ch = p.Channel.ToLower();
            return _db.Streams.AsNoTracking().Where(s => s.Platform == platform && s.IsLive && s.Channel.ToLower() == ch)
                .Select(s => s.ViewerCount).FirstOrDefaultAsync(ct);
        }

        /// <summary>Canlı sayfanın durum verisi: maç skoru, izleyici, sayfadakiler, mini tahminler ve üyenin ilerlemesi.</summary>
        public async Task<object> StateAsync(WatchParty p, int? userId, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var state = StateOf(p, now);
            object? match = null;
            if (p.Match != null)
            {
                var sides = p.Match.Opponents.OrderBy(o => o.Position).ToList();
                var matchViewers = await _db.Streams.AsNoTracking().Where(s => s.MatchId == p.MatchId && s.IsLive).SumAsync(s => (int?)s.ViewerCount, ct) ?? 0;
                match = new
                {
                    status = p.Match.Status.ToString().ToLowerInvariant(),
                    tournament = p.Match.Tournament?.DisplayName,
                    bestOf = p.Match.BestOf,
                    teams = sides.Select(o => new { name = o.Team.Name, logo = o.Team.LogoUrl, score = o.Score, winner = p.Match.WinnerTeamId == o.TeamId }),
                    viewers = matchViewers
                };
            }
            var watching = await _db.WatchPresences.CountAsync(x => x.WatchPartyId == p.Id && x.LastPingAt > now.AddMinutes(-2), ct);

            var preds = new List<object>();
            var predIds = p.Predictions.Select(x => x.Id).ToList();
            var mine = userId == null ? new Dictionary<int, WatchPredictionPick>()
                : await _db.WatchPredictionPicks.AsNoTracking().Where(x => predIds.Contains(x.WatchPredictionId) && x.UserId == userId)
                    .ToDictionaryAsync(x => x.WatchPredictionId, ct);
            var counts = await _db.WatchPredictionPicks.AsNoTracking().Where(x => predIds.Contains(x.WatchPredictionId))
                .GroupBy(x => new { x.WatchPredictionId, x.Choice }).Select(g => new { g.Key.WatchPredictionId, g.Key.Choice, N = g.Count() }).ToListAsync(ct);
            // Henüz açılmamış (yayından önce hazırlanmış) tahminler gösterilmez.
            foreach (var w in p.Predictions.Where(x => x.CancelledAt == null && x.OpensAt <= now).OrderByDescending(x => x.OpensAt).Take(10))
            {
                var ps = PredStateOf(w, now);
                var opts = w.Options();
                var dist = new int[opts.Count];
                foreach (var c in counts.Where(c => c.WatchPredictionId == w.Id)) if (c.Choice >= 1 && c.Choice <= dist.Length) dist[c.Choice - 1] = c.N;
                mine.TryGetValue(w.Id, out var my);
                preds.Add(new
                {
                    id = w.Id, question = w.Question, options = opts, closesAt = w.ClosesAt, points = w.Points,
                    state = ps.ToString().ToLowerInvariant(), total = dist.Sum(),
                    // Açıkken dağılım gösterilmez; kapanınca herkes görür.
                    dist = ps == WatchPredState.Open ? null : dist,
                    correct = ps == WatchPredState.Resolved ? w.Correct : null,
                    mine = my?.Choice, won = ps == WatchPredState.Resolved && my != null ? my.Choice == w.Correct : (bool?)null
                });
            }

            object? me = null;
            if (userId != null)
            {
                var pr = await _db.WatchPresences.AsNoTracking().FirstOrDefaultAsync(x => x.WatchPartyId == p.Id && x.UserId == userId, ct);
                me = new
                {
                    seconds = pr?.Seconds ?? 0, messages = pr?.Messages ?? 0, need = QualifySeconds,
                    qualified = pr != null && (pr.Seconds >= QualifySeconds || pr.Messages > 0), awarded = pr?.PointsAwarded ?? 0
                };
            }

            return new
            {
                now, state = state.ToString().ToLowerInvariant(), startsAt = p.StartsAt, endsAt = p.EndsAt, chatOpen = ChatOpen(p, now),
                viewers = await ChannelViewersAsync(p, ct), watching, match, predictions = preds, me, guest = userId == null
            };
        }

        // ---------- Katılım ----------

        private async Task<string?> PointsBlockAsync(int userId, CancellationToken ct)
        {
            var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (user == null) return L.T("Giriş yapmalısın.");
            if (user.PickemBanned) return L.T("Hesabın puanlı etkinliklerden çıkarıldı. Bir hata olduğunu düşünüyorsan İletişim sayfasından yaz.");
            return _pickem.NewAccountBlock(user);
        }

        /// <summary>Sayfa açıkken dakikada bir gelen nabız: yayın canlıyken izleme süresine eklenir.</summary>
        public async Task<int> PingAsync(int partyId, int userId, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var p = await _db.WatchParties.AsNoTracking().FirstOrDefaultAsync(x => x.Id == partyId, ct);
            if (p == null || StateOf(p, now) != WatchState.Live) return 0;
            var pr = await _db.WatchPresences.FirstOrDefaultAsync(x => x.WatchPartyId == partyId && x.UserId == userId, ct);
            if (pr == null)
            {
                pr = new WatchPresence { WatchPartyId = partyId, UserId = userId, FirstSeenAt = now, LastPingAt = now };
                _db.WatchPresences.Add(pr);
            }
            else
            {
                var gap = now - pr.LastPingAt;
                if (gap > TimeSpan.Zero && gap <= MaxPingGap) pr.Seconds += (int)gap.TotalSeconds;
                pr.LastPingAt = now;
            }
            try { await _db.SaveChangesAsync(ct); } catch (DbUpdateException) { return 0; }
            return pr.Seconds;
        }

        public async Task<(string? Error, object? Message)> PostMessageAsync(int partyId, SessionUser user, string? text, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var p = await _db.WatchParties.AsNoTracking().FirstOrDefaultAsync(x => x.Id == partyId, ct);
            if (p == null) return (L.T("Ortak yayın bulunamadı."), null);
            if (!ChatOpen(p, now)) return (L.T("Sohbet şu an kapalı."), null);
            if (user.IsMuted) return (L.T("Hesabın şu an susturuldu; sohbete yazamazsın."), null);
            var body = Clean(text, MaxMessage);
            if (body == null) return (L.T("Mesaj 1-{0} karakter olmalı.", MaxMessage), null);
            var last = await _db.WatchMessages.Where(m => m.WatchPartyId == partyId && m.UserId == user.Id)
                .OrderByDescending(m => m.Id).Select(m => (DateTime?)m.CreatedAt).FirstOrDefaultAsync(ct);
            if (last != null && now - last < SlowMode && user.Role < UserRole.Moderator)
                return (L.T("Yavaş mod: {0} saniyede bir mesaj yazabilirsin.", (int)SlowMode.TotalSeconds), null);
            var msg = new WatchMessage { WatchPartyId = partyId, UserId = user.Id, Body = body, CreatedAt = now };
            _db.WatchMessages.Add(msg);
            if (StateOf(p, now) == WatchState.Live)
            {
                var pr = await _db.WatchPresences.FirstOrDefaultAsync(x => x.WatchPartyId == partyId && x.UserId == user.Id, ct);
                if (pr == null) _db.WatchPresences.Add(new WatchPresence { WatchPartyId = partyId, UserId = user.Id, Messages = 1, FirstSeenAt = now, LastPingAt = now });
                else pr.Messages++;
            }
            await _db.SaveChangesAsync(ct);
            var payload = new { type = "msg", id = msg.Id, uid = user.Id, user = user.Username, staff = user.Role >= UserRole.Moderator, body, at = now };
            await _notifier.WatchAsync(partyId, "watchChat", payload, ct);
            return (null, payload);
        }

        public async Task<string?> DeleteMessageAsync(int partyId, long messageId, int moderatorId, CancellationToken ct)
        {
            var m = await _db.WatchMessages.FirstOrDefaultAsync(x => x.Id == messageId && x.WatchPartyId == partyId, ct);
            if (m == null) return L.T("Mesaj bulunamadı.");
            if (m.DeletedAt == null) { m.DeletedAt = DateTime.UtcNow; m.DeletedById = moderatorId; await _db.SaveChangesAsync(ct); }
            await _notifier.WatchAsync(partyId, "watchChat", new { type = "del", ids = new[] { messageId } }, ct);
            return null;
        }

        /// <summary>Moderatör üyeyi susturur (genel susturma) ve bu yayındaki mesajlarını gizler.</summary>
        public async Task<string?> MuteAsync(int partyId, int targetId, int hours, int moderatorId, CancellationToken ct)
        {
            var target = await _db.Users.FirstOrDefaultAsync(u => u.Id == targetId, ct);
            if (target == null) return L.T("Kullanıcı bulunamadı.");
            if (target.Role >= UserRole.Moderator || target.Id == moderatorId) return L.T("Yetkili hesaplar buradan susturulamaz.");
            hours = Math.Clamp(hours, 1, 24 * 30);
            target.MutedUntil = DateTime.UtcNow.AddHours(hours);
            var msgs = await _db.WatchMessages.Where(m => m.WatchPartyId == partyId && m.UserId == targetId && m.DeletedAt == null).ToListAsync(ct);
            foreach (var m in msgs) { m.DeletedAt = DateTime.UtcNow; m.DeletedById = moderatorId; }
            await _db.SaveChangesAsync(ct);
            if (msgs.Count > 0) await _notifier.WatchAsync(partyId, "watchChat", new { type = "del", ids = msgs.Select(m => m.Id).ToArray() }, ct);
            _logger.LogInformation("Ortak yayın {Party}: {Mod} kullanıcı {User} için {Hours} saat susturma.", partyId, moderatorId, targetId, hours);
            return null;
        }

        public async Task<string?> PickAsync(int partyId, int predictionId, int choice, int userId, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var w = await _db.WatchPredictions.Include(x => x.WatchParty).FirstOrDefaultAsync(x => x.Id == predictionId && x.WatchPartyId == partyId, ct);
            if (w == null || !w.WatchParty.IsPublished || w.WatchParty.CancelledAt != null) return L.T("Tahmin bulunamadı.");
            if (now < w.OpensAt) return L.T("Bu tahmin henüz açılmadı.");
            if (PredStateOf(w, now) != WatchPredState.Open) return L.T("Bu tahmin kapandı.");
            var err = await PointsBlockAsync(userId, ct);
            if (err != null) return err;
            if (choice < 1 || choice > w.Options().Count) return L.T("Geçersiz seçenek.");
            _db.WatchPredictionPicks.Add(new WatchPredictionPick { WatchPredictionId = w.Id, UserId = userId, Choice = choice, CreatedAt = now });
            try { await _db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { return L.T("Bu tahmini zaten yaptın."); }
            // Sayfalara "yeni tahmin geldi" haberi; saniyede en fazla bir kez.
            var last = LastPredPing.GetOrAdd(partyId, DateTime.MinValue);
            if (now - last > TimeSpan.FromSeconds(1) && LastPredPing.TryUpdate(partyId, now, last))
                await _notifier.WatchAsync(partyId, "watchUpdated", new { pred = w.Id }, ct);
            return null;
        }

        public async Task<(string? Error, bool On)> ToggleReminderAsync(int partyId, int userId, CancellationToken ct)
        {
            var p = await _db.WatchParties.AsNoTracking().FirstOrDefaultAsync(x => x.Id == partyId && x.IsPublished && x.CancelledAt == null, ct);
            if (p == null) return (L.T("Ortak yayın bulunamadı."), false);
            if (p.StartsAt <= DateTime.UtcNow) return (L.T("Yayın başladı; hatırlatma gerekmez."), false);
            var mine = await _db.WatchReminders.FirstOrDefaultAsync(r => r.WatchPartyId == partyId && r.UserId == userId, ct);
            if (mine != null) _db.WatchReminders.Remove(mine);
            else _db.WatchReminders.Add(new WatchReminder { WatchPartyId = partyId, UserId = userId });
            try { await _db.SaveChangesAsync(ct); } catch (DbUpdateException) { }
            return (null, mine == null);
        }

        // ---------- Yönetim ----------

        public static WatchPartyForm FormOf(WatchParty p) => new()
        {
            Title = p.Title, Description = p.Description, GameId = p.GameId, MatchId = p.MatchId, Platform = p.Platform,
            Channel = p.Channel, StreamerName = p.StreamerName, CoverUrl = p.CoverUrl,
            StartsAtLocal = TimeZoneInfo.ConvertTimeFromUtc(p.StartsAt, TournamentService.Tz),
            EndsAtLocal = TimeZoneInfo.ConvertTimeFromUtc(p.EndsAt, TournamentService.Tz),
            ParticipationPoints = p.ParticipationPoints
        };

        public async Task<(string? Error, WatchParty? Party)> SaveAsync(int? id, WatchPartyForm f, int userId, CancellationToken ct)
        {
            var title = Clean(f.Title, 100);
            if (title == null || title.Length < 4) return ("Başlık 4-100 karakter olmalı.", null);
            var desc = string.IsNullOrWhiteSpace(f.Description) ? null : f.Description.Trim();
            if (desc?.Length > 1000) return ("Açıklama en fazla 1000 karakter.", null);
            if (!Enum.IsDefined(f.Platform)) return ("Platform seç.", null);
            var channel = ParseChannel(f.Platform, f.Channel);
            if (channel == null) return ($"{PlatformName(f.Platform)} kanal adı ya da bağlantısı geçersiz.", null);
            var streamer = Clean(f.StreamerName, 60);
            var cover = string.IsNullOrWhiteSpace(f.CoverUrl) ? null : f.CoverUrl.Trim();
            if (cover != null && (cover.Length > 300 || !EventsService.SafeUrl(cover, out _) || cover.Contains('"') || cover.Contains(')') || cover.Contains('\'')))
                return ("Kapak görseli site içi bir yol (/images/...) ya da https adresi olmalı.", null);
            if (f.ParticipationPoints < 0 || f.ParticipationPoints > 100) return ("Katılım puanı 0-100 arasında olmalı.", null);
            var starts = TournamentService.ToUtc(f.StartsAtLocal);
            var ends = TournamentService.ToUtc(f.EndsAtLocal);
            if (ends <= starts.AddMinutes(14)) return ("Bitiş, başlangıçtan en az 15 dakika sonra olmalı.", null);
            if (ends - starts > TimeSpan.FromHours(12)) return ("Ortak yayın en fazla 12 saat sürebilir.", null);
            ESPORTSNews.Models.Esports.Match? match = null;
            if (f.MatchId != null)
            {
                match = await _db.Matches.Include(m => m.Tournament).FirstOrDefaultAsync(m => m.Id == f.MatchId, ct);
                if (match == null) return ("Seçilen maç bulunamadı.", null);
            }
            var gameId = f.GameId;
            if (gameId != null && !await _db.Games.AnyAsync(g => g.Id == gameId, ct)) gameId = null;
            gameId ??= match?.Tournament.GameId;

            WatchParty p;
            if (id == null)
            {
                p = new WatchParty { CreatedById = userId };
                _db.WatchParties.Add(p);
            }
            else
            {
                p = await _db.WatchParties.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new KeyNotFoundException();
                if (p.SettledAt != null) return ("Bitmiş ortak yayın değiştirilemez.", p);
                if (p.IsPublished && p.StartsAt <= DateTime.UtcNow && starts != p.StartsAt) return ("Başlamış yayının başlangıç saati değiştirilemez.", p);
            }
            p.Title = title; p.Description = desc; p.GameId = gameId; p.MatchId = match?.Id; p.Platform = f.Platform; p.Channel = channel;
            p.StreamerName = streamer; p.CoverUrl = cover; p.StartsAt = starts; p.EndsAt = ends; p.ParticipationPoints = f.ParticipationPoints;
            await _db.SaveChangesAsync(ct);
            if (id != null) await _notifier.WatchAsync(p.Id, "watchUpdated", new { reload = true }, ct);
            return (null, p);
        }

        public async Task<string?> PublishAsync(int id, bool publish, CancellationToken ct)
        {
            var p = await _db.WatchParties.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (p == null) return "Ortak yayın bulunamadı.";
            if (p.CancelledAt != null) return "İptal edilen yayın yayınlanamaz.";
            if (publish && p.EndsAt <= DateTime.UtcNow) return "Bitiş saati geçmiş; önce saatleri düzelt.";
            if (!publish && p.StartsAt <= DateTime.UtcNow && p.IsPublished) return "Başlamış yayın yayından kaldırılamaz; gerekirse iptal et.";
            p.IsPublished = publish;
            await _db.SaveChangesAsync(ct);
            await _notifier.WatchAsync(p.Id, "watchUpdated", new { reload = true }, ct);
            return null;
        }

        public async Task<string?> CancelAsync(int id, CancellationToken ct)
        {
            var p = await _db.WatchParties.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (p == null) return "Ortak yayın bulunamadı.";
            if (p.SettledAt != null) return "Sonuçlanmış yayın iptal edilemez.";
            p.CancelledAt ??= DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            await _notifier.WatchAsync(p.Id, "watchUpdated", new { reload = true }, ct);
            return null;
        }

        public async Task<string?> DeleteAsync(int id, CancellationToken ct)
        {
            var p = await _db.WatchParties.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (p == null) return "Ortak yayın bulunamadı.";
            if (await _db.WatchMessages.AnyAsync(m => m.WatchPartyId == id, ct) || await _db.WatchPresences.AnyAsync(m => m.WatchPartyId == id, ct))
                return "Katılımı olan yayın silinemez; iptal edebilirsin.";
            _db.WatchParties.Remove(p);
            await _db.SaveChangesAsync(ct);
            return null;
        }

        public async Task<string?> AddPredictionAsync(int partyId, WatchPredictionForm f, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var p = await _db.WatchParties.Include(x => x.Predictions).FirstOrDefaultAsync(x => x.Id == partyId, ct);
            if (p == null) return "Ortak yayın bulunamadı.";
            if (p.CancelledAt != null || p.SettledAt != null || now >= p.EndsAt) return "Bitmiş ya da iptal edilmiş yayına tahmin eklenemez.";
            if (p.Predictions.Count >= MaxPredictions) return $"Bir yayında en fazla {MaxPredictions} tahmin açılabilir.";
            var q = Clean(f.Question, 200);
            if (q == null || q.Length < 5) return "Soru 5-200 karakter olmalı.";
            var opts = new[] { f.Option1, f.Option2, f.Option3, f.Option4 }.Select(o => Clean(o, 80)).ToList();
            if (new[] { f.Option1, f.Option2, f.Option3, f.Option4 }.Any(o => o?.Trim().Length > 80)) return "Seçenekler en fazla 80 karakter.";
            var filled = opts.Where(o => o != null).Select(o => o!).ToList();
            if (filled.Count < 2) return "En az iki seçenek gerekli.";
            if (filled.Distinct(StringComparer.OrdinalIgnoreCase).Count() != filled.Count) return "Seçenekler birbirinden farklı olmalı.";
            if (f.Seconds < 30 || f.Seconds > 1800) return "Süre 30 saniye ile 30 dakika arasında olmalı.";
            if (f.Points < 1 || f.Points > 100) return "Puan 1-100 arasında olmalı.";
            // Yayın başlamadan açılan tahmin yayınla birlikte açılır.
            var opens = now < p.StartsAt ? p.StartsAt : now;
            _db.WatchPredictions.Add(new WatchPrediction
            {
                WatchPartyId = p.Id, Question = q, Option1 = filled[0], Option2 = filled[1],
                Option3 = filled.Count > 2 ? filled[2] : null, Option4 = filled.Count > 3 ? filled[3] : null,
                OpensAt = opens, ClosesAt = opens.AddSeconds(f.Seconds), Points = f.Points
            });
            await _db.SaveChangesAsync(ct);
            await _notifier.WatchAsync(p.Id, "watchUpdated", new { pred = 0 }, ct);
            return null;
        }

        public async Task<string?> ClosePredictionAsync(int partyId, int predictionId, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var w = await _db.WatchPredictions.FirstOrDefaultAsync(x => x.Id == predictionId && x.WatchPartyId == partyId, ct);
            if (w == null) return "Tahmin bulunamadı.";
            if (PredStateOf(w, now) != WatchPredState.Open) return "Tahmin zaten kapalı.";
            w.ClosesAt = now;
            await _db.SaveChangesAsync(ct);
            await _notifier.WatchAsync(partyId, "watchUpdated", new { pred = w.Id }, ct);
            return null;
        }

        public async Task<string?> CancelPredictionAsync(int partyId, int predictionId, CancellationToken ct)
        {
            var w = await _db.WatchPredictions.FirstOrDefaultAsync(x => x.Id == predictionId && x.WatchPartyId == partyId, ct);
            if (w == null) return "Tahmin bulunamadı.";
            if (w.ResolvedAt != null) return "Sonuçlanmış tahmin iptal edilemez.";
            w.CancelledAt ??= DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            await _notifier.WatchAsync(partyId, "watchUpdated", new { pred = w.Id }, ct);
            return null;
        }

        /// <summary>Doğru seçeneği işaretler ve doğru bilenlere puanı verir (bir kez).</summary>
        public async Task<string?> ResolvePredictionAsync(int partyId, int predictionId, int correct, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            var w = await _db.WatchPredictions.Include(x => x.WatchParty).Include(x => x.Picks).ThenInclude(x => x.User)
                .FirstOrDefaultAsync(x => x.Id == predictionId && x.WatchPartyId == partyId, ct);
            if (w == null) return "Tahmin bulunamadı.";
            var st = PredStateOf(w, now);
            if (st == WatchPredState.Open) return "Önce tahmini kapat (ya da süresinin dolmasını bekle).";
            if (st != WatchPredState.Closed) return "Bu tahmin zaten sonuçlandı ya da iptal edildi.";
            if (correct < 1 || correct > w.Options().Count) return "Geçersiz seçenek.";
            w.Correct = correct;
            w.ResolvedAt = now;
            var winners = new List<WatchPredictionPick>();
            foreach (var pick in w.Picks.Where(x => x.Choice == correct))
            {
                if (pick.User.PickemBanned || _pickem.NewAccountBlock(pick.User) != null) continue;
                pick.PointsAwarded = w.Points;
                pick.User.LoyaltyPoints += w.Points;
                var note = $"Ortak yayın tahmini: {w.Question}";
                _db.PointTransactions.Add(new PointTransaction
                {
                    UserId = pick.UserId, Amount = w.Points, Reason = PointReason.WatchPrediction, RefId = $"watchpred:{w.Id}",
                    Note = note.Length > 200 ? note[..200] : note
                });
                winners.Add(pick);
            }
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            foreach (var pick in winners)
                await NotifyAsync(pick.UserId, NotificationType.PickemResult,
                    L.For(pick.User.PreferredLanguage, "Ortak yayın tahminin tuttu: {0} +{1} sadakat puanı", w.Question, w.Points), Url(w.WatchParty), ct);
            await _notifier.WatchAsync(partyId, "watchUpdated", new { pred = w.Id }, ct);
            return null;
        }

        // ---------- Arka plan: hatırlatma, açılış konusu ve sonuçlandırma ----------

        public async Task ProcessAsync(CancellationToken ct)
        {
            var now = DateTime.UtcNow;

            var due = await _db.WatchReminders.Where(r => r.NotifiedAt == null)
                .Join(_db.WatchParties.Where(p => p.IsPublished && p.CancelledAt == null && p.StartsAt > now && p.StartsAt <= now.AddMinutes(10)),
                    r => r.WatchPartyId, p => p.Id, (r, p) => new { Reminder = r, Party = p })
                .Join(_db.Users, x => x.Reminder.UserId, u => u.Id, (x, u) => new { x.Reminder, x.Party, u.PreferredLanguage })
                .Take(200).ToListAsync(ct);
            foreach (var x in due)
            {
                x.Reminder.NotifiedAt = now;
                await _db.SaveChangesAsync(ct);
                var mins = Math.Max(1, (int)Math.Ceiling((x.Party.StartsAt - now).TotalMinutes));
                await NotifyAsync(x.Reminder.UserId, NotificationType.PickemReminder,
                    L.For(x.PreferredLanguage, "Ortak yayın {0} dakika sonra başlıyor: {1}", mins, x.Party.Title), Url(x.Party), ct);
            }

            // Başlayan yayın: toplulukta konu.
            var starting = await _db.WatchParties.Include(p => p.Match!).ThenInclude(m => m.Opponents).ThenInclude(o => o.Team)
                .Where(p => p.IsPublished && p.CancelledAt == null && p.StartedPostAt == null && p.StartsAt <= now && p.EndsAt > now)
                .AsSplitQuery().Take(5).ToListAsync(ct);
            foreach (var p in starting)
            {
                p.StartedPostAt = now;
                await _db.SaveChangesAsync(ct);
                try { p.PostId = await StartPostAsync(p, ct); await _db.SaveChangesAsync(ct); }
                catch (Exception ex) { _logger.LogWarning(ex, "Ortak yayın {Id} konusu açılamadı.", p.Id); }
                await _notifier.WatchAsync(p.Id, "watchUpdated", new { reload = true }, ct);
            }

            var ended = await _db.WatchParties.Where(p => p.IsPublished && p.CancelledAt == null && p.SettledAt == null && p.EndsAt.AddSeconds(30) <= now)
                .Take(5).ToListAsync(ct);
            foreach (var p in ended)
            {
                try { await SettleAsync(p, ct); }
                catch (Exception ex) { _logger.LogWarning(ex, "Ortak yayın {Id} sonuçlandırılamadı.", p.Id); }
            }
        }

        private async Task SettleAsync(WatchParty p, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            await _db.Entry(p).ReloadAsync(ct);
            if (p.SettledAt != null) return;
            // Açık kalan mini tahminler kapanır (sonucu yönetici sonra da girebilir).
            foreach (var w in await _db.WatchPredictions.Where(x => x.WatchPartyId == p.Id && x.CancelledAt == null && x.ResolvedAt == null && x.ClosesAt > now).ToListAsync(ct))
                w.ClosesAt = now;
            var presences = await _db.WatchPresences.Include(x => x.User).Where(x => x.WatchPartyId == p.Id).ToListAsync(ct);
            var qualified = new List<WatchPresence>();
            foreach (var pr in presences)
            {
                if (pr.Seconds < QualifySeconds && pr.Messages == 0) continue;
                pr.Qualified = true;
                qualified.Add(pr);
                if (p.ParticipationPoints <= 0 || pr.User.PickemBanned || _pickem.NewAccountBlock(pr.User) != null) continue;
                pr.PointsAwarded = p.ParticipationPoints;
                pr.User.LoyaltyPoints += p.ParticipationPoints;
                var note = $"Ortak yayın katılımı: {p.Title}";
                _db.PointTransactions.Add(new PointTransaction
                {
                    UserId = pr.UserId, Amount = p.ParticipationPoints, Reason = PointReason.WatchParty, RefId = $"watch:{p.Id}",
                    Note = note.Length > 200 ? note[..200] : note
                });
            }
            p.SettledAt = now;
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            _logger.LogInformation("Ortak yayın {Id} bitti: {Watchers} izleyici, {Qualified} katılım.", p.Id, presences.Count, qualified.Count);

            try { await SummaryAsync(p, presences.Count, ct); }
            catch (Exception ex) { _logger.LogWarning(ex, "Ortak yayın özeti eklenemedi."); }
            foreach (var pr in qualified.Where(x => x.PointsAwarded > 0))
                await NotifyAsync(pr.UserId, NotificationType.PickemResult,
                    L.For(pr.User.PreferredLanguage, "Ortak yayına katıldın: {0} +{1} sadakat puanı", p.Title, pr.PointsAwarded), Url(p), ct);
            await _notifier.WatchAsync(p.Id, "watchUpdated", new { reload = true }, ct);
        }

        private async Task<int?> StartPostAsync(WatchParty p, CancellationToken ct)
        {
            var communities = await _db.Communities.AsNoTracking().ToListAsync(ct);
            var community = communities.FirstOrDefault(c => p.GameId != null && c.GameId == p.GameId) ?? communities.FirstOrDefault(c => c.Slug == "genel");
            if (community == null) return null;
            var system = await _autoPosts.SystemUserAsync(ct);
            var streamer = Plain(Streamer(p));
            var vs = "";
            if (p.Match != null && p.Match.Opponents.Count == 2)
            {
                var s = p.Match.Opponents.OrderBy(o => o.Position).ToList();
                vs = $"\n- Maç: **{Plain(s[0].Team.Name)} vs {Plain(s[1].Team.Name)}**";
            }
            var body = $"**{Plain(p.Title)}** ortak yayını başladı! {streamer} ile birlikte izliyoruz.\n" +
                       $"- Yayın, sohbet ve mini tahminler: [Ortak yayın sayfası]({Url(p)})" + vs +
                       $"\n- Kanal: [{PlatformName(p.Platform)} / {Plain(p.Channel)}]({ChannelUrl(p)})" +
                       "\n\nEn az 15 dakika izleyen ya da sohbete yazan üyeler katılım puanı kazanır. Lütfen saygılı ol, spoiler ve küfür yok.";
            var title = $"Ortak yayın: {p.Title}";
            var post = new Post
            {
                CommunityId = community.Id, AuthorId = system.Id, MatchId = null, Title = title.Length > 200 ? title[..200] : title, Body = body,
                CreatedAt = DateTime.UtcNow, LastActivityAt = DateTime.UtcNow
            };
            _db.Posts.Add(post);
            await _db.SaveChangesAsync(ct);
            return post.Id;
        }

        private async Task SummaryAsync(WatchParty p, int watchers, CancellationToken ct)
        {
            if (p.PostId == null) return;
            var post = await _db.Posts.FirstOrDefaultAsync(x => x.Id == p.PostId, ct);
            if (post == null || post.Body.Contains("**Yayın bitti.**")) return;
            var messages = await _db.WatchMessages.CountAsync(m => m.WatchPartyId == p.Id && m.DeletedAt == null, ct);
            var preds = await _db.WatchPredictions.CountAsync(w => w.WatchPartyId == p.Id && w.CancelledAt == null, ct);
            var result = "";
            if (p.MatchId != null)
            {
                var m = await _db.Matches.AsNoTracking().Include(x => x.Opponents).ThenInclude(o => o.Team).FirstOrDefaultAsync(x => x.Id == p.MatchId, ct);
                if (m != null && m.Status == MatchStatus.Finished && m.Opponents.Count == 2)
                {
                    var s = m.Opponents.OrderBy(o => o.Position).ToList();
                    result = $"\n- Sonuç: {Plain(s[0].Team.Name)} {s[0].Score ?? 0} - {s[1].Score ?? 0} {Plain(s[1].Team.Name)}";
                }
            }
            post.Body += $"\n\n---\n**Yayın bitti.** Katıldığınız için teşekkürler!{result}\n- Sayfada izleyen üye: {watchers}\n- Sohbet mesajı: {messages}\n- Mini tahmin: {preds}";
            post.UpdatedAt = DateTime.UtcNow;
            post.LastActivityAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }

        private async Task NotifyAsync(int userId, NotificationType type, string title, string url, CancellationToken ct)
        {
            var n = new Notification { UserId = userId, Type = type, Title = title.Length > 200 ? title[..200] : title, Url = url };
            _db.Notifications.Add(n);
            await _db.SaveChangesAsync(ct);
            try
            {
                var unread = await _db.Notifications.CountAsync(x => x.UserId == userId && x.ReadAt == null, ct);
                await _notifier.NotifyUserAsync(userId, new { n.Id, n.Title, n.Body, n.Url, type = n.Type.ToString(), unread }, ct);
            }
            catch (Exception ex) { _logger.LogDebug(ex, "Ortak yayın bildirimi gönderilemedi."); }
        }
    }
}
