using System.Text.RegularExpressions;
using ESPORTSNews.Data;
using ESPORTSNews.Models;
using ESPORTSNews.Models.Community;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Models.Pickem;
using ESPORTSNews.Services.I18n;
using ESPORTSNews.Services.Live;
using ESPORTSNews.Services.Pickem;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ESPORTSNews.Services.Community
{
    public class ClipOptions
    {
        public bool Enabled { get; set; } = true;
        /// <summary>Bir üyenin haftada paylaşabileceği klip sayısı.</summary>
        public int MaxClipsPerWeek { get; set; } = 2;
        /// <summary>Bir üyenin haftada verebileceği oy sayısı (her klibe en fazla bir).</summary>
        public int VotesPerWeek { get; set; } = 3;
        /// <summary>Haftanın ilk üç klibinin sahibine sadakat puanı.</summary>
        public int FirstPoints { get; set; } = 100;
        public int SecondPoints { get; set; } = 50;
        public int ThirdPoints { get; set; } = 25;
        /// <summary>Kazanan klibin duyurulduğu topluluk.</summary>
        public string CommunitySlug { get; set; } = "genel";
    }

    /// <summary>Doğrulanmış klip bağlantısı.</summary>
    public record ClipLink(ClipPlatform Platform, string Key, string? Channel, string Url);

    /// <summary>
    /// Haftanın klibi (Faz 11a-3). Klip bağlantıyla paylaşılır (Twitch, YouTube, Kick); dosya yüklenmez. Bağlantı yalnızca
    /// bilinen biçimlerden çözülür ve gösterilen adres güvenli parçalardan yeniden kurulur. Oynatıcı tıklanınca yüklenir,
    /// böylece sayfa açılınca üçüncü taraf çerez ya da istek oluşmaz.
    /// </summary>
    public class ClipService
    {
        private static readonly TimeZoneInfo Tz = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

        private static readonly Regex TwitchSlug = new(@"^[A-Za-z0-9_-]{4,100}$", RegexOptions.Compiled);
        private static readonly Regex YouTubeId = new(@"^[A-Za-z0-9_-]{11}$", RegexOptions.Compiled);
        private static readonly Regex ChannelName = new(@"^[A-Za-z0-9_-]{2,30}$", RegexOptions.Compiled);
        private static readonly Regex KickClipId = new(@"^clip_[A-Za-z0-9]{6,60}$", RegexOptions.Compiled);

        private readonly AppDbContext _db;
        private readonly ClipOptions _options;
        private readonly PickemService _pickem;
        private readonly LiveNotifier _notifier;
        private readonly AutoPostService _autoPosts;
        private readonly ILogger<ClipService> _logger;

        public ClipService(AppDbContext db, IOptions<ClipOptions> options, PickemService pickem, LiveNotifier notifier,
            AutoPostService autoPosts, ILogger<ClipService> logger)
        {
            _db = db;
            _options = options.Value;
            _pickem = pickem;
            _notifier = notifier;
            _autoPosts = autoPosts;
            _logger = logger;
        }

        public ClipOptions Options => _options;

        // ---------- Hafta ----------

        /// <summary>Verilen anın haftasının başlangıcı: pazartesi 00:00 TSİ (UTC olarak).</summary>
        public static DateTime WeekStartOf(DateTime utc)
        {
            var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Tz);
            var days = ((int)local.DayOfWeek + 6) % 7;
            var monday = local.Date.AddDays(-days);
            return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(monday, DateTimeKind.Unspecified), Tz);
        }

        public static DateTime CurrentWeek => WeekStartOf(DateTime.UtcNow);

        /// <summary>Haftanın bitişi (sonraki pazartesi 00:00 TSİ).</summary>
        public static DateTime WeekEnd(DateTime weekStart) => WeekStartOf(weekStart.AddDays(7).AddHours(12));

        public static string WeekLabel(DateTime weekStart)
        {
            var a = TimeZoneInfo.ConvertTimeFromUtc(weekStart, Tz);
            var b = TimeZoneInfo.ConvertTimeFromUtc(WeekEnd(weekStart), Tz).AddDays(-1);
            var c = System.Globalization.CultureInfo.CurrentCulture;
            return $"{a.ToString("d MMM", c)} – {b.ToString("d MMM yyyy", c)}";
        }

        // ---------- Bağlantılar ----------

        /// <summary>Bağlantıyı çözer; bilinmeyen biçimde null döner.</summary>
        public static ClipLink? Parse(string? input)
        {
            if (string.IsNullOrWhiteSpace(input) || input.Length > 400) return null;
            var raw = input.Trim();
            if (!raw.Contains("://")) raw = "https://" + raw;
            if (!Uri.TryCreate(raw, UriKind.Absolute, out var uri) || (uri.Scheme != "https" && uri.Scheme != "http")) return null;
            var host = uri.Host.ToLowerInvariant();
            if (host.StartsWith("www.")) host = host[4..];
            var parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(uri.Query);
            string? Q(string k) => query.TryGetValue(k, out var v) ? v.ToString() : null;

            switch (host)
            {
                case "clips.twitch.tv":
                {
                    var slug = parts.Length == 1 && parts[0] != "embed" ? parts[0] : parts.Length == 1 ? Q("clip") : null;
                    return slug != null && TwitchSlug.IsMatch(slug) ? Twitch(slug, null) : null;
                }
                case "twitch.tv":
                case "m.twitch.tv":
                {
                    // /{kanal}/clip/{slug} ya da /clip/{slug}
                    if (parts.Length == 3 && parts[1] == "clip" && ChannelName.IsMatch(parts[0]) && TwitchSlug.IsMatch(parts[2]))
                        return Twitch(parts[2], parts[0]);
                    if (parts.Length == 2 && parts[0] == "clip" && TwitchSlug.IsMatch(parts[1])) return Twitch(parts[1], null);
                    return null;
                }
                case "youtube.com":
                case "m.youtube.com":
                case "youtube-nocookie.com":
                {
                    string? id = null;
                    if (parts.Length == 1 && parts[0] == "watch") id = Q("v");
                    else if (parts.Length == 2 && (parts[0] == "shorts" || parts[0] == "embed" || parts[0] == "live")) id = parts[1];
                    return id != null && YouTubeId.IsMatch(id) ? new ClipLink(ClipPlatform.YouTube, id, null, $"https://www.youtube.com/watch?v={id}") : null;
                }
                case "youtu.be":
                    return parts.Length == 1 && YouTubeId.IsMatch(parts[0])
                        ? new ClipLink(ClipPlatform.YouTube, parts[0], null, $"https://www.youtube.com/watch?v={parts[0]}") : null;
                case "kick.com":
                {
                    // /{kanal}/clips/{clip_...} ya da /{kanal}?clip={clip_...}
                    string? channel = parts.Length >= 1 ? parts[0] : null, id = null;
                    if (parts.Length == 3 && parts[1] == "clips") id = parts[2];
                    else if (parts.Length == 1) id = Q("clip");
                    if (channel == null || id == null || !ChannelName.IsMatch(channel) || !KickClipId.IsMatch(id)) return null;
                    return new ClipLink(ClipPlatform.Kick, id, channel, $"https://kick.com/{channel}/clips/{id}");
                }
                default:
                    return null;
            }
        }

        private static ClipLink Twitch(string slug, string? channel) =>
            new(ClipPlatform.Twitch, slug, channel, channel != null ? $"https://www.twitch.tv/{channel}/clip/{slug}" : $"https://clips.twitch.tv/{slug}");

        /// <summary>Gömülü oynatıcı adresi (Kick için null: resmi klip oynatıcısı yok). parentHost: Twitch'in istediği site adı.</summary>
        public static string? EmbedUrl(Clip c, string parentHost) => c.Platform switch
        {
            ClipPlatform.Twitch => $"https://clips.twitch.tv/embed?clip={Uri.EscapeDataString(c.VideoKey)}&parent={Uri.EscapeDataString(parentHost)}&autoplay=true",
            ClipPlatform.YouTube => $"https://www.youtube-nocookie.com/embed/{Uri.EscapeDataString(c.VideoKey)}?autoplay=1&rel=0",
            _ => null
        };

        public static string PlatformName(ClipPlatform p) => p switch
        {
            ClipPlatform.Twitch => "Twitch",
            ClipPlatform.YouTube => "YouTube",
            _ => "Kick"
        };

        public static string ClipUrl(Clip c) => $"/Klipler/{c.Id}";

        // ---------- Sorgular ----------

        public IQueryable<Clip> Visible() => _db.Clips.Where(c => c.HiddenAt == null);

        public Task<Clip?> LoadAsync(int id, CancellationToken ct) =>
            _db.Clips.Include(c => c.User).Include(c => c.Game).FirstOrDefaultAsync(c => c.Id == id, ct);

        public async Task<List<Clip>> WeekAsync(DateTime weekStart, string? sort, int? gameId, CancellationToken ct)
        {
            var q = Visible().AsNoTracking().Include(c => c.User).Include(c => c.Game).Where(c => c.WeekStart == weekStart);
            if (gameId != null) q = q.Where(c => c.GameId == gameId);
            q = sort == "new" ? q.OrderByDescending(c => c.CreatedAt) : q.OrderByDescending(c => c.VoteCount).ThenBy(c => c.CreatedAt);
            return await q.Take(120).ToListAsync(ct);
        }

        public async Task<HashSet<int>> MyVotesAsync(int userId, DateTime weekStart, CancellationToken ct) =>
            (await _db.ClipVotes.Where(v => v.UserId == userId && v.WeekStart == weekStart).Select(v => v.ClipId).ToListAsync(ct)).ToHashSet();

        public Task<int> MyClipCountAsync(int userId, DateTime weekStart, CancellationToken ct) =>
            _db.Clips.CountAsync(c => c.UserId == userId && c.WeekStart == weekStart && c.HiddenAt == null, ct);

        /// <summary>Geçmiş haftaların ilk üçü (yeniden eskiye).</summary>
        public async Task<List<(DateTime Week, List<Clip> Top)>> HistoryAsync(int weeks, CancellationToken ct)
        {
            var settled = await _db.ClipWeeks.AsNoTracking().OrderByDescending(w => w.WeekStart).Take(weeks).Select(w => w.WeekStart).ToListAsync(ct);
            var clips = await Visible().AsNoTracking().Include(c => c.User).Include(c => c.Game)
                .Where(c => settled.Contains(c.WeekStart) && c.Rank != null).ToListAsync(ct);
            return settled.Select(w => (w, clips.Where(c => c.WeekStart == w).OrderBy(c => c.Rank).ToList())).ToList();
        }

        /// <summary>Son sonuçlanan haftanın kazananı (ana sayfa).</summary>
        public Task<Clip?> LatestWinnerAsync(CancellationToken ct) =>
            Visible().AsNoTracking().Include(c => c.User).Include(c => c.Game)
                .Where(c => c.Rank == 1).OrderByDescending(c => c.WeekStart).FirstOrDefaultAsync(ct);

        // ---------- Paylaşma ve oy ----------

        private async Task<(string? Error, User? User)> CanTakePartAsync(int userId, CancellationToken ct)
        {
            if (!_options.Enabled) return (L.T("Haftanın klibi şu an kapalı."), null);
            var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (user == null) return (L.T("Giriş yapmalısın."), null);
            if (user.MutedUntil != null && user.MutedUntil > DateTime.UtcNow) return (L.T("Hesabın şu an susturuldu; klip paylaşamaz ve oy veremezsin."), null);
            if (user.PickemBanned) return (L.T("Hesabın puanlı etkinliklerden çıkarıldı. Bir hata olduğunu düşünüyorsan İletişim sayfasından yaz."), null);
            var wait = _pickem.NewAccountBlock(user);
            return wait != null ? (wait, null) : (null, user);
        }

        public async Task<(string? Error, Clip? Clip)> SubmitAsync(int userId, string? url, string? title, int? gameId, CancellationToken ct)
        {
            var (err, user) = await CanTakePartAsync(userId, ct);
            if (err != null) return (err, null);
            var link = Parse(url);
            if (link == null) return (L.T("Bağlantı tanınmadı. Twitch klip, YouTube (video ya da Shorts) veya Kick klip bağlantısı yapıştır."), null);
            title = string.Join(' ', (title ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            if (title.Length < 4 || title.Length > 80) return (L.T("Başlık 4-80 karakter olmalı."), null);
            if (gameId != null && !await _db.Games.AnyAsync(g => g.Id == gameId, ct)) gameId = null;
            var week = CurrentWeek;
            if (await MyClipCountAsync(userId, week, ct) >= _options.MaxClipsPerWeek)
                return (L.T("Bu hafta en fazla {0} klip paylaşabilirsin.", _options.MaxClipsPerWeek), null);
            if (await _db.Clips.AnyAsync(c => c.WeekStart == week && c.Platform == link.Platform && c.VideoKey == link.Key && c.HiddenAt == null, ct))
                return (L.T("Bu klip bu hafta zaten paylaşıldı."), null);
            var clip = new Clip
            {
                UserId = user!.Id, GameId = gameId, Title = title, Platform = link.Platform, VideoKey = link.Key,
                Channel = link.Channel, SourceUrl = link.Url, WeekStart = week, CreatedAt = DateTime.UtcNow
            };
            _db.Clips.Add(clip);
            await _db.SaveChangesAsync(ct);
            return (null, clip);
        }

        /// <summary>Oy ver ya da oyu geri al. Dönen: hata, son oy sayısı, üyenin oyu var mı, kalan oy hakkı.</summary>
        public async Task<(string? Error, int Votes, bool Voted, int Left)> ToggleVoteAsync(int clipId, int userId, CancellationToken ct)
        {
            var (err, _) = await CanTakePartAsync(userId, ct);
            var clip = await _db.Clips.FirstOrDefaultAsync(c => c.Id == clipId && c.HiddenAt == null, ct);
            if (clip == null) return (L.T("Klip bulunamadı."), 0, false, 0);
            var week = CurrentWeek;
            var used = await _db.ClipVotes.CountAsync(v => v.UserId == userId && v.WeekStart == week, ct);
            if (err != null) return (err, clip.VoteCount, false, Math.Max(0, _options.VotesPerWeek - used));
            if (clip.WeekStart != week) return (L.T("Bu haftanın oylaması kapandı."), clip.VoteCount, false, Math.Max(0, _options.VotesPerWeek - used));
            if (clip.UserId == userId) return (L.T("Kendi klibine oy veremezsin."), clip.VoteCount, false, Math.Max(0, _options.VotesPerWeek - used));
            var mine = await _db.ClipVotes.FirstOrDefaultAsync(v => v.ClipId == clipId && v.UserId == userId, ct);
            if (mine != null)
            {
                _db.ClipVotes.Remove(mine);
                used--;
            }
            else
            {
                if (used >= _options.VotesPerWeek)
                    return (L.T("Bu haftaki {0} oy hakkını kullandın. Bir oyunu geri alıp başka klibe verebilirsin.", _options.VotesPerWeek), clip.VoteCount, false, 0);
                _db.ClipVotes.Add(new ClipVote { ClipId = clipId, UserId = userId, WeekStart = week });
                used++;
            }
            try { await _db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { return (L.T("Oyun zaten kaydedildi."), clip.VoteCount, true, Math.Max(0, _options.VotesPerWeek - used)); }
            clip.VoteCount = await _db.ClipVotes.CountAsync(v => v.ClipId == clipId, ct);
            await _db.SaveChangesAsync(ct);
            return (null, clip.VoteCount, mine == null, Math.Max(0, _options.VotesPerWeek - used));
        }

        /// <summary>Klibi kaldırır: sahibi oylama sürerken, moderatör her zaman (sonuçlanmış klip puanı geri alınmaz).</summary>
        public async Task<string?> RemoveAsync(int clipId, int userId, bool staff, CancellationToken ct)
        {
            var clip = await _db.Clips.FirstOrDefaultAsync(c => c.Id == clipId && c.HiddenAt == null, ct);
            if (clip == null) return L.T("Klip bulunamadı.");
            if (!staff && (clip.UserId != userId || clip.WeekStart != CurrentWeek)) return L.T("Bu klibi kaldıramazsın.");
            if (!staff)
            {
                // Sahibi kendi klibini silebilir; oylar da silinir.
                _db.Clips.Remove(clip);
            }
            else
            {
                clip.HiddenAt = DateTime.UtcNow;
                clip.HiddenById = userId;
                var votes = await _db.ClipVotes.Where(v => v.ClipId == clipId).ToListAsync(ct);
                // Oy verenler haklarını geri alsın (hafta sürüyorsa).
                if (clip.WeekStart == CurrentWeek) _db.ClipVotes.RemoveRange(votes);
            }
            await _db.SaveChangesAsync(ct);
            return null;
        }

        // ---------- Sonuçlandırma ----------

        /// <summary>Biten haftaları sonuçlandırır: ilk üç, sadakat puanı, bildirim ve topluluk konusu.</summary>
        public async Task<int> SettleAsync(CancellationToken ct)
        {
            var current = CurrentWeek;
            var weeks = await _db.Clips.Where(c => c.WeekStart < current && !_db.ClipWeeks.Any(w => w.WeekStart == c.WeekStart))
                .Select(c => c.WeekStart).Distinct().OrderBy(w => w).Take(4).ToListAsync(ct);
            var settled = 0;
            foreach (var week in weeks)
            {
                await using var tx = await _db.Database.BeginTransactionAsync(ct);
                if (await _db.ClipWeeks.AnyAsync(w => w.WeekStart == week, ct)) continue;
                var clips = await _db.Clips.Include(c => c.User).Include(c => c.Game)
                    .Where(c => c.WeekStart == week && c.HiddenAt == null)
                    .OrderByDescending(c => c.VoteCount).ThenBy(c => c.CreatedAt).ToListAsync(ct);
                var top = clips.Where(c => c.VoteCount > 0).Take(3).ToList();
                var points = new[] { _options.FirstPoints, _options.SecondPoints, _options.ThirdPoints };
                for (var i = 0; i < top.Count; i++)
                {
                    var c = top[i];
                    c.Rank = i + 1;
                    if (points[i] > 0 && !c.User.PickemBanned)
                    {
                        c.PointsAwarded = points[i];
                        var note = $"Haftanın klibi {i + 1}.: {c.Title}";
                        _db.PointTransactions.Add(new PointTransaction
                        {
                            UserId = c.UserId, Amount = points[i], Reason = PointReason.ClipOfWeek, RefId = $"clip:{c.Id}",
                            Note = note.Length > 200 ? note[..200] : note
                        });
                        c.User.LoyaltyPoints += points[i];
                    }
                }
                var row = new ClipWeek { WeekStart = week, SettledAt = DateTime.UtcNow, WinnerClipId = top.FirstOrDefault()?.Id };
                _db.ClipWeeks.Add(row);
                await _db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                settled++;

                if (top.Count > 0)
                {
                    try { row.PostId = await PostAsync(week, top, ct); await _db.SaveChangesAsync(ct); }
                    catch (Exception ex) { _logger.LogWarning(ex, "Haftanın klibi konusu açılamadı."); }
                }
                foreach (var c in top)
                {
                    var title = L.For(c.User.PreferredLanguage, "Klibin haftanın {0}. klibi oldu: {1} (+{2} puan)", c.Rank!, c.Title, c.PointsAwarded);
                    var n = new Notification { UserId = c.UserId, Type = NotificationType.PickemResult, Title = title.Length > 200 ? title[..200] : title, Url = ClipUrl(c) };
                    _db.Notifications.Add(n);
                    await _db.SaveChangesAsync(ct);
                    try
                    {
                        var unread = await _db.Notifications.CountAsync(x => x.UserId == n.UserId && x.ReadAt == null, ct);
                        await _notifier.NotifyUserAsync(n.UserId, new { n.Id, n.Title, n.Body, n.Url, type = n.Type.ToString(), unread }, ct);
                    }
                    catch (Exception ex) { _logger.LogDebug(ex, "Klip bildirimi gönderilemedi."); }
                }
                _logger.LogInformation("Haftanın klibi sonuçlandı: {Week}, {Count} klip.", week, clips.Count);
            }
            return settled;
        }

        /// <summary>Kazananları toplulukta duyurur (sistem hesabıyla, Türkçe).</summary>
        private async Task<int?> PostAsync(DateTime week, List<Clip> top, CancellationToken ct)
        {
            var community = await _db.Communities.AsNoTracking().FirstOrDefaultAsync(c => c.Slug == _options.CommunitySlug, ct);
            if (community == null) return null;
            var system = await _autoPosts.SystemUserAsync(ct);
            var label = WeekLabelTr(week);
            var medals = new[] { "🥇", "🥈", "🥉" };
            var lines = top.Select((c, i) =>
                $"{medals[i]} **[{Plain(c.Title)}]({ClipUrl(c)})**: {Plain(c.User.Username)}{(c.Game != null ? " · " + c.Game.Name : "")} · {c.VoteCount} oy · +{c.PointsAwarded} puan");
            var body = $"Haftanın klibi oylaması bitti ({label}). Tebrikler!\n\n" + string.Join("\n", lines) +
                       "\n\nBu haftanın kliplerini izle, oyunu ver ya da kendi klibini paylaş: [Haftanın klibi](/Klipler)";
            var title = $"Haftanın klibi: {top[0].Title} ({label})";
            var post = new Post
            {
                CommunityId = community.Id, AuthorId = system.Id, Title = title.Length > 200 ? title[..200] : title, Body = body,
                CreatedAt = DateTime.UtcNow, LastActivityAt = DateTime.UtcNow
            };
            _db.Posts.Add(post);
            await _db.SaveChangesAsync(ct);
            return post.Id;
        }

        private static string WeekLabelTr(DateTime week)
        {
            var tr = new System.Globalization.CultureInfo("tr-TR");
            var a = TimeZoneInfo.ConvertTimeFromUtc(week, Tz);
            var b = TimeZoneInfo.ConvertTimeFromUtc(WeekEnd(week), Tz).AddDays(-1);
            return $"{a.ToString("d MMMM", tr)} – {b.ToString("d MMMM yyyy", tr)}";
        }

        /// <summary>Markdown'da bağlantı ve biçim bozmasın diye köşeli parantez ve biçim karakterlerini temizler.</summary>
        private static string Plain(string s) => Regex.Replace(s, @"[\[\]\(\)\*_`#>|]", "");
    }
}
