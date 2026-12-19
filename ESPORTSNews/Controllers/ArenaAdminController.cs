using ESPORTSNews.Data;
using ESPORTSNews.Models.Arena;
using ESPORTSNews.Services.Arena;
using ESPORTSNews.Services.Live;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Controllers
{
    public class ArenaAdminListViewModel
    {
        public List<ArenaTournament> Tournaments { get; set; } = new();
        public Dictionary<int, int> TeamCounts { get; set; } = new();
        public Dictionary<int, int> Disputes { get; set; } = new();
        public bool DiscordWebhook { get; set; }
        public bool DiscordInvite { get; set; }
    }

    public class ArenaAdminEditViewModel
    {
        public ArenaTournament? Tournament { get; set; }
        public bool DiscordWebhook { get; set; }
        public ArenaTournamentForm Form { get; set; } = new();
        public List<Models.Esports.Game> Games { get; set; } = new();
        public string? Error { get; set; }
        public ESPORTSNews.Services.Arena.BracketShape Shape { get; set; } = ESPORTSNews.Services.Arena.BracketShape.Empty;
        /// <summary>Battle royale oyunları (sonuçlarıyla).</summary>
        public List<ArenaBrGame> BrGames { get; set; } = new();
    }

    /// <summary>Yönetim: topluluk turnuvaları (Faz 10b). Admin ve üstü. Yönetim paneli Türkçedir.</summary>
    [Route("Admin/Turnuvalar")]
    public class ArenaAdminController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CurrentUser _current;
        private readonly TournamentService _tournaments;

        private readonly ESPORTSNews.Services.Discord.DiscordService _discord;
        private readonly Microsoft.Extensions.Options.IOptions<ESPORTSNews.Services.Discord.DiscordOptions> _discordOptions;

        public ArenaAdminController(AppDbContext db, CurrentUser current, TournamentService tournaments,
            ESPORTSNews.Services.Discord.DiscordService discord, Microsoft.Extensions.Options.IOptions<ESPORTSNews.Services.Discord.DiscordOptions> discordOptions)
        {
            _discord = discord;
            _discordOptions = discordOptions;
            _db = db;
            _current = current;
            _tournaments = tournaments;
        }

        private async Task<(IActionResult? Deny, SessionUser? User)> StaffAsync(CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return (Redirect($"{Request.PathBase}/Account/Login?returnUrl={Uri.EscapeDataString(Request.PathBase + Request.Path)}"), null);
            if (!user.CanModerate) return (StatusCode(403, "Bu sayfa yöneticiler (Admin ve Süper Admin) içindir."), null);
            return (null, user);
        }

        private IActionResult Back(int id, string? error, string? ok, string? anchor = null)
        {
            if (error != null) TempData["ArenaError"] = error;
            else if (ok != null) TempData["ArenaMessage"] = ok;
            return Redirect($"{Request.PathBase}/Admin/Turnuvalar/{id}{anchor}");
        }

        private Task<List<Models.Esports.Game>> GamesAsync(CancellationToken ct) =>
            _db.Games.AsNoTracking().OrderBy(g => g.DisplayOrder).ToListAsync(ct);

        [HttpGet("")]
        public async Task<IActionResult> Index(CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            ViewData["Title"] = "Yönetim: Turnuvalar";
            var list = await _db.ArenaTournaments.AsNoTracking().Include(t => t.Game)
                .OrderBy(t => t.Status == ArenaTournamentStatus.Finished || t.Status == ArenaTournamentStatus.Cancelled ? 1 : 0)
                .ThenByDescending(t => t.StartsAt).Take(200).ToListAsync(ct);
            var counts = await _db.ArenaEntries.Where(e => e.Status == ArenaEntryStatus.Registered)
                .GroupBy(e => e.TournamentId).Select(g => new { g.Key, C = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.C, ct);
            var disputes = await _db.ArenaMatches.Where(m => m.Status == ArenaMatchStatus.Disputed)
                .GroupBy(m => m.TournamentId).Select(g => new { g.Key, C = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.C, ct);
            return View("~/Views/ArenaAdmin/Index.cshtml", new ArenaAdminListViewModel
            {
                Tournaments = list, TeamCounts = counts, Disputes = disputes,
                DiscordWebhook = _discord.HasGlobalWebhook,
                DiscordInvite = ESPORTSNews.Services.Discord.DiscordService.Invite(_discordOptions.Value) != null
            });
        }

        /// <summary>Discord webhook'una deneme duyurusu gönderir (genel webhook ya da turnuvaya özel olan).</summary>
        [HttpPost("DiscordDene")]
        [HttpPost("{id:int}/DiscordDene")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DiscordTest(int? id, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            string? hook = null;
            if (id != null)
            {
                hook = await _db.ArenaTournaments.Where(t => t.Id == id).Select(t => t.DiscordWebhookUrl).FirstOrDefaultAsync(ct);
                if (string.IsNullOrWhiteSpace(hook)) hook = null;
            }
            string? err = null, ok = null;
            if (hook == null && !_discord.HasGlobalWebhook) err = "Discord webhook'u ayarlı değil (appsettings.Local.json > Discord:WebhookUrl ya da turnuvaya özel webhook).";
            else
            {
                var r = await _discord.SendTestAsync(hook, ct);
                if (r == ESPORTSNews.Services.Discord.DiscordService.SendResult.Sent) ok = "Deneme duyurusu Discord'a gönderildi.";
                else err = r == ESPORTSNews.Services.Discord.DiscordService.SendResult.Retry
                    ? "Discord'a şu an ulaşılamadı, biraz sonra yeniden deneyin."
                    : "Discord webhook isteği reddetti. Webhook adresini kontrol edin.";
            }
            if (id != null) return Back(id.Value, err, ok, "#discord");
            if (err != null) TempData["ArenaError"] = err; else TempData["ArenaMessage"] = ok;
            return Redirect($"{Request.PathBase}/Admin/Turnuvalar");
        }

        [HttpGet("Yeni")]
        public async Task<IActionResult> New(CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            ViewData["Title"] = "Yönetim: Yeni turnuva";
            var start = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TournamentService.Tz).Date.AddDays(7).AddHours(20);
            return View("~/Views/ArenaAdmin/Edit.cshtml", new ArenaAdminEditViewModel
            {
                Games = await GamesAsync(ct),
                Form = new ArenaTournamentForm { StartsAtLocal = start, RegistrationClosesAtLocal = start.AddHours(-1) }
            });
        }

        [HttpPost("Yeni")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(4 * 1024 * 1024)]
        public async Task<IActionResult> Create(ArenaTournamentForm form, IFormFile? prizeImage, CancellationToken ct)
        {
            var (deny, user) = await StaffAsync(ct);
            if (deny != null) return deny;
            var (err, t) = await _tournaments.SaveAsync(null, form, prizeImage, user!.Id, ct);
            if (err != null)
            {
                ViewData["Title"] = "Yönetim: Yeni turnuva";
                return View("~/Views/ArenaAdmin/Edit.cshtml", new ArenaAdminEditViewModel { Games = await GamesAsync(ct), Form = form, Error = err });
            }
            return Back(t!.Id, null, "Turnuva taslak olarak oluşturuldu. Hazır olunca kaydı aç.");
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Manage(int id, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            var t = await _tournaments.LoadAsync(id, ct);
            if (t == null) return NotFound();
            ViewData["Title"] = "Yönetim: " + t.Title;
            return View("~/Views/ArenaAdmin/Manage.cshtml", new ArenaAdminEditViewModel
            {
                DiscordWebhook = _discord.HasGlobalWebhook,
                Tournament = t,
                Games = await GamesAsync(ct),
                Shape = TournamentService.Shape(t, t.Matches),
                Form = FormOf(t),
                BrGames = await _db.ArenaBrGames.AsNoTracking().Include(g => g.Results).Where(g => g.TournamentId == t.Id).OrderBy(g => g.No).ToListAsync(ct)
            });
        }

        private static ArenaTournamentForm FormOf(ArenaTournament t) => new()
        {
            GameId = t.GameId, Title = t.Title, Rules = t.Rules, Kind = t.Kind, HasPrize = t.HasPrize, PrizeText = t.PrizeText,
            MaxTeams = t.MaxTeams, TeamSize = t.TeamSize, MaxSubstitutes = t.MaxSubstitutes, BestOf = t.BestOf,
            SemiFinalBestOf = t.SemiFinalBestOf, FinalBestOf = t.FinalBestOf, Region = t.Region,
            CheckInMinutes = t.CheckInMinutes, MapVeto = t.MapVeto, MapPool = t.MapPool, VetoTurnSeconds = t.VetoTurnSeconds,
            PointsEnabled = t.PointsEnabled, PointsPerWin = t.PointsPerWin, ChampionPoints = t.ChampionPoints,
            PredictionsEnabled = t.PredictionsEnabled, PredictionPoints = t.PredictionPoints, PredictionMultiplier = t.PredictionMultiplier,
            Format = t.Format, GrandFinalReset = t.GrandFinalReset,
            GroupCount = t.GroupCount, AdvancePerGroup = t.AdvancePerGroup, PlayoffFormat = t.PlayoffFormat,
            ScoreMode = t.ScoreMode, TwoLegs = t.TwoLegs, SideChoice = t.SideChoice, FearlessDraft = t.FearlessDraft,
            BrGames = t.BrGames, KillPoints = t.KillPoints, PlacementPoints = t.PlacementPoints, BrMap = t.BrMap,
            DiscordAnnounce = t.DiscordAnnounce, DiscordWebhookUrl = t.DiscordWebhookUrl,
            StartsAtLocal = TimeZoneInfo.ConvertTimeFromUtc(t.StartsAt, TournamentService.Tz),
            RegistrationClosesAtLocal = t.RegistrationClosesAt == null ? null : TimeZoneInfo.ConvertTimeFromUtc(t.RegistrationClosesAt.Value, TournamentService.Tz)
        };

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(4 * 1024 * 1024)]
        public async Task<IActionResult> Save(int id, ArenaTournamentForm form, IFormFile? prizeImage, CancellationToken ct)
        {
            var (deny, user) = await StaffAsync(ct);
            if (deny != null) return deny;
            if (!await _db.ArenaTournaments.AnyAsync(t => t.Id == id, ct)) return NotFound();
            var (err, _) = await _tournaments.SaveAsync(id, form, prizeImage, user!.Id, ct);
            return Back(id, err, "Turnuva kaydedildi.", err != null ? "#duzenle" : null);
        }

        [HttpPost("{id:int}/Durum")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Status(int id, string action, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            var err = await _tournaments.SetStatusAsync(id, action, ct);
            if (err == null) await _tournaments.NotifyChangedAsync(id, null, ct);
            return Back(id, err, action switch { "open" => "Kayıt açıldı; turnuva artık herkese görünüyor.", "close" => "Kayıt kapatıldı.", "draft" => "Turnuva taslağa alındı.", _ => "Turnuva iptal edildi." });
        }

        [HttpPost("{id:int}/Davet")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Invite(int id, string squad, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            var err = await _tournaments.InviteSquadAsync(id, squad, ct);
            if (err == null) await _tournaments.NotifyChangedAsync(id, null, ct);
            return Back(id, err, "Takım davet edildi; kaptan kadroyu seçince kayıt tamamlanır.", "#takimlar");
        }

        [HttpPost("{id:int}/Baslat")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Start(int id, string seeding, CancellationToken ct)
        {
            var (deny, user) = await StaffAsync(ct);
            if (deny != null) return deny;
            var err = await _tournaments.StartAsync(id, seeding == "order" ? "order" : "random", user!.Id, ct);
            if (err == null) await _tournaments.NotifyChangedAsync(id, null, ct);
            return Back(id, err, "Turnuva başladı; ağaç oluşturuldu ve oyunculara bildirim gitti.", "#agac");
        }

        [HttpPost("{id:int}/Diskalifiye")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Disqualify(int id, int entryId, CancellationToken ct)
        {
            var (deny, user) = await StaffAsync(ct);
            if (deny != null) return deny;
            var err = await _tournaments.DisqualifyAsync(entryId, user!.Id, ct);
            if (err == null) await _tournaments.NotifyChangedAsync(id, null, ct);
            return Back(id, err, "Takım diskalifiye edildi.", "#takimlar");
        }

        // ---------- Battle royale (Faz 10e-3c) ----------

        [HttpPost("{id:int}/Oyun/{gameId:int}/Lobi")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BrLobby(int id, int gameId, string? lobby, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            var err = await _tournaments.BrSetLobbyAsync(gameId, lobby, ct);
            return Back(id, err, "Lobi bilgisi kaydedildi.", $"#oyun-{gameId}");
        }

        [HttpPost("{id:int}/Oyun/{gameId:int}/Onay")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BrReview(int id, int gameId, int resultId, bool approve, int? placement, int? kills, string? note, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            var err = await _tournaments.BrReviewAsync(resultId, approve, placement, kills, note, ct);
            return Back(id, err, approve ? "Sonuç onaylandı." : "Sonuç reddedildi; kaptana bildirim gitti.", $"#oyun-{gameId}");
        }

        [HttpPost("{id:int}/Oyun/{gameId:int}/Ekle")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BrAdd(int id, int gameId, int entryId, int placement, int kills, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            var err = await _tournaments.BrAdminAddAsync(gameId, entryId, placement, kills, ct);
            return Back(id, err, "Sonuç eklendi.", $"#oyun-{gameId}");
        }

        [HttpPost("{id:int}/Oyun/{gameId:int}/Kapat")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BrClose(int id, int gameId, CancellationToken ct)
        {
            var (deny, _) = await StaffAsync(ct);
            if (deny != null) return deny;
            var err = await _tournaments.BrCloseGameAsync(gameId, ct);
            return Back(id, err, "Oyun kapatıldı.", "#oyunlar");
        }

        [HttpPost("{id:int}/Karar")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Resolve(int id, int matchId, int score1, int score2, int? leg2Score1, int? leg2Score2, int? pen1, int? pen2,
            bool forfeit, string? note, CancellationToken ct)
        {
            var (deny, user) = await StaffAsync(ct);
            if (deny != null) return deny;
            var err = await _tournaments.ResolveAsync(matchId,
                new ArenaScoreInput { S1 = score1, S2 = score2, Leg2S1 = leg2Score1, Leg2S2 = leg2Score2, Pen1 = pen1, Pen2 = pen2 }, forfeit, note, user!.Id, ct);
            if (err == null) await _tournaments.NotifyChangedAsync(id, matchId, ct);
            return Back(id, err, "Maç sonucu kaydedildi.", $"#mac-{matchId}");
        }
    }
}
