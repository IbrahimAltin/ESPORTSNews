using System.Globalization;
using System.Security.Cryptography;
using ESPORTSNews.Data;
using ESPORTSNews.Models;
using ESPORTSNews.Models.Arena;
using ESPORTSNews.Models.Community;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Services.Reports;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ESPORTSNews.Services.Community
{
    public class AutoPostOptions
    {
        public const string SectionName = "AutoPosts";

        /// <summary>Her maç için otomatik tartışma konusu açılsın mı?</summary>
        public bool MatchThreads { get; set; } = true;

        /// <summary>Konu açılacak en düşük turnuva seviyesi (s, a, b, c, d). Seviyesi bilinmeyen turnuvalar dahil edilmez.</summary>
        public string MinTier { get; set; } = "b";

        /// <summary>Maç başlamadan kaç saat önce konu açılır.</summary>
        public int HoursBefore { get; set; } = 3;

        /// <summary>Haftalık yayıncı raporu her pazartesi bu dillerde "Genel" topluluğuna konu olarak açılır.</summary>
        public List<string> WeeklyReportLanguages { get; set; } = new() { "tr" };

        /// <summary>Otomatik konuların yazarı olarak görünen sistem hesabı.</summary>
        public string SystemUsername { get; set; } = "ESPORTSNews";

        /// <summary>Her topluluk turnuvası (Arena) yayımlanınca otomatik konu açılsın mı?</summary>
        public bool ArenaTournamentThreads { get; set; } = true;
    }

    /// <summary>
    /// Toplulukta otomatik konular (Faz 9): her önemli maç için tartışma konusu (maç bitince sonuç eklenir)
    /// ve haftalık yayıncı raporu. Konular sistem hesabı adına açılır; üyelere toplu bildirim gönderilmez.
    /// </summary>
    public class AutoPostService
    {
        public const string SystemEmail = "sistem@esportsnews.invalid";
        private static readonly string[] TierOrder = { "s", "a", "b", "c", "d" };
        private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        private static readonly CultureInfo Tr = new("tr-TR");

        private readonly AppDbContext _db;
        private readonly AutoPostOptions _options;
        private readonly IPasswordHasher<User> _hasher;
        private readonly StreamReportService _reports;
        private readonly ILogger<AutoPostService> _logger;

        public AutoPostService(AppDbContext db, IOptions<AutoPostOptions> options, IPasswordHasher<User> hasher,
            StreamReportService reports, ILogger<AutoPostService> logger)
        {
            _db = db;
            _options = options.Value;
            _hasher = hasher;
            _reports = reports;
            _logger = logger;
        }

        /// <summary>Sistem hesabını bulur ya da oluşturur. Şifresi rastgele ve bilinmez; bu hesapla giriş yapılamaz.</summary>
        public async Task<User> SystemUserAsync(CancellationToken ct)
        {
            // Sistem hesabı kullanıcı adıyla değil, kimsenin kayıt olamayacağı .invalid e-postasıyla bulunur.
            var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == SystemEmail, ct);
            if (user != null) return user;
            var name = _options.SystemUsername;
            if (await _db.Users.AnyAsync(u => u.Username == name, ct)) name += "-sistem";
            user = new User
            {
                Username = name, FullName = "ESPORTSNews", Email = SystemEmail,
                EnrollmentDate = DateTime.UtcNow, Role = UserRole.Member
            };
            user.Password = _hasher.HashPassword(user, Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)));
            _db.Users.Add(user);
            await _db.SaveChangesAsync(ct);
            return user;
        }

        private static bool TierAllowed(string? tier, string minTier)
        {
            var i = Array.IndexOf(TierOrder, tier?.Trim().ToLowerInvariant());
            var min = Array.IndexOf(TierOrder, minTier.Trim().ToLowerInvariant());
            return i >= 0 && i <= (min < 0 ? 2 : min);
        }

        private static string Local(DateTime? utc) =>
            utc == null ? "belirsiz" : TimeZoneInfo.ConvertTimeFromUtc(utc.Value, Istanbul).ToString("dd MMMM yyyy, HH:mm", Tr) + " (TSİ)";

        /// <summary>Yaklaşan/canlı maçlar için konu açar, biten maçların konusuna sonucu ekler.</summary>
        public async Task<int> ProcessMatchThreadsAsync(CancellationToken ct)
        {
            if (!_options.MatchThreads) return 0;
            var now = DateTime.UtcNow;
            var until = now.AddHours(Math.Max(0, _options.HoursBefore));

            var candidates = await _db.Matches
                .Include(m => m.Tournament).ThenInclude(t => t.Game)
                .Include(m => m.Opponents).ThenInclude(o => o.Team)
                .Where(m => m.Opponents.Count == 2
                            && (m.Status == MatchStatus.Live || (m.Status == MatchStatus.Upcoming && m.ScheduledAt != null && m.ScheduledAt <= until && m.ScheduledAt > now.AddHours(-6)))
                            && !_db.Posts.Any(p => p.MatchId == m.Id))
                .AsSplitQuery().ToListAsync(ct);
            candidates = candidates.Where(m => TierAllowed(m.Tournament.Tier, _options.MinTier)).ToList();

            var created = 0;
            if (candidates.Count > 0)
            {
                var system = await SystemUserAsync(ct);
                var communities = await _db.Communities.AsNoTracking().ToListAsync(ct);
                foreach (var m in candidates)
                {
                    var community = communities.FirstOrDefault(c => c.GameId == m.Tournament.GameId)
                                    ?? communities.FirstOrDefault(c => c.Slug == "genel");
                    if (community == null) continue;
                    var sides = m.Opponents.OrderBy(o => o.Position).ToList();
                    var vs = $"{sides[0].Team.Name} vs {sides[1].Team.Name}";
                    var body =
                        $"**{m.Tournament.DisplayName}** · {(m.BestOf != null ? $"Bo{m.BestOf} · " : "")}{Local(m.ScheduledAt)}\n\n" +
                        $"- Takımlar: [{sides[0].Team.Name}](/Teams/Details/{sides[0].TeamId}) ve [{sides[1].Team.Name}](/Teams/Details/{sides[1].TeamId})\n" +
                        $"- Canlı skor ve yayınlar: [Canlı maç panosu](/Canli?game={m.Tournament.Game.Slug})\n" +
                        (m.Status == MatchStatus.Upcoming ? $"- Tahminini yap: [Tahmin Ligi](/Tahmin#mac-{m.Id})\n" : "") +
                        "\nMaç hakkındaki yorumlarını buraya yazabilirsin. Lütfen saygılı ol, spoiler ve küfür yok.";
                    var post = new Post
                    {
                        CommunityId = community.Id, AuthorId = system.Id, MatchId = m.Id, TournamentId = m.TournamentId,
                        Title = $"Maç konusu: {vs} | {m.Tournament.DisplayName}".Length > 200 ? $"Maç konusu: {vs}" : $"Maç konusu: {vs} | {m.Tournament.DisplayName}",
                        Body = body, CreatedAt = now, LastActivityAt = now
                    };
                    _db.Posts.Add(post);
                    created++;
                }
                await _db.SaveChangesAsync(ct);
            }

            // Biten maç: sonucu konuya ekle (bir kez).
            var systemId = await _db.Users.Where(u => u.Email == SystemEmail).Select(u => (int?)u.Id).FirstOrDefaultAsync(ct);
            if (systemId == null) return created;
            var finished = await _db.Posts
                .Include(p => p.Match!).ThenInclude(m => m.Opponents).ThenInclude(o => o.Team)
                .Where(p => p.MatchId != null && p.AuthorId == systemId
                            && (p.Match!.Status == MatchStatus.Finished || p.Match.Status == MatchStatus.Canceled)
                            && !p.Body.Contains("**Sonuç:**") && !p.Body.Contains("**Maç iptal edildi.**"))
                .AsSplitQuery().Take(200).ToListAsync(ct);
            foreach (var p in finished)
            {
                var m = p.Match!;
                if (m.Status == MatchStatus.Canceled)
                {
                    p.Body += "\n\n---\n**Maç iptal edildi.**";
                }
                else
                {
                    var sides = m.Opponents.OrderBy(o => o.Position).ToList();
                    var winner = sides.FirstOrDefault(o => o.TeamId == m.WinnerTeamId)?.Team.Name;
                    p.Body += $"\n\n---\n**Sonuç:** {sides[0].Team.Name} {sides[0].Score ?? 0} - {sides[1].Score ?? 0} {sides[1].Team.Name}" +
                              (winner != null ? $" · Kazanan: **{winner}**" : "");
                }
                p.UpdatedAt = now;
                p.LastActivityAt = now;
            }
            if (finished.Count > 0) await _db.SaveChangesAsync(ct);
            if (created + finished.Count > 0)
                _logger.LogInformation("Maç konuları: {Created} yeni konu, {Finished} sonuç eklendi.", created, finished.Count);
            return created;
        }

        private const string ArenaStarted = "**Turnuva başladı.**";
        private const string ArenaChampion = "**Şampiyon:**";
        private const string ArenaCancelled = "**Turnuva iptal edildi.**";

        /// <summary>
        /// Topluluk turnuvaları (Faz 10d): yayımlanan (taslak olmayan) her turnuva için oyunun topluluğunda bir konu açar;
        /// turnuva başlayınca, bitince (şampiyon) ya da iptal edilince konuya bir kez not ekler.
        /// </summary>
        public async Task<int> ProcessArenaTournamentThreadsAsync(CancellationToken ct)
        {
            if (!_options.ArenaTournamentThreads) return 0;
            var now = DateTime.UtcNow;
            var fresh = await _db.ArenaTournaments.Include(t => t.Game)
                .Where(t => t.Status != ArenaTournamentStatus.Draft && !_db.Posts.Any(p => p.ArenaTournamentId == t.Id))
                .OrderBy(t => t.Id).Take(20).ToListAsync(ct);
            var created = 0;
            if (fresh.Count > 0)
            {
                var system = await SystemUserAsync(ct);
                var communities = await _db.Communities.AsNoTracking().ToListAsync(ct);
                foreach (var t in fresh)
                {
                    var community = communities.FirstOrDefault(c => c.GameId == t.GameId) ?? communities.FirstOrDefault(c => c.Slug == "genel");
                    if (community == null) continue;
                    var link = $"/Arena/Turnuva/{t.Id}";
                    var lines = new List<string>
                    {
                        $"- Oyun: **{t.Game.Name}** · {(t.Kind == ArenaTournamentKind.InviteOnly ? "davetli turnuva" : "herkese açık")}",
                        $"- Başlangıç: {Local(t.StartsAt)}" + (t.RegistrationClosesAt != null ? $" · kayıtlar {Local(t.RegistrationClosesAt)} tarihinde kapanır" : ""),
                        t.Format == ArenaFormat.DoubleElimination
                            ? $"- Biçim: çift eleme (iki kez kaybeden elenir), en fazla {t.MaxTeams} takım, {t.TeamSize} kişilik kadro · maçlar Bo{t.BestOf}, ağaç finalleri Bo{t.SemiFinalBestOf}, büyük final Bo{t.FinalBestOf}"
                            : $"- Biçim: tek eleme, en fazla {t.MaxTeams} takım, {t.TeamSize} kişilik kadro · maçlar Bo{t.BestOf}, yarı final Bo{t.SemiFinalBestOf}, final Bo{t.FinalBestOf}"
                    };
                    if (t.HasPrize && !string.IsNullOrWhiteSpace(t.PrizeText)) lines.Add($"- Ödül: {t.PrizeText!.Trim()}");
                    if (t.PointsEnabled) lines.Add($"- Sadakat puanı: galibiyet başına {t.PointsPerWin}, şampiyona {t.ChampionPoints}");
                    if (t.PredictionsEnabled) lines.Add(t.PointsEnabled && t.PredictionPoints > 0
                        ? $"- Seyirci tahminleri açık: tahmin ücreti {t.PredictionPoints} puan, tutarsa {t.PredictionPoints * t.PredictionMultiplier} puan"
                        : "- Seyirci tahminleri açık (puansız)");
                    var body = $"**{t.Title}** turnuvası Arena'da açıldı.\n\n" + string.Join("\n", lines) +
                               $"\n\nAyrıntılar, ağaç ve canlı maçlar: [Turnuva sayfası]({link})" +
                               (t.Kind == ArenaTournamentKind.Open && t.Status == ArenaTournamentStatus.Registration ? $"\nTakımınla katıl: [Kayıt ol]({link}/Kayit)" : "") +
                               "\n\nTurnuva hakkındaki yorumlarını, takım arayışını ve tahminlerini buraya yazabilirsin. Lütfen saygılı ol.";
                    var title = $"Turnuva: {t.Title} ({t.Game.Name})";
                    _db.Posts.Add(new Post
                    {
                        CommunityId = community.Id, AuthorId = system.Id, ArenaTournamentId = t.Id,
                        Title = title.Length > 200 ? title[..200] : title, Body = body, CreatedAt = now, LastActivityAt = now
                    });
                    created++;
                }
                await _db.SaveChangesAsync(ct);
            }

            // Durum değişikliklerini konuya bir kez ekle.
            var posts = await _db.Posts.Include(p => p.ArenaTournament!)
                .Where(p => p.ArenaTournamentId != null && !p.Body.Contains(ArenaCancelled) && !p.Body.Contains(ArenaChampion)
                            && (p.ArenaTournament!.Status == ArenaTournamentStatus.Cancelled || p.ArenaTournament.Status == ArenaTournamentStatus.Finished
                                || (p.ArenaTournament.Status == ArenaTournamentStatus.Running && !p.Body.Contains(ArenaStarted))))
                .Take(50).ToListAsync(ct);
            foreach (var p in posts)
            {
                var t = p.ArenaTournament!;
                if (t.Status == ArenaTournamentStatus.Cancelled) p.Body += $"\n\n---\n{ArenaCancelled}";
                else if (t.Status == ArenaTournamentStatus.Finished)
                {
                    var champ = t.ChampionEntryId == null ? null
                        : await _db.ArenaEntries.Where(e => e.Id == t.ChampionEntryId).Select(e => e.Name).FirstOrDefaultAsync(ct);
                    p.Body += champ != null ? $"\n\n---\n{ArenaChampion} **{champ}** 🏆 Tebrikler!" : $"\n\n---\n{ArenaChampion} belirlenmedi.";
                }
                else p.Body += $"\n\n---\n{ArenaStarted} Maçları canlı izle: [Turnuva sayfası](/Arena/Turnuva/{t.Id})";
                p.UpdatedAt = now;
                p.LastActivityAt = now;
            }
            if (posts.Count > 0) await _db.SaveChangesAsync(ct);
            if (created + posts.Count > 0)
                _logger.LogInformation("Turnuva konuları: {Created} yeni konu, {Updated} güncelleme.", created, posts.Count);
            return created;
        }

        /// <summary>Her pazartesi (TSİ) geçen haftanın yayıncı raporunu "Genel" topluluğuna konu olarak açar.</summary>
        public async Task<int> ProcessWeeklyReportAsync(CancellationToken ct)
        {
            var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Istanbul);
            if (local.DayOfWeek != DayOfWeek.Monday || _options.WeeklyReportLanguages.Count == 0) return 0;
            var genel = await _db.Communities.AsNoTracking().FirstOrDefaultAsync(c => c.Slug == "genel", ct);
            if (genel == null) return 0;

            var (from, to) = StreamReportService.PreviousWeek(DateTime.UtcNow);
            var created = 0;
            foreach (var lang in _options.WeeklyReportLanguages.Select(Languages.Normalize).OfType<string>().Distinct())
            {
                var title = $"Haftalık yayıncı raporu ({Languages.Name(lang)}): {from:dd.MM} – {to:dd.MM.yyyy}";
                if (await _db.Posts.AnyAsync(p => p.Title == title, ct)) continue;
                var r = await _reports.BuildAsync(lang, from, to, 10, ct);
                if (r.Top.Count == 0) continue;
                var lines = r.Top.Select((s, i) =>
                    $"{i + 1}. **{s.Name}** ({s.Platform}{(s.Game != null ? ", " + s.Game : "")}): {s.ViewerHours.ToString("N0", Tr)} izleyici-saat, tepe {s.PeakViewers.ToString("N0", Tr)}");
                var system = await SystemUserAsync(ct);
                _db.Posts.Add(new Post
                {
                    CommunityId = genel.Id, AuthorId = system.Id, Title = title,
                    Body = $"Geçen hafta {Languages.Name(lang)} e-spor yayınlarında toplam **{r.ViewerHours.ToString("N0", Tr)} izleyici-saat** izlendi, " +
                           $"en yüksek anlık izleyici **{r.PeakViewers.ToString("N0", Tr)}** oldu.\n\n**En çok izlenen 10 yayıncı**\n\n" +
                           string.Join("\n", lines) + $"\n\nTüm liste ve oyun dağılımı: [Haftalık yayıncı raporu](/Rapor?lang={lang})",
                    CreatedAt = DateTime.UtcNow, LastActivityAt = DateTime.UtcNow
                });
                await _db.SaveChangesAsync(ct);
                created++;
            }
            return created;
        }
    }
}
