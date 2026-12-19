using ESPORTSNews.Data;
using ESPORTSNews.Models;
using ESPORTSNews.Models.Arena;
using ESPORTSNews.Models.Community;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Services.Esports;
using ESPORTSNews.Services.I18n;
using ESPORTSNews.Services.Live;
using ESPORTSNews.Services.Pickem;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Arena
{
    /// <summary>Yöneticinin turnuva formu.</summary>
    public class ArenaTournamentForm
    {
        public int GameId { get; set; }
        public string? Title { get; set; }
        public string? Rules { get; set; }
        public ArenaTournamentKind Kind { get; set; }
        public bool HasPrize { get; set; }
        public string? PrizeText { get; set; }
        public bool RemovePrizeImage { get; set; }
        public int MaxTeams { get; set; } = 16;
        public int TeamSize { get; set; } = 5;
        public int MaxSubstitutes { get; set; } = 2;
        public int BestOf { get; set; } = 1;
        public int SemiFinalBestOf { get; set; } = 3;
        public int FinalBestOf { get; set; } = 3;
        public string? Region { get; set; }
        /// <summary>Türkiye saatiyle başlangıç.</summary>
        public DateTime StartsAtLocal { get; set; }
        public DateTime? RegistrationClosesAtLocal { get; set; }
        public int CheckInMinutes { get; set; } = 15;
        public bool MapVeto { get; set; }
        public string? MapPool { get; set; }
        public int VetoTurnSeconds { get; set; } = 60;
        public bool PointsEnabled { get; set; }
        public int PointsPerWin { get; set; } = 10;
        public int ChampionPoints { get; set; } = 100;
        public bool PredictionsEnabled { get; set; }
        public int PredictionPoints { get; set; } = 10;
        public int PredictionMultiplier { get; set; } = 2;
        public ArenaFormat Format { get; set; } = ArenaFormat.SingleElimination;
        public bool GrandFinalReset { get; set; } = true;
        public int GroupCount { get; set; } = 2;
        public int AdvancePerGroup { get; set; } = 2;
        public ArenaFormat PlayoffFormat { get; set; } = ArenaFormat.SingleElimination;
        public ArenaScoreMode ScoreMode { get; set; } = ArenaScoreMode.Maps;
        public bool TwoLegs { get; set; }
        public bool SideChoice { get; set; }
        public bool FearlessDraft { get; set; }
        public int BrGames { get; set; } = 3;
        public int KillPoints { get; set; } = 1;
        public string? PlacementPoints { get; set; }
        public string? BrMap { get; set; }
        public bool DiscordAnnounce { get; set; } = true;
        public string? DiscordWebhookUrl { get; set; }
        /// <summary>Faz 11a-2: turnuvanın puan verdiği sezon.</summary>
        public int? SeasonId { get; set; }
    }

    /// <summary>
    /// Topluluk turnuvaları (Faz 10b): yönetici turnuva açar; kaptanlar takımlarını kadro seçerek kaydeder;
    /// tek eleme ağacı oluşturulur; maçlarda iki kaptan skoru bildirir, uyuşmazlıkta yönetici karar verir.
    /// Kullanıcıya dönük hatalar çevrilmiş metin; yönetici hataları Türkçedir (yönetim paneli Türkçe).
    /// </summary>
    public partial class TournamentService
    {
        public static readonly TimeZoneInfo Tz = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        private static readonly int[] AllowedBestOf = { 1, 3, 5 };

        private readonly AppDbContext _db;
        private readonly LiveNotifier _notifier;
        private readonly ArenaUploads _uploads;
        private readonly ILogger<TournamentService> _logger;

        private readonly PickemOptions _pickemOptions;

        public TournamentService(AppDbContext db, LiveNotifier notifier, ArenaUploads uploads, IOptions<PickemOptions> pickemOptions, ILogger<TournamentService> logger)
        {
            _pickemOptions = pickemOptions.Value;
            _db = db;
            _notifier = notifier;
            _uploads = uploads;
            _logger = logger;
        }

        // ---------- Sorgular ----------

        /// <summary>Herkese görünen turnuvalar (taslak hariç).</summary>
        public IQueryable<ArenaTournament> Visible() => _db.ArenaTournaments.Where(t => t.Status != ArenaTournamentStatus.Draft);

        public Task<ArenaTournament?> LoadAsync(int id, CancellationToken ct) =>
            _db.ArenaTournaments.Include(t => t.Game).Include(t => t.CreatedBy)
                .Include(t => t.Entries).ThenInclude(e => e.Players).ThenInclude(p => p.User)
                .Include(t => t.Entries).ThenInclude(e => e.Squad)
                .Include(t => t.Matches).ThenInclude(m => m.Reports)
                .AsSplitQuery().FirstOrDefaultAsync(t => t.Id == id, ct);

        public Task<ArenaMatch?> LoadMatchAsync(int id, CancellationToken ct) =>
            _db.ArenaMatches.Include(m => m.Tournament).ThenInclude(t => t.Game)
                .Include(m => m.Entry1).ThenInclude(e => e!.Players).ThenInclude(p => p.User)
                .Include(m => m.Entry1).ThenInclude(e => e!.Squad)
                .Include(m => m.Entry2).ThenInclude(e => e!.Players).ThenInclude(p => p.User)
                .Include(m => m.Entry2).ThenInclude(e => e!.Squad)
                .Include(m => m.Reports).ThenInclude(r => r.ReportedBy)
                .Include(m => m.Vetoes)
                .AsSplitQuery().FirstOrDefaultAsync(m => m.Id == id, ct);

        public static int RoundCount(int matchCount) => matchCount <= 0 ? 0 : (int)Math.Log2(matchCount + 1);

        /// <summary>Tur adı: Final, Yarı final, Çeyrek final, Son 16 ... (çevrilmiş).</summary>
        public static string RoundName(int round, int totalRounds)
        {
            var left = totalRounds - round;
            return left switch
            {
                0 => L.T("Final"),
                1 => L.T("Yarı final"),
                2 => L.T("Çeyrek final"),
                _ => L.T("Son {0}", 1 << (left + 1))
            };
        }

        public static int WinsNeeded(int bestOf) => bestOf / 2 + 1;

        public static string When(DateTime utc) =>
            TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Tz).ToString("d MMMM yyyy, HH:mm", System.Globalization.CultureInfo.CurrentCulture);

        public static string WhenShort(DateTime utc) =>
            TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Tz).ToString("d MMM, HH:mm", System.Globalization.CultureInfo.CurrentCulture);

        public static string StatusName(ArenaTournamentStatus s) => s switch
        {
            ArenaTournamentStatus.Draft => L.T("Taslak"),
            ArenaTournamentStatus.Registration => L.T("Kayıt açık"),
            ArenaTournamentStatus.RegistrationClosed => L.T("Kayıt kapandı"),
            ArenaTournamentStatus.Running => L.T("Devam ediyor"),
            ArenaTournamentStatus.Finished => L.T("Bitti"),
            _ => L.T("İptal edildi")
        };

        public static string MatchStatusName(ArenaMatchStatus s) => s switch
        {
            ArenaMatchStatus.Waiting => L.T("Rakip bekleniyor"),
            ArenaMatchStatus.Ready => L.T("Oynanacak"),
            ArenaMatchStatus.Reported => L.T("Skor onayı bekleniyor"),
            ArenaMatchStatus.Disputed => L.T("İtiraz: yönetici inceliyor"),
            _ => L.T("Bitti")
        };

        public static bool IsCaptainOf(ArenaEntry? e, int userId) =>
            e != null && (e.Squad?.CaptainId == userId || e.Players.Any(p => p.UserId == userId && p.IsCaptain));

        // ---------- Yönetici: oluşturma ve düzenleme ----------

        private string? Validate(ArenaTournamentForm f)
        {
            f.Title = SquadService.Clean(f.Title);
            if (f.Title.Length < 4 || f.Title.Length > 80) return "Başlık 4-80 karakter olmalı.";
            if (f.Format == ArenaFormat.BattleRoyale)
            {
                // Battle royale: tek lobi, kontenjan 0 (sınırsız) ya da 2-100; takım boyu solo/ikili/üçlü/dörtlü.
                if (f.MaxTeams != 0 && (f.MaxTeams < 2 || f.MaxTeams > 100)) return "Battle royale'de takım sınırı 0 (sınırsız) ya da 2-100 olmalı.";
                if (f.TeamSize < 1 || f.TeamSize > 4) return "Battle royale'de takım boyu 1-4 (solo, ikili, üçlü, dörtlü) olmalı.";
                if (f.BrGames < 1 || f.BrGames > MaxBrGames) return $"Oyun sayısı 1-{MaxBrGames} arasında olmalı.";
                if (f.KillPoints < 0 || f.KillPoints > 10) return "Öldürme puanı 0-10 arasında olmalı.";
                var table = ParsePlacementPoints(f.PlacementPoints);
                if (table.Count == 0 || table.Count > 100 || table.Any(x => x < 0 || x > 100))
                    return "Sıralama puanları virgülle ayrılmış 0-100 arası sayılar olmalı (en fazla 100 sıra).";
                f.PlacementPoints = string.Join(",", table);
                f.BrMap = string.IsNullOrWhiteSpace(f.BrMap) ? null : f.BrMap.Trim();
                if (f.BrMap?.Length > 40) return "Harita adı en fazla 40 karakter olabilir.";
                f.CheckInMinutes = 0; f.MapVeto = false; f.SideChoice = false; f.PredictionsEnabled = false;
                f.ScoreMode = ArenaScoreMode.Maps; f.TwoLegs = false;
            }
            else if (f.MaxTeams < 2 || f.MaxTeams > 64) return "Takım sınırı 2-64 arasında olmalı.";
            f.DiscordWebhookUrl = string.IsNullOrWhiteSpace(f.DiscordWebhookUrl) ? null : f.DiscordWebhookUrl.Trim();
            if (f.DiscordWebhookUrl != null && !ESPORTSNews.Services.Discord.DiscordService.IsWebhookUrl(f.DiscordWebhookUrl))
                return "Discord webhook adresi https://discord.com/api/webhooks/... biçiminde olmalı.";
            if (f.TeamSize < 1 || f.TeamSize > 11) return "Asıl oyuncu sayısı 1-11 arasında olmalı.";
            if (f.MaxSubstitutes < 0 || f.MaxSubstitutes > 5) return "Yedek sayısı 0-5 arasında olmalı.";
            if (!AllowedBestOf.Contains(f.BestOf) || !AllowedBestOf.Contains(f.SemiFinalBestOf) || !AllowedBestOf.Contains(f.FinalBestOf))
                return "Seri uzunluğu 1, 3 ya da 5 olmalı.";
            if (f.Rules?.Length > 8000) return "Kurallar en fazla 8000 karakter olabilir.";
            if (f.PrizeText?.Length > 600) return "Ödül açıklaması en fazla 600 karakter olabilir.";
            if (f.HasPrize && string.IsNullOrWhiteSpace(f.PrizeText)) return "Ödüllü turnuvada ödül açıklaması gerekli.";
            if (f.Region?.Length > 40) return "Bölge en fazla 40 karakter olabilir.";
            if (f.StartsAtLocal == default) return "Başlangıç tarihi gerekli.";
            if (f.RegistrationClosesAtLocal != null && f.RegistrationClosesAtLocal > f.StartsAtLocal)
                return "Kayıt kapanışı başlangıçtan sonra olamaz.";
            if (!AllowedCheckInMinutes.Contains(f.CheckInMinutes)) return "Check-in süresi 0, 5, 10, 15, 20 ya da 30 dakika olmalı.";
            if (f.VetoTurnSeconds < 20 || f.VetoTurnSeconds > 300) return "Veto süresi 20-300 saniye arasında olmalı.";
            var pool = ParsePool(f.MapPool);
            if (pool.Count > 12) return "Harita havuzunda en fazla 12 harita olabilir.";
            if (pool.Any(x => x.Length > 30)) return "Harita adı en fazla 30 karakter olabilir.";
            f.MapPool = pool.Count == 0 ? null : string.Join("\n", pool);
            if (f.PointsPerWin < 0 || f.PointsPerWin > 1000) return "Galibiyet puanı 0-1000 arasında olmalı.";
            if (f.ChampionPoints < 0 || f.ChampionPoints > 10000) return "Şampiyonluk puanı 0-10000 arasında olmalı.";
            if (f.PredictionPoints < 0 || f.PredictionPoints > 500) return "Tahmin ücreti 0-500 arasında olmalı.";
            if (f.PredictionMultiplier < 2 || f.PredictionMultiplier > 5) return "Kazanç katsayısı 2-5 arasında olmalı.";
            if (!Enum.IsDefined(f.Format)) return "Geçersiz turnuva biçimi.";
            if (f.Format == ArenaFormat.GroupStage)
            {
                if (!AllowedGroupCounts.Contains(f.GroupCount)) return "Grup sayısı 1, 2, 3, 4, 6 ya da 8 olmalı.";
                if (f.AdvancePerGroup < 1 || f.AdvancePerGroup > 4) return "Gruptan çıkan takım sayısı 1-4 arasında olmalı.";
                if (f.PlayoffFormat is not (ArenaFormat.SingleElimination or ArenaFormat.DoubleElimination)) return "Playoff tek ya da çift eleme olmalı.";
                if (f.MaxTeams < f.GroupCount * 2) return "Takım sınırı grup sayısının en az iki katı olmalı.";
                if (f.GroupCount * f.AdvancePerGroup < 2) return "Playoff'a en az 2 takım çıkmalı.";
            }
            if (!Enum.IsDefined(f.ScoreMode)) return "Geçersiz skor biçimi.";
            if (f.ScoreMode == ArenaScoreMode.Goals)
            {
                // Gol biçiminde seri ve harita seçimi yok: her eşleşme tek maç (ya da rövanşlı iki maç).
                f.BestOf = f.SemiFinalBestOf = f.FinalBestOf = 1;
                f.MapVeto = false;
            }
            else f.TwoLegs = false;
            if (f.MapVeto) f.SideChoice = false; // harita seçiminde taraf zaten veto içinde seçilir
            if (f.Format == ArenaFormat.DoubleElimination && f.MaxTeams < 3) return "Çift eleme için takım sınırı en az 3 olmalı.";
            if (f.PredictionsEnabled && f.CheckInMinutes == 0 && !f.MapVeto && !f.SideChoice)
                return "Seyirci tahminleri maç başlayınca kapanır; bunun için check-in, harita seçimi ya da taraf seçimi açık olmalı.";
            return null;
        }

        /// <summary>Turnuvadan form (düzenleme sayfası ve sezon finali şablonu).</summary>
        public static ArenaTournamentForm FormOf(ArenaTournament t) => new()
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
            DiscordAnnounce = t.DiscordAnnounce, DiscordWebhookUrl = t.DiscordWebhookUrl, SeasonId = t.SeasonId,
            StartsAtLocal = TimeZoneInfo.ConvertTimeFromUtc(t.StartsAt, Tz),
            RegistrationClosesAtLocal = t.RegistrationClosesAt == null ? null : TimeZoneInfo.ConvertTimeFromUtc(t.RegistrationClosesAt.Value, Tz)
        };

        public static DateTime ToUtc(DateTime local) =>
            TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Tz);

        public async Task<(string? Error, ArenaTournament? T)> SaveAsync(int? id, ArenaTournamentForm f, IFormFile? prizeImage, int adminId, CancellationToken ct)
        {
            var err = Validate(f);
            if (err != null) return (err, null);
            if (!await _db.Games.AnyAsync(g => g.Id == f.GameId, ct)) return ("Bir oyun seç.", null);
            ArenaTournament t;
            if (id == null)
            {
                t = new ArenaTournament { CreatedById = adminId, Status = ArenaTournamentStatus.Draft };
                _db.ArenaTournaments.Add(t);
            }
            else
            {
                t = await _db.ArenaTournaments.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new InvalidOperationException();
                if (t.Status >= ArenaTournamentStatus.Running)
                {
                    // Başlamış turnuvada yalnızca metinler ve ödül değişebilir.
                    if (t.GameId != f.GameId || t.TeamSize != f.TeamSize || t.MaxSubstitutes != f.MaxSubstitutes || t.MaxTeams != f.MaxTeams)
                        return ("Başlamış turnuvada oyun, kadro ve takım sınırı değiştirilemez.", null);
                }
                else if (t.Entries.Count > 0 || await _db.ArenaEntries.AnyAsync(e => e.TournamentId == t.Id, ct))
                {
                    if (t.GameId != f.GameId) return ("Kayıt alan turnuvanın oyunu değiştirilemez.", null);
                }
            }
            if (f.MapVeto && string.IsNullOrEmpty(f.MapPool))
            {
                var slug = await _db.Games.Where(g => g.Id == f.GameId).Select(g => g.Slug).FirstAsync(ct);
                if (DefaultMapPools.TryGetValue(slug, out var def)) f.MapPool = string.Join("\n", def);
                else return ("Harita seçimi için harita havuzunu yaz (satır başına bir harita).", null);
            }
            if (f.MapVeto)
            {
                var n = ParsePool(f.MapPool).Count;
                var maxBo = new[] { f.BestOf, f.SemiFinalBestOf, f.FinalBestOf }.Max();
                if (n < 2 || n < maxBo) return ($"Harita havuzunda en az {Math.Max(2, maxBo)} harita olmalı (en uzun seri Bo{maxBo}).", null);
            }
            if (id != null && t.Status >= ArenaTournamentStatus.Running && (t.MapVeto != f.MapVeto || (t.MapPool ?? "") != (f.MapPool ?? "")))
                return ("Başlamış turnuvada harita seçimi ve havuz değiştirilemez.", null);
            var (upErr, img) = await _uploads.SaveAsync(prizeImage, true, ct);
            if (upErr != null) return (upErr, null);
            if (img != null || f.RemovePrizeImage)
            {
                _uploads.Delete(t.PrizeImage, true);
                t.PrizeImage = img;
            }
            t.GameId = f.GameId;
            t.Title = f.Title!;
            t.Slug = Slug.From(f.Title);
            t.Rules = string.IsNullOrWhiteSpace(f.Rules) ? null : f.Rules.Trim();
            t.Kind = f.Kind;
            t.HasPrize = f.HasPrize;
            t.PrizeText = f.HasPrize ? f.PrizeText?.Trim() : null;
            if (!f.HasPrize) { _uploads.Delete(t.PrizeImage, true); t.PrizeImage = null; }
            t.MaxTeams = f.MaxTeams;
            t.TeamSize = f.TeamSize;
            t.MaxSubstitutes = f.MaxSubstitutes;
            t.BestOf = f.BestOf;
            t.SemiFinalBestOf = f.SemiFinalBestOf;
            t.FinalBestOf = f.FinalBestOf;
            t.Region = string.IsNullOrWhiteSpace(f.Region) ? null : f.Region.Trim();
            t.StartsAt = ToUtc(f.StartsAtLocal);
            t.RegistrationClosesAt = f.RegistrationClosesAtLocal == null ? null : ToUtc(f.RegistrationClosesAtLocal.Value);
            t.CheckInMinutes = f.CheckInMinutes;
            t.MapVeto = f.MapVeto;
            t.MapPool = f.MapPool;
            t.VetoTurnSeconds = f.VetoTurnSeconds;
            if (id != null && t.Status >= ArenaTournamentStatus.Running && t.PointsEnabled != f.PointsEnabled)
                return ("Başlamış turnuvada puanlı/puansız seçimi değiştirilemez.", null);
            t.PointsEnabled = f.PointsEnabled;
            t.PointsPerWin = f.PointsPerWin;
            t.ChampionPoints = f.ChampionPoints;
            t.PredictionsEnabled = f.PredictionsEnabled;
            t.PredictionPoints = f.PredictionPoints;
            t.PredictionMultiplier = f.PredictionMultiplier;
            if (id != null && t.Status >= ArenaTournamentStatus.Running && (t.Format != f.Format || t.GrandFinalReset != f.GrandFinalReset
                    || t.GroupCount != f.GroupCount || t.AdvancePerGroup != f.AdvancePerGroup || t.PlayoffFormat != f.PlayoffFormat))
                return ("Başlamış turnuvada biçim değiştirilemez.", null);
            if (id != null && t.Status >= ArenaTournamentStatus.Running && (t.ScoreMode != f.ScoreMode || t.TwoLegs != f.TwoLegs))
                return ("Başlamış turnuvada skor biçimi değiştirilemez.", null);
            if (id != null && t.Status >= ArenaTournamentStatus.Running && t.SideChoice != f.SideChoice)
                return ("Başlamış turnuvada taraf seçimi değiştirilemez.", null);
            if (id != null && t.Status >= ArenaTournamentStatus.Running && t.BrGames != f.BrGames && f.Format == ArenaFormat.BattleRoyale)
                return ("Başlamış turnuvada oyun sayısı değiştirilemez.", null);
            t.BrGames = f.BrGames;
            t.KillPoints = f.KillPoints;
            t.PlacementPoints = f.Format == ArenaFormat.BattleRoyale ? f.PlacementPoints : null;
            t.BrMap = f.Format == ArenaFormat.BattleRoyale ? f.BrMap : null;
            t.DiscordAnnounce = f.DiscordAnnounce;
            t.DiscordWebhookUrl = f.DiscordWebhookUrl;
            t.SideChoice = f.SideChoice;
            t.FearlessDraft = f.FearlessDraft;
            t.ScoreMode = f.ScoreMode;
            t.TwoLegs = f.TwoLegs;
            t.Format = f.Format;
            var dblPlayoff = f.Format == ArenaFormat.DoubleElimination || (f.Format == ArenaFormat.GroupStage && f.PlayoffFormat == ArenaFormat.DoubleElimination);
            t.GrandFinalReset = dblPlayoff && f.GrandFinalReset;
            t.GroupCount = f.Format == ArenaFormat.GroupStage ? f.GroupCount : 2;
            t.AdvancePerGroup = f.Format == ArenaFormat.GroupStage ? f.AdvancePerGroup : 2;
            t.PlayoffFormat = f.Format == ArenaFormat.GroupStage ? f.PlayoffFormat : ArenaFormat.SingleElimination;
            if (f.SeasonId != null)
            {
                var season = await _db.ArenaSeasons.AsNoTracking().FirstOrDefaultAsync(x => x.Id == f.SeasonId, ct);
                if (season == null) return ("Sezon bulunamadı.", null);
                if (season.GameId != t.GameId) return ("Sezon ve turnuva aynı oyunun olmalı.", null);
                if (t.StartsAt < season.StartsAt || t.StartsAt >= season.EndsAt)
                    return ($"Turnuva sezon tarihleri içinde başlamalı ({WhenShort(season.StartsAt)} - {WhenShort(season.EndsAt)}).", null);
                if (id != null && await _db.ArenaSeasons.AnyAsync(x => x.FinalTournamentId == id, ct))
                    return ("Sezon finali bir sezona puan veremez.", null);
            }
            t.SeasonId = f.SeasonId;
            await _db.SaveChangesAsync(ct);
            if (id != null) await ChangedAsync(t.Id, null);
            return (null, t);
        }

        /// <summary>Durum değişikliği: open (kayıt aç), close (kayıt kapat), draft (taslağa al), cancel (iptal).</summary>
        public async Task<string?> SetStatusAsync(int id, string action, CancellationToken ct)
        {
            var t = await _db.ArenaTournaments.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (t == null) return "Turnuva bulunamadı.";
            switch (action)
            {
                case "open" when t.Status is ArenaTournamentStatus.Draft or ArenaTournamentStatus.RegistrationClosed:
                    t.Status = ArenaTournamentStatus.Registration; break;
                case "close" when t.Status == ArenaTournamentStatus.Registration:
                    t.Status = ArenaTournamentStatus.RegistrationClosed; break;
                case "draft" when t.Status is ArenaTournamentStatus.Registration or ArenaTournamentStatus.RegistrationClosed:
                    t.Status = ArenaTournamentStatus.Draft; break;
                case "cancel" when t.Status != ArenaTournamentStatus.Finished:
                    t.Status = ArenaTournamentStatus.Cancelled;
                    await RefundOpenPredictionsAsync(t, ct);
                    await NotifyPlayersAsync(t.Id, null, ArenaTournamentKindKey.Cancelled, t, ct);
                    break;
                default:
                    return "Bu durumda bu işlem yapılamaz.";
            }
            await _db.SaveChangesAsync(ct);
            return null;
        }

        // ---------- Kayıt ----------

        /// <summary>Kayıt açık mı (durum ve kapanış zamanı)?</summary>
        public static bool RegistrationOpen(ArenaTournament t) =>
            t.Status == ArenaTournamentStatus.Registration
            && (t.RegistrationClosesAt == null || t.RegistrationClosesAt > DateTime.UtcNow);

        /// <summary>
        /// Kaptan takımını kaydeder ya da kadroyu günceller. playerIds: oynayacak üyeler (kaptan dahil);
        /// substituteIds: bunlardan yedek olanlar. Asıl sayısı turnuvanın takım boyutuna eşit olmalı.
        /// </summary>
        public async Task<(string? Error, ArenaEntry? Entry)> RegisterAsync(int tournamentId, int squadId, int userId,
            int[] playerIds, int[] substituteIds, CancellationToken ct)
        {
            var t = await _db.ArenaTournaments.FirstOrDefaultAsync(x => x.Id == tournamentId, ct);
            if (t == null || t.Status == ArenaTournamentStatus.Draft) return (L.T("Turnuva bulunamadı."), null);
            var squad = await _db.Squads.Include(s => s.Members).ThenInclude(m => m.User)
                .FirstOrDefaultAsync(s => s.Id == squadId && s.DisbandedAt == null, ct);
            if (squad == null) return (L.T("Takım bulunamadı."), null);
            if (squad.CaptainId != userId) return (L.T("Takımı turnuvaya yalnızca kaptan kaydedebilir."), null);
            if (squad.GameId != t.GameId) return (L.T("Bu takım bu turnuvanın oyununda değil."), null);

            var entry = await _db.ArenaEntries.Include(e => e.Players)
                .FirstOrDefaultAsync(e => e.TournamentId == t.Id && e.SquadId == squad.Id, ct);
            var updating = entry != null && entry.Status is ArenaEntryStatus.Registered or ArenaEntryStatus.Waitlist;
            if (!RegistrationOpen(t) && !(updating && t.Status == ArenaTournamentStatus.RegistrationClosed))
                return (L.T("Bu turnuvanın kaydı açık değil."), null);
            if (entry?.Status == ArenaEntryStatus.Disqualified) return (L.T("Bu takım turnuvadan çıkarıldı."), null);
            if (t.Kind == ArenaTournamentKind.InviteOnly && entry == null)
                return (L.T("Bu turnuvaya yalnızca davet edilen takımlar katılabilir."), null);

            var chosen = playerIds.Distinct().ToHashSet();
            chosen.Add(userId); // kaptan her zaman kadroda
            var subs = substituteIds.Where(chosen.Contains).ToHashSet();
            subs.Remove(userId);
            var members = squad.Members.Where(m => chosen.Contains(m.UserId)).ToList();
            if (members.Count != chosen.Count) return (L.T("Kadroda takımda olmayan bir oyuncu var."), null);
            var starters = members.Count - subs.Count;
            if (starters != t.TeamSize)
                return (L.T("Bu turnuvada {0} asıl oyuncu seçmelisin (şu an {1}).", t.TeamSize, starters), null);
            if (subs.Count > t.MaxSubstitutes)
                return (L.T("En fazla {0} yedek seçebilirsin.", t.MaxSubstitutes), null);
            var noIgn = members.FirstOrDefault(m => string.IsNullOrWhiteSpace(m.InGameName));
            if (noIgn != null) return (L.T("{0} için oyun içi ad eksik.", noIgn.User.Username), null);

            var myEntryId = entry?.Id ?? 0;
            var clash = await _db.ArenaEntryPlayers.Include(p => p.User).Include(p => p.Entry)
                .Where(p => p.TournamentId == t.Id && chosen.Contains(p.UserId) && p.EntryId != myEntryId
                            && p.Entry.Status != ArenaEntryStatus.Withdrawn)
                .FirstOrDefaultAsync(ct);
            if (clash != null)
                return (L.T("{0} bu turnuvada başka bir takımda ({1}) kayıtlı.", clash.User.Username, clash.Entry.Name), null);

            var wasInvited = entry?.Status == ArenaEntryStatus.Invited;
            var isNew = entry == null || entry.Status is ArenaEntryStatus.Withdrawn or ArenaEntryStatus.Invited;
            if (entry == null)
            {
                entry = new ArenaEntry { TournamentId = t.Id, SquadId = squad.Id };
                _db.ArenaEntries.Add(entry);
            }
            if (isNew)
            {
                if (t.Status != ArenaTournamentStatus.Registration) return (L.T("Bu turnuvanın kaydı açık değil."), null);
                var registered = await _db.ArenaEntries.CountAsync(e => e.TournamentId == t.Id && e.Status == ArenaEntryStatus.Registered, ct);
                entry.Status = wasInvited || t.MaxTeams == 0 || registered < t.MaxTeams ? ArenaEntryStatus.Registered : ArenaEntryStatus.Waitlist;
                entry.CreatedAt = DateTime.UtcNow;
            }
            entry.Name = squad.Name;
            entry.Tag = squad.Tag;
            entry.RegisteredById = userId;
            entry.UpdatedAt = DateTime.UtcNow;
            _db.ArenaEntryPlayers.RemoveRange(entry.Players);
            entry.Players = members.Select(m => new ArenaEntryPlayer
            {
                TournamentId = t.Id,
                UserId = m.UserId,
                InGameName = m.InGameName,
                IsSubstitute = subs.Contains(m.UserId),
                IsCaptain = m.UserId == userId
            }).ToList();
            await _db.SaveChangesAsync(ct);

            if (isNew)
            {
                foreach (var m in members.Where(m => m.UserId != userId))
                    await NotifyAsync(m.User, NotificationType.ArenaTournament,
                        entry.Status == ArenaEntryStatus.Waitlist
                            ? L.Key("{0} takımı {1} turnuvasının yedek listesine alındı.")
                            : L.Key("{0} takımı {1} turnuvasına kaydoldu; kadrodasın."),
                        TournamentUrl(t), ct, squad.Name, t.Title);
            }
            return (null, entry);
        }

        /// <summary>Kaptan takımını turnuvadan çeker (yalnızca turnuva başlamadan). Yedek listesindeki ilk takım kayda alınır.</summary>
        public async Task<string?> WithdrawAsync(int tournamentId, int squadId, int userId, CancellationToken ct)
        {
            var t = await _db.ArenaTournaments.FirstOrDefaultAsync(x => x.Id == tournamentId, ct);
            var entry = await _db.ArenaEntries.Include(e => e.Squad).Include(e => e.Players)
                .FirstOrDefaultAsync(e => e.TournamentId == tournamentId && e.SquadId == squadId, ct);
            if (t == null || entry == null) return L.T("Kayıt bulunamadı.");
            if (entry.Squad.CaptainId != userId) return L.T("Takımı turnuvadan yalnızca kaptan çekebilir.");
            if (t.Status >= ArenaTournamentStatus.Running) return L.T("Turnuva başladıktan sonra çekilme yapılamaz; bir yöneticiye yaz.");
            if (entry.Status is ArenaEntryStatus.Withdrawn or ArenaEntryStatus.Disqualified) return null;
            var wasRegistered = entry.Status == ArenaEntryStatus.Registered;
            entry.Status = ArenaEntryStatus.Withdrawn;
            entry.UpdatedAt = DateTime.UtcNow;
            _db.ArenaEntryPlayers.RemoveRange(entry.Players);
            await _db.SaveChangesAsync(ct);
            if (wasRegistered) await PromoteWaitlistAsync(t, ct);
            return null;
        }

        private async Task PromoteWaitlistAsync(ArenaTournament t, CancellationToken ct)
        {
            var registered = await _db.ArenaEntries.CountAsync(e => e.TournamentId == t.Id && e.Status == ArenaEntryStatus.Registered, ct);
            if (t.MaxTeams > 0 && registered >= t.MaxTeams) return;
            var next = await _db.ArenaEntries.Include(e => e.Squad).ThenInclude(s => s.Captain)
                .Where(e => e.TournamentId == t.Id && e.Status == ArenaEntryStatus.Waitlist)
                .OrderBy(e => e.CreatedAt).FirstOrDefaultAsync(ct);
            if (next == null) return;
            next.Status = ArenaEntryStatus.Registered;
            next.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            await NotifyAsync(next.Squad.Captain, NotificationType.ArenaTournament,
                L.Key("Yer açıldı: {0} takımı {1} turnuvasına kayda alındı."), TournamentUrl(t), ct, next.Name, t.Title);
        }

        // ---------- Yönetici: davet, diskalifiye ----------

        /// <summary>Davetli turnuvaya takım davet eder (takım adı ya da kimliği).</summary>
        public async Task<string?> InviteSquadAsync(int tournamentId, string? squadName, CancellationToken ct)
        {
            var t = await _db.ArenaTournaments.FirstOrDefaultAsync(x => x.Id == tournamentId, ct);
            if (t == null) return "Turnuva bulunamadı.";
            if (t.Status >= ArenaTournamentStatus.Running) return "Başlamış turnuvaya takım davet edilemez.";
            var name = SquadService.Clean(squadName);
            var squad = await _db.Squads.Include(s => s.Captain)
                .FirstOrDefaultAsync(s => s.DisbandedAt == null && !s.IsSolo && s.GameId == t.GameId && (s.Name == name || s.Tag == name.ToUpper()), ct);
            if (squad == null && IsSoloTournament(t)) squad = await SoloSquadForInviteAsync(t, name, ct);
            if (squad == null) return IsSoloTournament(t) ? "Bu oyunda bu ad ya da etiketle bir takım ya da bu kullanıcı adıyla bir üye bulunamadı." : "Bu oyunda bu ad ya da etiketle bir takım bulunamadı.";
            return await InviteAsync(t, squad, ct);
        }

        /// <summary>Takımı davetli turnuvaya çağırır ve kaptana bildirir (sezon finali de bunu kullanır).</summary>
        public async Task<string?> InviteAsync(ArenaTournament t, Squad squad, CancellationToken ct)
        {
            if (squad.Captain == null) await _db.Entry(squad).Reference(s => s.Captain).LoadAsync(ct);
            var entry = await _db.ArenaEntries.FirstOrDefaultAsync(e => e.TournamentId == t.Id && e.SquadId == squad.Id, ct);
            if (entry != null && entry.Status is ArenaEntryStatus.Registered or ArenaEntryStatus.Invited)
                return "Bu takım zaten davetli ya da kayıtlı.";
            if (entry == null) { entry = new ArenaEntry { TournamentId = t.Id, SquadId = squad.Id }; _db.ArenaEntries.Add(entry); }
            entry.Status = ArenaEntryStatus.Invited;
            entry.Name = squad.Name;
            entry.Tag = squad.Tag;
            entry.CreatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            await NotifyAsync(squad.Captain, NotificationType.ArenaTournament,
                L.Key("{0} takımın {1} turnuvasına davet edildi. Kadronu seçip kaydı tamamla."), TournamentUrl(t), ct, squad.Name, t.Title);
            return null;
        }

        /// <summary>Kaydı diskalifiye eder. Turnuva sürüyorsa takımın oynanmamış maçı hükmen rakibe verilir.</summary>
        public async Task<string?> DisqualifyAsync(int entryId, int adminId, CancellationToken ct)
        {
            var entry = await _db.ArenaEntries.Include(e => e.Tournament).FirstOrDefaultAsync(e => e.Id == entryId, ct);
            if (entry == null) return "Kayıt bulunamadı.";
            var wasRegistered = entry.Status == ArenaEntryStatus.Registered;
            entry.Status = ArenaEntryStatus.Disqualified;
            entry.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            var t = entry.Tournament;
            if (t.Status == ArenaTournamentStatus.Running)
            {
                var open = await _db.ArenaMatches.Where(m => m.TournamentId == t.Id && m.Status != ArenaMatchStatus.Completed
                        && (m.Entry1Id == entryId || m.Entry2Id == entryId)).ToListAsync(ct);
                foreach (var m in open) await TryForfeitAsync(m, adminId, ct);
            }
            else if (wasRegistered && t.Status < ArenaTournamentStatus.Running) await PromoteWaitlistAsync(t, ct);
            return null;
        }

        // ---------- Ağaç ----------

        /// <summary>Standart tohum dizilişi: 8 için 1,8,4,5,2,7,3,6 (üst tohumlar ilk turda boş geçer).</summary>
        public static int[] SeedOrder(int size)
        {
            var order = new List<int> { 1, 2 };
            while (order.Count < size)
            {
                var n = order.Count * 2;
                order = order.SelectMany(s => new[] { s, n + 1 - s }).ToList();
            }
            return order.Take(size).ToArray();
        }

        /// <summary>Kayıtlı takımlarla tek eleme ağacını oluşturur ve turnuvayı başlatır. seeding: random | order.</summary>
        public async Task<string?> StartAsync(int tournamentId, string seeding, int adminId, CancellationToken ct)
        {
            var t = await _db.ArenaTournaments.Include(x => x.Entries).Include(x => x.Matches)
                .FirstOrDefaultAsync(x => x.Id == tournamentId, ct);
            if (t == null) return "Turnuva bulunamadı.";
            if (t.Status is not (ArenaTournamentStatus.Registration or ArenaTournamentStatus.RegistrationClosed))
                return "Turnuva yalnızca kayıt aşamasındayken başlatılabilir.";
            if (t.Matches.Count > 0) return "Bu turnuvanın ağacı zaten oluşturulmuş.";
            var entries = t.Entries.Where(e => e.Status == ArenaEntryStatus.Registered).OrderBy(e => e.CreatedAt).ToList();
            if (entries.Count < 2) return "Başlatmak için en az 2 kayıtlı takım gerekir.";

            if (seeding == "random")
            {
                var rnd = Random.Shared;
                entries = entries.OrderBy(_ => rnd.Next()).ToList();
            }
            for (var i = 0; i < entries.Count; i++) entries[i].Seed = i + 1;
            // Davet bekleyen ve yedekteki takımlar oynamaz.
            foreach (var e in t.Entries.Where(e => e.Status is ArenaEntryStatus.Invited or ArenaEntryStatus.Waitlist))
                e.Status = ArenaEntryStatus.Withdrawn;

            if (t.Format == ArenaFormat.DoubleElimination && entries.Count < 3) return "Çift eleme için en az 3 kayıtlı takım gerekir.";
            if (t.Format == ArenaFormat.BattleRoyale)
            {
                await StartBattleRoyaleAsync(t, ct);
                await NotifyPlayersAsync(t.Id, null, ArenaTournamentKindKey.Started, t, ct);
                return null;
            }
            if (t.Format == ArenaFormat.GroupStage)
            {
                var gErr = await BuildGroupsAsync(t, entries, ct);
                if (gErr != null) return gErr;
                t.Status = ArenaTournamentStatus.Running;
                t.StartedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(ct);
                await NotifyPlayersAsync(t.Id, null, ArenaTournamentKindKey.Started, t, ct);
                return null;
            }
            var size = 2;
            while (size < entries.Count) size *= 2;
            if (t.Format == ArenaFormat.DoubleElimination) size = Math.Max(size, 4);
            var bySeed = entries.ToDictionary(e => e.Seed!.Value);
            t.Status = ArenaTournamentStatus.Running;
            t.StartedAt = DateTime.UtcNow;
            var matches = await BuildBracketAsync(t, size, bySeed, t.Format == ArenaFormat.DoubleElimination, ct);

            // Boş geçişler (bay) ve hazır maçlar.
            await StartFirstRoundAsync(matches, ct);
            await NotifyPlayersAsync(t.Id, null, ArenaTournamentKindKey.Started, t, ct);
            return null;
        }

        private async Task MarkReadyAsync(ArenaMatch m, CancellationToken ct)
        {
            m.Status = ArenaMatchStatus.Ready;
            m.ReadyAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            // Rakibi diskalifiye edildiyse hükmen geçer.
            if (await TryForfeitAsync(m, null, ct)) return;
            var t = await _db.ArenaTournaments.FirstAsync(x => x.Id == m.TournamentId, ct);
            var e1 = await _db.ArenaEntries.FirstAsync(e => e.Id == m.Entry1Id, ct);
            var e2 = await _db.ArenaEntries.FirstAsync(e => e.Id == m.Entry2Id, ct);
            await BeginMatchAsync(m, t, e1, e2, ct);
            await ChangedAsync(m.TournamentId, m.Id);
        }

        /// <summary>Maçtaki bir takım diskalifiye/çekilmiş ise maçı hükmen diğerine verir.</summary>
        private async Task<bool> TryForfeitAsync(ArenaMatch m, int? adminId, CancellationToken ct)
        {
            if (m.Status == ArenaMatchStatus.Completed) return false;
            var ids = new[] { m.Entry1Id, m.Entry2Id }.Where(x => x != null).Select(x => x!.Value).ToList();
            var dq = await _db.ArenaEntries.Where(e => ids.Contains(e.Id) && (e.Status == ArenaEntryStatus.Disqualified || e.Status == ArenaEntryStatus.Withdrawn))
                .Select(e => e.Id).ToListAsync(ct);
            if (dq.Count == 0) return false;
            if (m.Entry1Id == null || m.Entry2Id == null) return false; // rakip henüz belli değil; gelince karar verilir
            int? winner = dq.Contains(m.Entry1Id.Value) ? (dq.Contains(m.Entry2Id.Value) ? null : m.Entry2Id) : m.Entry1Id;
            m.ResolvedById = adminId;
            m.AdminNote ??= "Hükmen: rakip turnuvadan çıkarıldı.";
            var need = ForfeitScore(await _db.ArenaTournaments.AsNoTracking().FirstAsync(x => x.Id == m.TournamentId, ct), m);
            await CompleteAsync(m, winner, winner == m.Entry1Id ? need : 0, winner == m.Entry2Id ? need : 0, forfeit: true, ct);
            return true;
        }

        /// <summary>Maçı bitirir ve kazananı bir sonraki tura taşır; final ise turnuvayı bitirir.</summary>
        private async Task CompleteAsync(ArenaMatch m, int? winnerId, int? s1, int? s2, bool forfeit, CancellationToken ct)
        {
            m.Status = ArenaMatchStatus.Completed;
            m.WinnerEntryId = winnerId;
            m.Score1 = s1;
            m.Score2 = s2;
            m.IsForfeit = forfeit;
            if (forfeit) ApplyScore(m, null);
            m.CompletedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            await SettlePointsAsync(m, ct);

            var t = await _db.ArenaTournaments.FirstAsync(x => x.Id == m.TournamentId, ct);
            if (m.Bracket == ArenaBracket.Group)
            {
                await AfterGroupMatchAsync(m, t, ct);
                return;
            }
            // Çift eleme: alt ağaçtan gelen takım büyük finali kazanırsa ağaç sıfırlanır, bir maç daha oynanır.
            if (m.Bracket == ArenaBracket.GrandFinal && m.Round == 1 && t.GrandFinalReset && !forfeit && !m.IsBye
                && winnerId != null && winnerId == m.Entry2Id)
            {
                var reset = new ArenaMatch
                {
                    TournamentId = t.Id, Bracket = ArenaBracket.GrandFinal, Round = 2, Position = 0, BestOf = t.FinalBestOf,
                    Status = ArenaMatchStatus.Waiting, Entry1Id = m.Entry1Id, Entry2Id = m.Entry2Id
                };
                _db.ArenaMatches.Add(reset);
                await _db.SaveChangesAsync(ct);
                await MarkReadyAsync(reset, ct);
                return;
            }
            if (m.WinnerToMatchId == null)
            {
                t.Status = ArenaTournamentStatus.Finished;
                t.FinishedAt = DateTime.UtcNow;
                t.ChampionEntryId = winnerId;
                await _db.SaveChangesAsync(ct);
                if (winnerId != null) await AwardChampionAsync(t, winnerId.Value, ct);
                if (winnerId != null) await NotifyPlayersAsync(t.Id, winnerId, ArenaTournamentKindKey.Champion, t, ct);
                return;
            }

            // Kaybeden (çift elemede) alt ağaca düşer; turnuvadan çıkarılmış takım düşmez.
            int? loserId = null;
            if (m.LoserToMatchId != null && winnerId != null && !m.IsBye)
            {
                loserId = winnerId == m.Entry1Id ? m.Entry2Id : m.Entry1Id;
                if (loserId != null && await _db.ArenaEntries.AnyAsync(e => e.Id == loserId
                        && (e.Status == ArenaEntryStatus.Disqualified || e.Status == ArenaEntryStatus.Withdrawn), ct))
                    loserId = null;
            }
            var targets = new List<ArenaMatch>();
            var wt = await _db.ArenaMatches.FirstAsync(x => x.Id == m.WinnerToMatchId, ct);
            Place(wt, m.WinnerToSlot, winnerId);
            targets.Add(wt);
            if (m.LoserToMatchId != null)
            {
                var lt = await _db.ArenaMatches.FirstAsync(x => x.Id == m.LoserToMatchId, ct);
                Place(lt, m.LoserToSlot, loserId);
                targets.Add(lt);
            }
            await _db.SaveChangesAsync(ct);
            foreach (var x in targets) await AdvanceAsync(x, ct);
        }

        // ---------- Maç: lobi, skor bildirimi, itiraz ----------

        public async Task<string?> SetLobbyAsync(int matchId, int userId, string? lobby, CancellationToken ct)
        {
            var m = await LoadMatchAsync(matchId, ct);
            if (m == null) return L.T("Maç bulunamadı.");
            if (!IsCaptainOf(m.Entry1, userId)) return L.T("Lobi bilgisini yalnızca ev sahibi takımın kaptanı girebilir.");
            if (m.Status == ArenaMatchStatus.Completed) return L.T("Maç bitti.");
            lobby = lobby?.Trim();
            if (lobby?.Length > 200) return L.T("Lobi bilgisi en fazla 200 karakter olabilir.");
            m.LobbyInfo = string.IsNullOrEmpty(lobby) ? null : lobby;
            await _db.SaveChangesAsync(ct);
            if (m.LobbyInfo != null && m.Entry2 != null)
                foreach (var p in m.Entry2.Players)
                    await NotifyAsync(p.User, NotificationType.ArenaMatch, L.Key("Lobi bilgisi paylaşıldı: {0} – {1}"), $"/Arena/Mac/{m.Id}", ct, m.Entry1!.Name, m.Entry2.Name);
            return null;
        }

        /// <summary>Kaptan skoru bildirir (Score1 her zaman üstteki takımın). İki bildirim uyuşursa maç biter, uyuşmazsa itiraz açılır.</summary>
        public async Task<string?> ReportAsync(int matchId, int userId, ArenaScoreInput input, IFormFile? screenshot, string? note, CancellationToken ct)
        {
            var m = await LoadMatchAsync(matchId, ct);
            if (m == null) return L.T("Maç bulunamadı.");
            var side = IsCaptainOf(m.Entry1, userId) ? m.Entry1 : IsCaptainOf(m.Entry2, userId) ? m.Entry2 : null;
            if (side == null) return L.T("Skoru yalnızca maçtaki takımların kaptanları bildirebilir.");
            if (m.Status is not (ArenaMatchStatus.Ready or ArenaMatchStatus.Reported))
                return m.Status == ArenaMatchStatus.Disputed ? L.T("Bu maçta itiraz var; yönetici karar verecek.") : L.T("Bu maç için şu an skor bildirilemez.");
            if (Phase(m) != ArenaMatchPhase.Play) return L.T("Skor, check-in ve harita seçimi bittikten sonra bildirilir.");
            var (err, score) = ParseScore(m.Tournament, m, input);
            if (err != null) return err;
            int s1 = score!.S1, s2 = score.S2;
            note = note?.Trim();
            if (note?.Length > 300) return L.T("Not en fazla 300 karakter olabilir.");
            var (upErr, shot) = await _uploads.SaveAsync(screenshot, false, ct);
            if (upErr != null) return upErr;

            _db.ArenaScoreReports.Add(new ArenaScoreReport
            {
                MatchId = m.Id, EntryId = side.Id, ReportedById = userId, Score1 = s1, Score2 = s2,
                Leg1Score1 = score.Leg1S1, Leg1Score2 = score.Leg1S2, Pen1 = score.Pen1, Pen2 = score.Pen2,
                Screenshot = shot, Note = string.IsNullOrEmpty(note) ? null : note
            });
            await _db.SaveChangesAsync(ct);

            var other = side.Id == m.Entry1Id ? m.Entry2! : m.Entry1!;
            var otherReport = m.Reports.Where(r => r.EntryId == other.Id).OrderByDescending(r => r.CreatedAt).FirstOrDefault();
            if (otherReport == null)
            {
                m.Status = ArenaMatchStatus.Reported;
                await _db.SaveChangesAsync(ct);
                var cap = other.Players.FirstOrDefault(p => p.IsCaptain)?.User;
                if (cap != null)
                    await NotifyAsync(cap, NotificationType.ArenaMatch, L.Key("{0} skoru bildirdi ({1}-{2}); onayla ya da itiraz et."), $"/Arena/Mac/{m.Id}", ct, side.Name, s1, s2);
                return null;
            }
            if (score.Same(otherReport))
            {
                ApplyScore(m, score);
                await CompleteAsync(m, score.WinnerSlot == 1 ? m.Entry1Id : m.Entry2Id, s1, s2, forfeit: false, ct);
                return null;
            }
            m.Status = ArenaMatchStatus.Disputed;
            m.DisputedAt = DateTime.UtcNow;
            m.DisputeNote = null; // boş not: bildirilen skorlar uyuşmuyor
            await _db.SaveChangesAsync(ct);
            await NotifyStaffAsync(m, ct);
            return null;
        }

        /// <summary>Rakibin bildirdiği skora itiraz (maç bitmeden).</summary>
        public async Task<string?> DisputeAsync(int matchId, int userId, string? note, CancellationToken ct)
        {
            var m = await LoadMatchAsync(matchId, ct);
            if (m == null) return L.T("Maç bulunamadı.");
            if (!IsCaptainOf(m.Entry1, userId) && !IsCaptainOf(m.Entry2, userId)) return L.T("İtirazı yalnızca maçtaki takımların kaptanları açabilir.");
            if (m.Status is not (ArenaMatchStatus.Ready or ArenaMatchStatus.Reported)) return L.T("Bu maç için şu an itiraz açılamaz.");
            note = note?.Trim();
            if (string.IsNullOrEmpty(note) || note.Length < 10 || note.Length > 500) return L.T("İtiraz gerekçesi 10-500 karakter olmalı.");
            m.Status = ArenaMatchStatus.Disputed;
            m.DisputedAt = DateTime.UtcNow;
            m.DisputeNote = note;
            await _db.SaveChangesAsync(ct);
            await NotifyStaffAsync(m, ct);
            foreach (var e in new[] { m.Entry1, m.Entry2 })
            {
                var cap = e?.Players.FirstOrDefault(p => p.IsCaptain)?.User;
                if (cap != null && cap.Id != userId)
                    await NotifyAsync(cap, NotificationType.ArenaMatch, L.Key("{0} – {1} maçında itiraz açıldı; yönetici karar verecek."), $"/Arena/Mac/{m.Id}", ct, m.Entry1!.Name, m.Entry2!.Name);
            }
            return null;
        }

        /// <summary>
        /// Yönetici kararı: skoru belirler (itiraz, düzeltme ya da hükmen). Bitmiş bir maçın kazananı değişirse
        /// sonraki maç henüz oynanmamış olmalıdır.
        /// </summary>
        public async Task<string?> ResolveAsync(int matchId, ArenaScoreInput input, bool forfeit, string? note, int adminId, CancellationToken ct)
        {
            var m = await LoadMatchAsync(matchId, ct);
            if (m == null) return "Maç bulunamadı.";
            if (m.Entry1Id == null || m.Entry2Id == null) return "Maçın iki takımı da belli değil.";
            int s1 = input.S1, s2 = input.S2;
            ArenaScore? score = null;
            int? winner;
            if (!forfeit)
            {
                string? err;
                (err, score) = ParseScore(m.Tournament, m, input);
                if (err != null) return err;
                (s1, s2) = (score!.S1, score.S2);
                winner = score.WinnerSlot == 1 ? m.Entry1Id : m.Entry2Id;
            }
            else
            {
                if (s1 == s2) return "Hükmen kararda kazanan seçilmeli.";
                winner = s1 > s2 ? m.Entry1Id : m.Entry2Id;
                var need = ForfeitScore(m.Tournament, m);
                (s1, s2) = winner == m.Entry1Id ? (need, 0) : (0, need);
            }

            if (m.Status == ArenaMatchStatus.Completed && m.WinnerEntryId != winner)
            {
                var unwind = await UnwindAsync(m, ct);
                if (unwind != null) return unwind;
                await RevertPointsAsync(m, ct);
                await _db.SaveChangesAsync(ct);
            }
            else if (m.Status == ArenaMatchStatus.Completed)
            {
                // Kazanan aynı: yalnızca skoru düzelt.
                m.Score1 = s1; m.Score2 = s2; m.IsForfeit = forfeit;
                ApplyScore(m, score);
                m.AdminNote = string.IsNullOrWhiteSpace(note) ? m.AdminNote : note.Trim();
                m.ResolvedById = adminId;
                await _db.SaveChangesAsync(ct);
                return null;
            }

            m.AdminNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim()[..Math.Min(note.Trim().Length, 500)];
            m.ResolvedById = adminId;
            ApplyScore(m, score);
            await CompleteAsync(m, winner, s1, s2, forfeit, ct);
            foreach (var e in new[] { m.Entry1, m.Entry2 })
            {
                var cap = e?.Players.FirstOrDefault(p => p.IsCaptain)?.User;
                if (cap != null)
                    await NotifyAsync(cap, NotificationType.ArenaMatch, L.Key("Yönetici {0} – {1} maçının sonucunu belirledi: {2}-{3}"), $"/Arena/Mac/{m.Id}", ct,
                        m.Entry1!.Name, m.Entry2!.Name, s1, s2);
            }
            return null;
        }

        // ---------- Bildirim ----------

        public static string TournamentUrl(ArenaTournament t) => $"/Arena/Turnuva/{t.Id}/{t.Slug}";

        private enum ArenaTournamentKindKey { Started, Champion, Cancelled }

        private async Task NotifyPlayersAsync(int tournamentId, int? entryId, ArenaTournamentKindKey kind, ArenaTournament t, CancellationToken ct)
        {
            var players = await _db.ArenaEntryPlayers.Include(p => p.User).Include(p => p.Entry)
                .Where(p => p.TournamentId == tournamentId && (entryId == null || p.EntryId == entryId)
                            && p.Entry.Status == ArenaEntryStatus.Registered)
                .ToListAsync(ct);
            foreach (var p in players)
            {
                var key = kind switch
                {
                    ArenaTournamentKindKey.Started => L.Key("{0} başladı! Turnuva ağacına ve ilk maçına göz at."),
                    ArenaTournamentKindKey.Champion => L.Key("Tebrikler! {1} takımı {0} turnuvasının şampiyonu 🏆"),
                    _ => L.Key("{0} turnuvası iptal edildi.")
                };
                await NotifyAsync(p.User, NotificationType.ArenaTournament, key, TournamentUrl(t), ct, t.Title, p.Entry.Name);
            }
        }

        private async Task NotifyStaffAsync(ArenaMatch m, CancellationToken ct)
        {
            var staff = await _db.Users.Where(u => u.Role >= UserRole.Admin).ToListAsync(ct);
            foreach (var u in staff)
                await NotifyAsync(u, NotificationType.ArenaMatch, L.Key("İtiraz: {0} – {1} ({2})"), $"/Admin/Turnuvalar/{m.TournamentId}#mac-{m.Id}", ct,
                    m.Entry1?.Name ?? "?", m.Entry2?.Name ?? "?", m.Tournament.Title);
        }

        private async Task NotifyAsync(User to, NotificationType type, string key, string url, CancellationToken ct, params object[] args)
        {
            var title = L.For(to.PreferredLanguage, key, args);
            if (title.Length > 200) title = title[..200];
            var n = new Notification { UserId = to.Id, Type = type, Title = title, Url = url };
            _db.Notifications.Add(n);
            await _db.SaveChangesAsync(ct);
            try
            {
                var unread = await _db.Notifications.CountAsync(x => x.UserId == n.UserId && x.ReadAt == null, ct);
                await _notifier.NotifyUserAsync(n.UserId, new { n.Id, n.Title, n.Body, n.Url, type = n.Type.ToString(), unread }, ct);
            }
            catch (Exception ex) { _logger.LogDebug(ex, "Turnuva bildirimi gönderilemedi."); }
        }
    }
}
