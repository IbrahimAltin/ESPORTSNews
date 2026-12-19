using System.ComponentModel.DataAnnotations;
using ESPORTSNews.Models.Esports;

namespace ESPORTSNews.Models.Pickem
{
    public enum PredictionStatus
    {
        Pending = 0,
        Correct = 1,
        Wrong = 2,
        /// <summary>Maç iptal edildi ya da kazanan belirsiz: puan yok, seri bozulmaz.</summary>
        Void = 3
    }

    /// <summary>Pick'em tahmini (Faz 8). Her üye her maç için bir tahmin yapar; maç başlayana kadar değiştirebilir.</summary>
    public class Prediction
    {
        public int Id { get; set; }

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        public int MatchId { get; set; }
        public Match Match { get; set; } = null!;

        public int PredictedWinnerTeamId { get; set; }

        /// <summary>İsteğe bağlı seri skoru tahmini (Bo3/Bo5). Sol taraf (Position 0) ve sağ taraf.</summary>
        public int? PredictedScoreA { get; set; }
        public int? PredictedScoreB { get; set; }

        public PredictionStatus Status { get; set; }
        public int PointsAwarded { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? SettledAt { get; set; }
    }

    public enum PointReason
    {
        CorrectWinner = 0,
        ExactScore = 1,
        StreakBonus = 2,
        CommunityComment = 3,
        AdminAdjustment = 4,
        /// <summary>Arena turnuvasında maç galibiyeti (Faz 10d).</summary>
        ArenaWin = 5,
        /// <summary>Arena turnuvası şampiyonluğu.</summary>
        ArenaChampion = 6,
        /// <summary>Arena maçında tutan seyirci tahmininin kazancı.</summary>
        ArenaPrediction = 7,
        /// <summary>Arena tahmini yaparken ödenen puan (eksi).</summary>
        ArenaPredictionStake = 8,
        /// <summary>Geçersiz sayılan (hükmen biten) maçta tahmin ücretinin iadesi.</summary>
        ArenaPredictionRefund = 9,
        /// <summary>Turnuva ağacı tahmini (Faz 11a-1): turnuva bitince doğru tahmin edilen maçların toplamı.</summary>
        BracketChallenge = 10,
        /// <summary>Haftanın klibi (Faz 11a-3): haftanın ilk üç klibinin sahibine.</summary>
        ClipOfWeek = 11,
        /// <summary>Quiz gecesi (Faz 11a-4): ilk üç sıra ve katılım puanı.</summary>
        QuizNight = 12,
        /// <summary>Ortak yayın (Faz 11a-6): en az 15 dakika izleyen ya da sohbete yazan üyeye katılım puanı.</summary>
        WatchParty = 13,
        /// <summary>Ortak yayın mini tahmini: doğru bilene puan.</summary>
        WatchPrediction = 14
    }

    /// <summary>
    /// Turnuva ağacı tahmini (Faz 11a-1): üye ağacın ilk maçı başlamadan her eleme maçının kazananını seçer.
    /// Sonraki turlardaki takımlar üyenin kendi önceki seçimlerinden gelir. Ağaç kilitlenince değiştirilemez.
    /// </summary>
    public class BracketPick
    {
        public int Id { get; set; }

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        public int TournamentId { get; set; }
        public Tournament Tournament { get; set; } = null!;

        public int MatchId { get; set; }
        public Match Match { get; set; } = null!;

        public int TeamId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Sonuçlanan ağaç tahmini: üyenin puanı ve sırası (liderlik tablosu ve rozetler için).</summary>
    public class BracketEntry
    {
        public int Id { get; set; }

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        public int TournamentId { get; set; }
        public Tournament Tournament { get; set; } = null!;

        public int Points { get; set; }
        public int Correct { get; set; }
        public int Total { get; set; }
        public bool ChampionCorrect { get; set; }
        public int Rank { get; set; }
        public DateTime SettledAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>
    /// Sadakat puanı hareketi (defter). Kullanıcının toplam puanı bu kayıtların toplamıdır; User.LoyaltyPoints önbellektir.
    /// Puanlar yalnızca katılımla kazanılır: satın alınamaz, paraya çevrilemez, bahis değildir.
    /// (UserId, Reason, RefId) benzersizdir; aynı olay iki kez puan vermez.
    /// </summary>
    public class PointTransaction
    {
        public long Id { get; set; }

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        public int Amount { get; set; }
        public PointReason Reason { get; set; }

        /// <summary>Kaynağın kimliği, ör. "prediction:12" ya da "comment:40".</summary>
        [MaxLength(64)]
        public string RefId { get; set; } = "";

        [MaxLength(200)]
        public string? Note { get; set; }

        /// <summary>Elle düzeltmeyi yapan yönetici.</summary>
        public int? CreatedById { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
