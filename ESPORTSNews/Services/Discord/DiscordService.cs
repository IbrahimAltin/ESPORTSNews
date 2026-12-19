using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using ESPORTSNews.Data;
using ESPORTSNews.Models.Arena;
using ESPORTSNews.Services.Arena;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ESPORTSNews.Services.Discord
{
    public class DiscordOptions
    {
        public const string SectionName = "Discord";

        /// <summary>Sitenin Discord sunucusunun davet bağlantısı (https://discord.gg/...); boşsa menüde ve altbilgide görünmez.</summary>
        public string? InviteUrl { get; set; }

        /// <summary>Turnuva duyurularının gideceği genel webhook (Sunucu ayarları > Entegrasyonlar > Webhook). Gizli tutulmalı.</summary>
        public string? WebhookUrl { get; set; }

        /// <summary>Duyurulardaki bağlantılar için sitenin açık adresi (ör. https://esportsnews.com.tr); boşsa bağlantı eklenmez.</summary>
        public string? SiteUrl { get; set; }

        /// <summary>Maç sonuçları: None (hiçbiri), Finals (yarı final, final ve ağaç finalleri), All (her maç).</summary>
        public string MatchResults { get; set; } = "Finals";

        /// <summary>Bundan eski olaylar duyurulmaz, yalnızca işaretlenir (uzun kesintiden sonra yığılmayı önler).</summary>
        public int MaxAgeHours { get; set; } = 6;
    }

    /// <summary>Discord'a giden tek bir duyuru (embed).</summary>
    public record DiscordMessage(string Title, string Description, string? Path, int Color, IReadOnlyList<(string Name, string Value)> Fields);

    /// <summary>
    /// Faz 10e-4: Arena turnuvalarını Discord webhook'u ile duyurur: kayıt açıldı, başladı, önemli maç sonuçları,
    /// battle royale oyun sonuçları, şampiyon ya da iptal. Her olay bir kez gönderilir (DiscordState / DiscordSentAt).
    /// Webhook yoksa olaylar yalnızca işaretlenir; sonradan webhook eklenince eski olaylar yığılmaz.
    /// </summary>
    public class DiscordService
    {
        public const string HttpClientName = "discord";
        private const int MaxPerRun = 5;
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
        private static readonly Regex WebhookRegex = new(@"^https://(?:(?:ptb|canary)\.)?discord(?:app)?\.com/api/webhooks/\d{5,25}/[A-Za-z0-9_\-]{20,120}$", RegexOptions.Compiled);
        private static readonly Regex InviteRegex = new(@"^https://(?:discord\.gg/[A-Za-z0-9\-]{2,40}|(?:www\.)?discord\.com/invite/[A-Za-z0-9\-]{2,40})/?$", RegexOptions.Compiled);

        public const int ColorOpen = 0x5865F2, ColorStart = 0x3BA55C, ColorResult = 0xF0B232, ColorChampion = 0xF5C518, ColorCancel = 0xED4245;

        private readonly AppDbContext _db;
        private readonly IHttpClientFactory _http;
        private readonly DiscordOptions _options;
        private readonly ILogger<DiscordService> _logger;

        public DiscordService(AppDbContext db, IHttpClientFactory http, IOptions<DiscordOptions> options, ILogger<DiscordService> logger)
        {
            _db = db;
            _http = http;
            _options = options.Value;
            _logger = logger;
        }

        public static bool IsWebhookUrl(string? url) => url != null && WebhookRegex.IsMatch(url.Trim());

        /// <summary>Menü ve altbilgi için geçerli davet bağlantısı ya da null.</summary>
        public static string? Invite(DiscordOptions o) =>
            !string.IsNullOrWhiteSpace(o.InviteUrl) && InviteRegex.IsMatch(o.InviteUrl.Trim()) ? o.InviteUrl.Trim() : null;

        public bool HasGlobalWebhook => !string.IsNullOrWhiteSpace(_options.WebhookUrl);

        private string? WebhookFor(ArenaTournament t) =>
            !t.DiscordAnnounce ? null : !string.IsNullOrWhiteSpace(t.DiscordWebhookUrl) ? t.DiscordWebhookUrl : (HasGlobalWebhook ? _options.WebhookUrl : null);

        /// <summary>Discord'da biçimlendirmeyi ve bahsetmeleri etkisiz kılar (kullanıcı adları, takım adları).</summary>
        public static string Escape(string? s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = Regex.Replace(s, @"([\\*_~`|>\[\]()#-])", @"\$1");
            return s.Replace("@", "@​");
        }

        /// <summary>Başlıklar için: embed başlığında Markdown işlenmez, yalnızca bahsetmeler etkisiz kılınır.</summary>
        public static string Plain(string? s) => string.IsNullOrEmpty(s) ? "" : s.Replace("@", "@\u200b");

        private static string Cut(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";

        private static string Local(DateTime utc) =>
            TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TournamentService.Tz).ToString("d MMMM yyyy, HH:mm", Tr) + " (TSİ)";

        private bool Fresh(DateTime? at) => at == null || at > DateTime.UtcNow.AddHours(-Math.Max(1, _options.MaxAgeHours));

        /// <summary>Gönderim sonucu: Sent, Skip (kalıcı hata ya da webhook yok; işaretle), Retry (geçici hata; sonra dene).</summary>
        public enum SendResult { Sent, Skip, Retry }

        public async Task<SendResult> SendAsync(string? webhook, DiscordMessage msg, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(webhook)) return SendResult.Skip;
            var site = _options.SiteUrl?.TrimEnd('/');
            var url = !string.IsNullOrWhiteSpace(site) && msg.Path != null ? site + msg.Path : null;
            var embed = new Dictionary<string, object?>
            {
                ["title"] = Cut(msg.Title, 256),
                ["description"] = Cut(msg.Description, 4000),
                ["color"] = msg.Color,
                ["timestamp"] = DateTime.UtcNow.ToString("o"),
                ["footer"] = new { text = "ESPORTSNews Arena" }
            };
            if (url != null) embed["url"] = url;
            if (msg.Fields.Count > 0)
                embed["fields"] = msg.Fields.Take(25).Select(f => new { name = Cut(f.Name, 256), value = Cut(string.IsNullOrWhiteSpace(f.Value) ? "-" : f.Value, 1024), inline = f.Value.Length <= 40 }).ToList();
            var payload = new Dictionary<string, object?>
            {
                ["username"] = "ESPORTSNews",
                ["embeds"] = new[] { embed },
                // Turnuva ve takım adları kullanıcıdan gelir: @everyone, rol ve kişi bahsetmeleri hiçbir zaman çalışmasın.
                ["allowed_mentions"] = new { parse = Array.Empty<string>() }
            };
            if (!string.IsNullOrWhiteSpace(site)) payload["avatar_url"] = site + "/images/pwa/icon-192.png";
            try
            {
                var client = _http.CreateClient(HttpClientName);
                // Gövde tamponlanır (Content-Length ile); parça parça (chunked) gönderim yapılmaz.
                using var body = new StringContent(System.Text.Json.JsonSerializer.Serialize(payload), System.Text.Encoding.UTF8, "application/json");
                using var res = await client.PostAsync(webhook, body, ct);
                if (res.IsSuccessStatusCode) return SendResult.Sent;
                if (res.StatusCode == HttpStatusCode.TooManyRequests || (int)res.StatusCode >= 500)
                {
                    _logger.LogInformation("Discord geçici hata {Status}; sonra yeniden denenecek.", (int)res.StatusCode);
                    return SendResult.Retry;
                }
                _logger.LogWarning("Discord webhook isteği reddedildi ({Status}); duyuru atlandı. Webhook adresini kontrol edin.", (int)res.StatusCode);
                return SendResult.Skip;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                _logger.LogInformation(ex, "Discord'a ulaşılamadı; sonra yeniden denenecek.");
                return SendResult.Retry;
            }
        }

        /// <summary>Yönetim sayfasındaki "Deneme duyurusu" düğmesi.</summary>
        public Task<SendResult> SendTestAsync(string? webhook, CancellationToken ct) =>
            SendAsync(webhook ?? _options.WebhookUrl, new DiscordMessage("ESPORTSNews: deneme duyurusu",
                "Webhook çalışıyor. Arena turnuva duyuruları bu kanala gelecek.", "/Arena/Turnuvalar", ColorOpen, Array.Empty<(string, string)>()), ct);

        private static string TeamLine(ArenaTournament t) => t.TeamSize == 1 ? "Tek kişilik" : $"{t.TeamSize} kişilik takımlar";

        public DiscordMessage OpenedMessage(ArenaTournament t)
        {
            var fields = new List<(string, string)>
            {
                ("Oyun", Escape(t.Game?.Name)),
                ("Biçim", TournamentService.FormatName(t.Format)),
                ("Katılım", $"{(t.MaxTeams == 0 ? "Sınırsız" : $"En fazla {t.MaxTeams}")} · {TeamLine(t)}"),
                ("Başlangıç", Local(t.StartsAt))
            };
            if (t.RegistrationClosesAt != null) fields.Add(("Kayıt kapanışı", Local(t.RegistrationClosesAt.Value)));
            if (t.HasPrize && !string.IsNullOrWhiteSpace(t.PrizeText)) fields.Add(("Ödül", Escape(t.PrizeText!.Trim())));
            if (t.PointsEnabled) fields.Add(("Sadakat puanı", $"Galibiyet {t.PointsPerWin} · şampiyon {t.ChampionPoints}"));
            var desc = t.Kind == ArenaTournamentKind.InviteOnly
                ? "Davetli turnuva: takımlar yönetici tarafından davet edilir."
                : t.Status == ArenaTournamentStatus.Registration ? "Kayıtlar açık. Takımınla ya da tek başına katılmak için turnuva sayfasına git." : "Turnuva yayında.";
            return new DiscordMessage($"Yeni turnuva: {Plain(t.Title)}", desc, $"/Arena/Turnuva/{t.Id}", ColorOpen, fields);
        }

        public DiscordMessage StartedMessage(ArenaTournament t, int entries) =>
            new($"Turnuva başladı: {Plain(t.Title)}",
                $"{entries} {(t.TeamSize == 1 ? "oyuncu" : "takım")} yarışıyor. Maçları ve tabloyu canlı izle.",
                $"/Arena/Turnuva/{t.Id}", ColorStart, new List<(string, string)> { ("Oyun", Escape(t.Game?.Name)), ("Biçim", TournamentService.FormatName(t.Format)) });

        public static bool IsImportant(ArenaMatch m, BracketShape s)
        {
            if (m.Bracket == ArenaBracket.GrandFinal) return true;
            if (m.Bracket == ArenaBracket.Group) return false;
            if (!s.Double) return m.Bracket == ArenaBracket.Upper && m.Round >= s.Upper - 1;
            return (m.Bracket == ArenaBracket.Upper && m.Round == s.Upper) || (m.Bracket == ArenaBracket.Lower && m.Round == s.Lower);
        }

        public DiscordMessage MatchMessage(ArenaTournament t, ArenaMatch m, BracketShape s)
        {
            var a = Escape(m.Entry1?.Name ?? "?");
            var b = Escape(m.Entry2?.Name ?? "?");
            var detail = TournamentService.ScoreDetail(m);
            var score = m.IsForfeit ? "hükmen" : $"{m.Score1}-{m.Score2}{(string.IsNullOrEmpty(detail) ? "" : " " + detail)}";
            var winner = m.WinnerEntryId == m.Entry1Id ? a : m.WinnerEntryId == m.Entry2Id ? b : null;
            return new DiscordMessage($"{TournamentService.RoundName(m, s)}: {Plain(m.Entry1?.Name ?? "?")} – {Plain(m.Entry2?.Name ?? "?")}",
                winner != null ? $"**{winner}** kazandı ({score})." : $"Sonuç: {score}",
                $"/Arena/Mac/{m.Id}", ColorResult, new List<(string, string)> { ("Turnuva", Escape(t.Title)) });
        }

        public DiscordMessage BrGameMessage(ArenaTournament t, ArenaBrGame g, List<ArenaBrRow> table)
        {
            var top = g.Results.Where(r => r.Status == ArenaBrResultStatus.Approved).OrderBy(r => r.Placement).Take(3)
                .Select(r => $"{r.Placement}. **{Escape(r.Entry?.Name)}** · {r.Kills} öldürme · {r.Points} puan");
            var lead = table.Take(3).Select(r => $"{r.Rank}. {Escape(r.Entry.Name)} ({r.Points} puan)");
            return new DiscordMessage($"{Plain(t.Title)}: {g.No}. oyun bitti", string.Join("\n", top),
                $"/Arena/Turnuva/{t.Id}#lobiler", ColorResult,
                new List<(string, string)> { ("Genel sıralama", string.Join("\n", lead)), ("Oyun", $"{g.No} / {t.BrGames}") });
        }

        public DiscordMessage EndedMessage(ArenaTournament t, string? champion) =>
            t.Status == ArenaTournamentStatus.Cancelled
                ? new($"Turnuva iptal edildi: {Plain(t.Title)}", "Bu turnuva yönetici tarafından iptal edildi.", $"/Arena/Turnuva/{t.Id}", ColorCancel, Array.Empty<(string, string)>())
                : new($"Şampiyon belli oldu: {Plain(t.Title)}",
                    champion != null ? $"🏆 **{Escape(champion)}** turnuvayı kazandı. Tebrikler!" : "Turnuva bitti.",
                    $"/Arena/Turnuva/{t.Id}", ColorChampion,
                    t.PointsEnabled && champion != null ? new List<(string, string)> { ("Şampiyonluk puanı", t.ChampionPoints.ToString(Tr)) } : Array.Empty<(string, string)>());

        /// <summary>Bekleyen duyuruları işler (ArenaTimerWorker çağırır). Gönderilen duyuru sayısını döner.</summary>
        public async Task<int> ProcessAsync(CancellationToken ct)
        {
            var sent = 0;
            var budget = MaxPerRun;
            var now = DateTime.UtcNow;

            async Task<bool> Deliver(string? webhook, DateTime? at, Func<DiscordMessage> build)
            {
                if (webhook == null || !Fresh(at)) return true; // yalnızca işaretle
                if (budget <= 0) return false;
                budget--;
                var r = await SendAsync(webhook, build(), ct);
                if (r == SendResult.Sent) sent++;
                if (r == SendResult.Retry) budget = 0; // bu turda başka deneme yapma
                return r != SendResult.Retry;
            }

            // 1) Turnuva olayları: açıldı, başladı, bitti/iptal.
            var tours = await _db.ArenaTournaments.Include(t => t.Game)
                .Where(t => t.Status != ArenaTournamentStatus.Draft
                            && (((t.DiscordState & ArenaDiscordState.Opened) == 0)
                                || ((t.DiscordState & ArenaDiscordState.Started) == 0 && t.Status >= ArenaTournamentStatus.Running && t.Status != ArenaTournamentStatus.Cancelled)
                                || ((t.DiscordState & ArenaDiscordState.Ended) == 0 && (t.Status == ArenaTournamentStatus.Finished || t.Status == ArenaTournamentStatus.Cancelled))))
                .OrderBy(t => t.Id).Take(20).ToListAsync(ct);
            foreach (var t in tours)
            {
                var hook = WebhookFor(t);
                var ended = t.Status is ArenaTournamentStatus.Finished or ArenaTournamentStatus.Cancelled;
                if ((t.DiscordState & ArenaDiscordState.Opened) == 0)
                {
                    // Bitmiş ya da iptal edilmiş turnuva için açılış duyurusu artık anlamsız.
                    if (ended || t.Status >= ArenaTournamentStatus.Running || await Deliver(hook, t.CreatedAt, () => OpenedMessage(t)))
                        t.DiscordState |= ArenaDiscordState.Opened;
                    else continue;
                }
                if ((t.DiscordState & ArenaDiscordState.Started) == 0 && t.Status >= ArenaTournamentStatus.Running && t.Status != ArenaTournamentStatus.Cancelled)
                {
                    var count = await _db.ArenaEntries.CountAsync(e => e.TournamentId == t.Id && e.Status == ArenaEntryStatus.Registered, ct);
                    if (t.Status == ArenaTournamentStatus.Finished || await Deliver(hook, t.StartedAt, () => StartedMessage(t, count)))
                        t.DiscordState |= ArenaDiscordState.Started;
                    else continue;
                }
                if ((t.DiscordState & ArenaDiscordState.Ended) == 0 && ended)
                {
                    // Önce bekleyen maç/oyun sonuçları gitsin; şampiyon duyurusu en sona.
                    var pending = await _db.ArenaMatches.AnyAsync(m => m.TournamentId == t.Id && m.Status == ArenaMatchStatus.Completed && m.DiscordSentAt == null, ct)
                                  || await _db.ArenaBrGames.AnyAsync(g => g.TournamentId == t.Id && g.Status == ArenaBrGameStatus.Done && g.DiscordSentAt == null, ct);
                    if (pending && hook != null && t.Status == ArenaTournamentStatus.Finished) continue;
                    var champ = t.ChampionEntryId == null ? null
                        : await _db.ArenaEntries.Where(e => e.Id == t.ChampionEntryId).Select(e => e.Name).FirstOrDefaultAsync(ct);
                    if (await Deliver(hook, t.FinishedAt ?? now, () => EndedMessage(t, champ)))
                        t.DiscordState |= ArenaDiscordState.Ended;
                }
            }
            await _db.SaveChangesAsync(ct);

            // 2) Maç sonuçları.
            var mode = (_options.MatchResults ?? "Finals").Trim().ToLowerInvariant();
            var matches = await _db.ArenaMatches.Include(m => m.Tournament).Include(m => m.Entry1).Include(m => m.Entry2)
                .Where(m => m.Status == ArenaMatchStatus.Completed && m.DiscordSentAt == null)
                .OrderBy(m => m.CompletedAt).Take(30).ToListAsync(ct);
            var shapes = new Dictionary<int, BracketShape>();
            foreach (var m in matches)
            {
                var t = m.Tournament;
                if (!shapes.TryGetValue(t.Id, out var shape))
                    shapes[t.Id] = shape = TournamentService.Shape(t, await _db.ArenaMatches.AsNoTracking().Where(x => x.TournamentId == t.Id).ToListAsync(ct));
                var announce = mode == "all" || (mode != "none" && IsImportant(m, shape));
                // Rakipsiz (bay) geçişler duyurulmaz.
                if (m.Entry1Id == null || m.Entry2Id == null) announce = false;
                if (!announce || await Deliver(WebhookFor(t), m.CompletedAt, () => MatchMessage(t, m, shape)))
                    m.DiscordSentAt = now;
            }

            // 3) Battle royale oyun sonuçları.
            var games = await _db.ArenaBrGames.Include(g => g.Tournament).Include(g => g.Results).ThenInclude(r => r.Entry)
                .Where(g => g.Status == ArenaBrGameStatus.Done && g.DiscordSentAt == null)
                .OrderBy(g => g.ClosedAt).Take(10).ToListAsync(ct);
            foreach (var g in games)
            {
                var t = g.Tournament;
                var hook = mode == "none" ? null : WebhookFor(t);
                List<ArenaBrRow>? table = null;
                if (hook != null && Fresh(g.ClosedAt))
                {
                    var entries = await _db.ArenaEntries.AsNoTracking().Where(e => e.TournamentId == t.Id && e.Status == ArenaEntryStatus.Registered).ToListAsync(ct);
                    var all = await _db.ArenaBrGames.AsNoTracking().Include(x => x.Results).Where(x => x.TournamentId == t.Id).ToListAsync(ct);
                    table = TournamentService.BrStandings(entries, all.Where(x => x.No <= g.No));
                }
                if (await Deliver(hook, g.ClosedAt, () => BrGameMessage(t, g, table ?? new List<ArenaBrRow>())))
                    g.DiscordSentAt = now;
            }
            await _db.SaveChangesAsync(ct);
            if (sent > 0) _logger.LogInformation("Discord: {Count} duyuru gönderildi.", sent);
            return sent;
        }
    }
}
