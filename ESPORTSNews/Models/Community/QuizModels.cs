using System.ComponentModel.DataAnnotations;
using ESPORTSNews.Models.Esports;

namespace ESPORTSNews.Models.Community
{
    /// <summary>
    /// Faz 11a-4: quiz gecesi (e-spor bilgi yarışması). Yönetici soruları hazırlar ve bir saat belirler. Yarışma o saatte
    /// başlar; sorular sırayla, süreli açılır. Her sorunun açılış ve kapanış anı başlangıç saatinden hesaplanır, böylece
    /// sunucu yeniden başlasa da akış kaymaz. Doğru cevap ancak soru kapanınca gösterilir.
    /// </summary>
    public class QuizNight
    {
        public int Id { get; set; }

        [Required, MaxLength(100)]
        public string Title { get; set; } = "";

        [MaxLength(1000)]
        public string? Description { get; set; }

        public int? GameId { get; set; }
        public Game? Game { get; set; }

        /// <summary>İlk sorunun açıldığı an (UTC).</summary>
        public DateTime StartsAt { get; set; }

        /// <summary>Her sorunun cevap süresi (saniye, 10-60).</summary>
        public int QuestionSeconds { get; set; } = 20;

        /// <summary>Taslakken üyeler görmez.</summary>
        public bool IsPublished { get; set; }

        public DateTime? CancelledAt { get; set; }

        /// <summary>İlk üç sıraya sadakat puanı.</summary>
        public int FirstPoints { get; set; } = 100;
        public int SecondPoints { get; set; } = 50;
        public int ThirdPoints { get; set; } = 25;

        /// <summary>Soruların en az yarısını cevaplayan herkese katılım puanı.</summary>
        public int ParticipationPoints { get; set; } = 5;

        public DateTime? SettledAt { get; set; }
        public int? PostId { get; set; }

        public int CreatedById { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public List<QuizQuestion> Questions { get; set; } = new();
    }

    public class QuizQuestion
    {
        public int Id { get; set; }

        public int QuizNightId { get; set; }
        public QuizNight QuizNight { get; set; } = null!;

        /// <summary>Sıra (1'den başlar).</summary>
        public int Order { get; set; }

        [Required, MaxLength(300)]
        public string Text { get; set; } = "";

        [Required, MaxLength(120)]
        public string Option1 { get; set; } = "";
        [Required, MaxLength(120)]
        public string Option2 { get; set; } = "";
        [MaxLength(120)]
        public string? Option3 { get; set; }
        [MaxLength(120)]
        public string? Option4 { get; set; }

        /// <summary>Doğru seçenek (1-4).</summary>
        public int Correct { get; set; } = 1;

        /// <summary>Cevaptan sonra gösterilen kısa açıklama (isteğe bağlı).</summary>
        [MaxLength(300)]
        public string? Explanation { get; set; }

        public List<string> Options() =>
            new[] { Option1, Option2, Option3, Option4 }.Where(o => !string.IsNullOrWhiteSpace(o)).Select(o => o!).ToList();
    }

    public class QuizAnswer
    {
        public int Id { get; set; }

        public int QuizNightId { get; set; }
        public int QuestionId { get; set; }
        public QuizQuestion Question { get; set; } = null!;

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        public int Choice { get; set; }
        public bool IsCorrect { get; set; }

        /// <summary>Doğruysa 500 + hız bonusu (en fazla 500); yanlışsa 0.</summary>
        public int Score { get; set; }

        /// <summary>Soru açıldıktan sonra geçen süre (milisaniye; eşitlikte daha hızlı olan önde).</summary>
        public int ElapsedMs { get; set; }

        public DateTime AnsweredAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Yarışma bitince kesinleşen sıralama (rozetler ve geçmiş için).</summary>
    public class QuizResult
    {
        public int Id { get; set; }

        public int QuizNightId { get; set; }
        public QuizNight QuizNight { get; set; } = null!;

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        public int Rank { get; set; }
        public int Score { get; set; }
        public int CorrectCount { get; set; }
        public int Answered { get; set; }
        public int PointsAwarded { get; set; }
    }

    /// <summary>"Hatırlat": yarışma başlamadan 10 dakika önce bildirim.</summary>
    public class QuizReminder
    {
        public int Id { get; set; }
        public int QuizNightId { get; set; }
        public int UserId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        /// <summary>Hatırlatma bildirimi gönderildi.</summary>
        public DateTime? NotifiedAt { get; set; }
    }
}
