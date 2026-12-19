using System.ComponentModel.DataAnnotations;
using ESPORTSNews.Models.Esports;

namespace ESPORTSNews.Models.Arena
{
    // Faz 10b: topluluk turnuvaları. Profesyonel turnuvalardan (Tournament) ayrıdır: yönetici açar,
    // site takımları (Squad) kaptanları aracılığıyla kaydolur. Katılım ücreti, para yatırma ya da bahis yoktur.

    public enum ArenaTournamentKind
    {
        /// <summary>Herkese açık: oyundaki her site takımının kaptanı kaydolabilir.</summary>
        Open = 0,
        /// <summary>Davetli: yalnızca yöneticinin davet ettiği takımlar katılır.</summary>
        InviteOnly = 1
    }

    public enum ArenaTournamentStatus
    {
        /// <summary>Taslak: yalnızca yöneticiler görür.</summary>
        Draft = 0,
        Registration = 1,
        /// <summary>Kayıt kapandı, ağaç henüz oluşturulmadı.</summary>
        RegistrationClosed = 2,
        Running = 3,
        Finished = 4,
        Cancelled = 5
    }

    public enum ArenaFormat
    {
        SingleElimination = 0,
        /// <summary>Çift eleme (Faz 10e): üst ve alt ağaç, büyük final; iki kez kaybeden elenir.</summary>
        DoubleElimination = 1,
        /// <summary>Grup aşaması + playoff (Faz 10e-2): gruplarda herkes herkesle oynar, ilk sıralar playoff ağacına çıkar.</summary>
        GroupStage = 2,
        /// <summary>Battle royale (Faz 10e-3c, Warzone / PUBG MOBILE): bütün takımlar aynı lobide birkaç oyun oynar;
        /// sıralama ve öldürme puanlarının toplamı liderlik tablosunu belirler.</summary>
        BattleRoyale = 3
    }

    /// <summary>Skor biçimi (Faz 10e-3): harita/oyun sayısı (seri) ya da gol (EA FC).</summary>
    public enum ArenaScoreMode
    {
        /// <summary>Bo1/Bo3/Bo5 seri: kazanan gereken harita sayısını alır.</summary>
        Maps = 0,
        /// <summary>Gol skoru: tek maç ya da rövanşlı (iki maçın toplamı); eşitlikte penaltılar.</summary>
        Goals = 1
    }

    /// <summary>Maçın ağaçtaki yeri. Tek elemede bütün maçlar Upper'dır.</summary>
    public enum ArenaBracket
    {
        Upper = 0,
        Lower = 1,
        GrandFinal = 2,
        /// <summary>Grup maçı (GroupNo ile).</summary>
        Group = 3
    }

    /// <summary>Topluluk turnuvası (Arena).</summary>
    public class ArenaTournament
    {
        public int Id { get; set; }

        public int GameId { get; set; }
        public Game Game { get; set; } = null!;

        [Required, MaxLength(80)]
        public string Title { get; set; } = "";

        [Required, MaxLength(90)]
        public string Slug { get; set; } = "";

        /// <summary>Kurallar ve açıklama (Markdown).</summary>
        [MaxLength(8000)]
        public string? Rules { get; set; }

        public ArenaTournamentKind Kind { get; set; }
        public ArenaTournamentStatus Status { get; set; }
        public ArenaFormat Format { get; set; }

        /// <summary>Ödüllü mü? Ödülsüz turnuvada da sadakat puanı verilir (Faz 10d).</summary>
        public bool HasPrize { get; set; }

        /// <summary>Ödül açıklaması (sıralamaya göre birden fazla satır olabilir).</summary>
        [MaxLength(600)]
        public string? PrizeText { get; set; }

        /// <summary>Ödül görselinin dosya adı (App_Data/arena-uploads/public).</summary>
        [MaxLength(80)]
        public string? PrizeImage { get; set; }

        /// <summary>Takım sayısı sınırı (2-64). Dolunca yeni kayıtlar yedek listesine düşer.</summary>
        public int MaxTeams { get; set; } = 16;

        /// <summary>Asıl oyuncu sayısı (ör. 5) ve en fazla yedek sayısı.</summary>
        public int TeamSize { get; set; } = 5;
        public int MaxSubstitutes { get; set; } = 2;

        /// <summary>Seri uzunluğu: normal turlar, yarı final ve final (1, 3 ya da 5).</summary>
        public int BestOf { get; set; } = 1;
        public int SemiFinalBestOf { get; set; } = 3;
        public int FinalBestOf { get; set; } = 3;

        [MaxLength(40)]
        public string? Region { get; set; }

        public DateTime StartsAt { get; set; }
        public DateTime? RegistrationClosesAt { get; set; }

        public int CreatedById { get; set; }
        public User CreatedBy { get; set; } = null!;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? StartedAt { get; set; }
        public DateTime? FinishedAt { get; set; }

        public int? ChampionEntryId { get; set; }

        /// <summary>Faz 10c: maç hazır olunca iki takımın "hazırız" demesi için süre (dakika). 0 = check-in yok.</summary>
        public int CheckInMinutes { get; set; } = 15;

        /// <summary>Faz 10c: kaptanlar sırayla harita yasaklar/seçer.</summary>
        public bool MapVeto { get; set; }

        /// <summary>Harita havuzu, satır başına bir harita.</summary>
        [MaxLength(400)]
        public string? MapPool { get; set; }

        /// <summary>Veto sırasındaki takımın düşünme süresi (saniye). Süre dolunca rastgele seçilir.</summary>
        public int VetoTurnSeconds { get; set; } = 60;

        /// <summary>Puanlı turnuva: galibiyet ve şampiyonluk sadakat puanı verir (yönetici belirler).</summary>
        public bool PointsEnabled { get; set; }

        /// <summary>Her maç galibiyetinde kazanan takımın her oyuncusuna (hükmen ve bay geçişlerde verilmez).</summary>
        public int PointsPerWin { get; set; } = 10;

        /// <summary>Şampiyon takımın her oyuncusuna ek puan.</summary>
        public int ChampionPoints { get; set; } = 100;

        /// <summary>Seyirci tahminleri: maçta oynamayan üyeler sadakat puanı ortaya koyarak kazananı tahmin eder.</summary>
        public bool PredictionsEnabled { get; set; }

        /// <summary>Tahmin ücreti: tahmin yaparken ortaya konan sadakat puanı (yalnızca puanlı turnuvada).</summary>
        public int PredictionPoints { get; set; } = 10;

        /// <summary>Kazanç katsayısı: tahmin tutarsa ücretin kaç katı geri verilir (2 = ücret 10, kazanç 20, net +10).</summary>
        public int PredictionMultiplier { get; set; } = 2;

        /// <summary>Çift elemede alt ağaçtan gelen takım büyük finali kazanırsa ağaç sıfırlanır ve bir maç daha oynanır.</summary>
        public bool GrandFinalReset { get; set; } = true;

        /// <summary>Grup aşaması: grup sayısı, gruptan çıkan takım sayısı ve playoff biçimi (tek ya da çift eleme).</summary>
        public int GroupCount { get; set; } = 2;
        public int AdvancePerGroup { get; set; } = 2;
        public ArenaFormat PlayoffFormat { get; set; } = ArenaFormat.SingleElimination;

        /// <summary>Skor biçimi: seri (harita) ya da gol (EA FC). Gol biçiminde seri uzunluğu ve harita seçimi kullanılmaz.</summary>
        public ArenaScoreMode ScoreMode { get; set; }

        /// <summary>Gol biçiminde rövanşlı eşleşme: iki maç oynanır (ilkinde üstteki, rövanşta alttaki takım ev sahibi), toplam skor geçerlidir.</summary>
        public bool TwoLegs { get; set; }

        /// <summary>LoL (Faz 10e-3b): maç başında üst tohumlu takımın kaptanı ilk oyunun tarafını (mavi/kırmızı) seçer;
        /// sonraki oyunlarda bir önceki oyunu kaybeden seçer. Harita seçimiyle birlikte kullanılmaz.</summary>
        public bool SideChoice { get; set; }

        /// <summary>LoL fearless draft: bir seride oynanan şampiyonlar aynı seride iki takım tarafından da tekrar seçilemez (kural olarak gösterilir).</summary>
        public bool FearlessDraft { get; set; }

        /// <summary>Battle royale: lobi oyunu sayısı, öldürme başına puan, sıralama puanları (1. sıradan başlayarak virgülle) ve harita.</summary>
        public int BrGames { get; set; } = 3;
        public int KillPoints { get; set; } = 1;
        [MaxLength(300)]
        public string? PlacementPoints { get; set; }
        [MaxLength(40)]
        public string? BrMap { get; set; }

        /// <summary>Discord duyuruları (Faz 10e-4): açılış, başlangıç, sonuçlar ve şampiyon; isteğe bağlı turnuvaya özel webhook
        /// (ör. davetli topluluk turnuvası kendi sunucusuna duyurur). Boşsa genel webhook kullanılır.</summary>
        public bool DiscordAnnounce { get; set; } = true;
        [MaxLength(300)]
        public string? DiscordWebhookUrl { get; set; }
        /// <summary>Gönderilen duyurular (bit maskesi, <see cref="ArenaDiscordState"/>).</summary>
        public ArenaDiscordState DiscordState { get; set; }

        /// <summary>Faz 11a-2: turnuvanın puan verdiği aylık sezon (yoksa null).</summary>
        public int? SeasonId { get; set; }
        public ArenaSeason? Season { get; set; }

        public List<ArenaBrGame> BrGameList { get; set; } = new();

        public List<ArenaEntry> Entries { get; set; } = new();
        public List<ArenaMatch> Matches { get; set; } = new();
    }

    public enum ArenaEntryStatus
    {
        Registered = 0,
        /// <summary>Kontenjan dolu: biri çekilirse sırayla kayda alınır.</summary>
        Waitlist = 1,
        /// <summary>Davetli turnuvada davet edildi, kaptan henüz kadroyu seçip onaylamadı.</summary>
        Invited = 2,
        Withdrawn = 3,
        Disqualified = 4
    }

    /// <summary>Bir takımın turnuva kaydı. Takım adı ve etiketi kayıt anındaki haliyle saklanır.</summary>
    public class ArenaEntry
    {
        public int Id { get; set; }

        public int TournamentId { get; set; }
        public ArenaTournament Tournament { get; set; } = null!;

        public int SquadId { get; set; }
        public Squad Squad { get; set; } = null!;

        [Required, MaxLength(32)]
        public string Name { get; set; } = "";

        [Required, MaxLength(6)]
        public string Tag { get; set; } = "";

        public ArenaEntryStatus Status { get; set; }

        /// <summary>Tohum (1 = en yüksek). Ağaç oluşturulunca verilir.</summary>
        public int? Seed { get; set; }
        /// <summary>Grup aşamalı turnuvada takımın grubu (1 = A).</summary>
        public int? GroupNo { get; set; }

        public int? RegisteredById { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }

        public List<ArenaEntryPlayer> Players { get; set; } = new();
    }

    /// <summary>Kayıttaki oyuncu. Bir oyuncu aynı turnuvada yalnızca bir takımda oynayabilir.</summary>
    public class ArenaEntryPlayer
    {
        public int Id { get; set; }

        public int EntryId { get; set; }
        public ArenaEntry Entry { get; set; } = null!;

        /// <summary>Tekillik için turnuva kimliği de tutulur (bir oyuncu bir turnuvada tek kayıtta).</summary>
        public int TournamentId { get; set; }

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        [Required, MaxLength(64)]
        public string InGameName { get; set; } = "";

        public bool IsSubstitute { get; set; }
        public bool IsCaptain { get; set; }
    }

    public enum ArenaMatchStatus
    {
        /// <summary>Rakipler henüz belli değil.</summary>
        Waiting = 0,
        /// <summary>İki takım da belli; oynanabilir.</summary>
        Ready = 1,
        /// <summary>Bir kaptan skoru bildirdi, diğerinin onayı bekleniyor.</summary>
        Reported = 2,
        /// <summary>Bildirilen skorlar uyuşmuyor ya da itiraz edildi; yönetici karar verecek.</summary>
        Disputed = 3,
        Completed = 4
    }

    /// <summary>Turnuva ağacındaki maç. Tur 1'den başlar; (Round, Position) kazananı (Round+1, Position/2)'ye çıkar.</summary>
    public class ArenaMatch
    {
        public int Id { get; set; }

        public int TournamentId { get; set; }
        public ArenaTournament Tournament { get; set; } = null!;

        public ArenaBracket Bracket { get; set; }
        /// <summary>Grup maçıysa grup numarası (1 = A).</summary>
        public int? GroupNo { get; set; }
        public int Round { get; set; }
        public int Position { get; set; }

        /// <summary>Kazananın gideceği maç ve yer (1 = üst, 2 = alt). Boşsa bu maç turnuvanın son maçıdır.</summary>
        public int? WinnerToMatchId { get; set; }
        public int? WinnerToSlot { get; set; }

        /// <summary>Çift elemede kaybedenin düşeceği alt ağaç maçı ve yeri.</summary>
        public int? LoserToMatchId { get; set; }
        public int? LoserToSlot { get; set; }

        /// <summary>Üstteki takım (ev sahibi: lobiyi kurar).</summary>
        public int? Entry1Id { get; set; }
        public ArenaEntry? Entry1 { get; set; }

        public int? Entry2Id { get; set; }
        public ArenaEntry? Entry2 { get; set; }

        public int BestOf { get; set; } = 1;
        public ArenaMatchStatus Status { get; set; }

        public int? Score1 { get; set; }
        public int? Score2 { get; set; }

        public int? WinnerEntryId { get; set; }

        /// <summary>Gol biçimi, rövanşlı: ilk maçın skoru (Score1/Score2 toplamdır; rövanş = toplam - ilk maç).</summary>
        public int? Leg1Score1 { get; set; }
        public int? Leg1Score2 { get; set; }

        /// <summary>Gol biçimi: toplam eşitse penaltı atışları.</summary>
        public int? Pen1 { get; set; }
        public int? Pen2 { get; set; }

        /// <summary>Rakipsiz geçiş (bay).</summary>
        public bool IsBye { get; set; }

        /// <summary>Hükmen sonuç (çekilme, diskalifiye ya da yönetici kararı).</summary>
        public bool IsForfeit { get; set; }

        /// <summary>Ev sahibinin girdiği lobi bilgisi; yalnızca iki takım ve yöneticiler görür.</summary>
        [MaxLength(200)]
        public string? LobbyInfo { get; set; }

        public DateTime? ReadyAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        /// <summary>Maç sonucu Discord'a duyurulduysa (ya da atlandıysa) zamanı.</summary>
        public DateTime? DiscordSentAt { get; set; }

        [MaxLength(500)]
        public string? DisputeNote { get; set; }
        public DateTime? DisputedAt { get; set; }

        /// <summary>Yöneticinin karar notu (itiraz ya da skor düzeltme).</summary>
        [MaxLength(500)]
        public string? AdminNote { get; set; }
        public int? ResolvedById { get; set; }

        /// <summary>Faz 10c: check-in son anı ve takımların "hazırız" dediği anlar.</summary>
        public DateTime? CheckInDeadline { get; set; }
        public DateTime? CheckIn1At { get; set; }
        public DateTime? CheckIn2At { get; set; }

        /// <summary>Veto: sıradaki adımın son anı; bittiğinde VetoDone.</summary>
        public DateTime? VetoDeadline { get; set; }
        public bool VetoDone { get; set; }

        public List<ArenaScoreReport> Reports { get; set; } = new();
        public List<ArenaVetoStep> Vetoes { get; set; } = new();
        public List<ArenaPrediction> Predictions { get; set; } = new();
    }

    /// <summary>Seyirci tahmini: maçta oynamayan bir üyenin kazanan tahmini. Maç başlayınca (check-in ve harita seçimi bitince) kapanır.</summary>
    public class ArenaPrediction
    {
        public int Id { get; set; }

        public int MatchId { get; set; }
        public ArenaMatch Match { get; set; } = null!;

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        /// <summary>Tahmin edilen kazanan kayıt.</summary>
        public int EntryId { get; set; }

        /// <summary>Sonuç: null = sonuçlanmadı ya da geçersiz (hükmen/bay), true/false = tuttu/tutmadı.</summary>
        public bool? IsCorrect { get; set; }
        public bool Settled { get; set; }

        /// <summary>Tahmin yaparken ödenen puan ve tutarsa geri verilecek puan (tahmin anındaki turnuva ayarlarıyla).</summary>
        public int Stake { get; set; }
        public int Payout { get; set; }

        /// <summary>Sonuçta geri verilen puan: tutarsa Payout, geçersizse Stake (iade), tutmazsa 0.</summary>
        public int PointsAwarded { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    public enum ArenaVetoKind
    {
        Ban = 0,
        Pick = 1,
        /// <summary>Seçilen haritada rakibin başlangıç tarafını seçmesi.</summary>
        Side = 2,
        /// <summary>Son kalan harita (kimse seçmez; taraf oyunda belirlenir).</summary>
        Decider = 3
    }

    /// <summary>Harita veto adımı. Step 0'dan başlar; sıra TournamentService.VetoSequence ile belirlenir.</summary>
    public class ArenaVetoStep
    {
        public int Id { get; set; }

        public int MatchId { get; set; }
        public ArenaMatch Match { get; set; } = null!;

        public int Step { get; set; }
        public ArenaVetoKind Kind { get; set; }

        /// <summary>Adımı yapan takım (Decider için boş).</summary>
        public int? EntryId { get; set; }

        [Required, MaxLength(40)]
        public string Map { get; set; } = "";

        /// <summary>Side adımında seçilen taraf kodu: ct, t, atk, def.</summary>
        [MaxLength(8)]
        public string? Side { get; set; }

        /// <summary>Süre dolduğu için sistem seçti.</summary>
        public bool IsAuto { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Bir takımın kaptanının bildirdiği skor (her takım için en son bildirim geçerlidir).</summary>
    public class ArenaScoreReport
    {
        public int Id { get; set; }

        public int MatchId { get; set; }
        public ArenaMatch Match { get; set; } = null!;

        public int EntryId { get; set; }

        public int ReportedById { get; set; }
        public User ReportedBy { get; set; } = null!;

        /// <summary>Skor her zaman maçın sırasıyla: Score1 = Entry1, Score2 = Entry2.</summary>
        public int Score1 { get; set; }
        public int Score2 { get; set; }

        /// <summary>Gol biçimi: rövanşlı eşleşmede ilk maç ve eşitlikte penaltılar (maçtaki alanlarla aynı anlam).</summary>
        public int? Leg1Score1 { get; set; }
        public int? Leg1Score2 { get; set; }
        public int? Pen1 { get; set; }
        public int? Pen2 { get; set; }

        /// <summary>Ekran görüntüsü dosya adı (App_Data/arena-uploads/private).</summary>
        [MaxLength(80)]
        public string? Screenshot { get; set; }

        [MaxLength(300)]
        public string? Note { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    public enum ArenaBrGameStatus
    {
        Waiting = 0,
        /// <summary>Oyun açık: kaptanlar sıralama ve öldürme sayısını bildirir.</summary>
        Open = 1,
        /// <summary>Yönetici oyunu kapattı; sonuçlar kesinleşti.</summary>
        Done = 2
    }

    /// <summary>Battle royale lobi oyunu (1'den başlar).</summary>
    [Flags]
    public enum ArenaDiscordState
    {
        None = 0,
        Opened = 1,
        Started = 2,
        Ended = 4
    }

    public class ArenaBrGame
    {
        public int Id { get; set; }

        public int TournamentId { get; set; }
        public ArenaTournament Tournament { get; set; } = null!;

        public int No { get; set; }
        public ArenaBrGameStatus Status { get; set; }

        /// <summary>Yöneticinin paylaştığı lobi bilgisi; yalnızca kayıtlı oyuncular ve yöneticiler görür.</summary>
        [MaxLength(200)]
        public string? LobbyInfo { get; set; }

        public DateTime? OpenedAt { get; set; }
        public DateTime? ClosedAt { get; set; }
        /// <summary>Oyun sonucu Discord'a duyurulduysa (ya da atlandıysa) zamanı.</summary>
        public DateTime? DiscordSentAt { get; set; }

        public List<ArenaBrResult> Results { get; set; } = new();
    }

    public enum ArenaBrResultStatus { Pending = 0, Approved = 1, Rejected = 2 }

    /// <summary>Bir takımın lobi oyunundaki sonucu: kaptan ekran görüntüsüyle bildirir, yönetici onaylar.</summary>
    public class ArenaBrResult
    {
        public int Id { get; set; }

        public int GameId { get; set; }
        public ArenaBrGame Game { get; set; } = null!;

        public int EntryId { get; set; }
        public ArenaEntry Entry { get; set; } = null!;

        /// <summary>Bitiş sırası (1 = oyunu kazandı).</summary>
        public int Placement { get; set; }
        public int Kills { get; set; }

        /// <summary>Onaylanınca hesaplanan puan (sıralama + öldürme).</summary>
        public int Points { get; set; }

        public ArenaBrResultStatus Status { get; set; }

        [MaxLength(80)]
        public string? Screenshot { get; set; }

        [MaxLength(300)]
        public string? Note { get; set; }

        [MaxLength(300)]
        public string? AdminNote { get; set; }

        public int? ReportedById { get; set; }
        public User? ReportedBy { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ReviewedAt { get; set; }
    }
}
