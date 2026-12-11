using System.ComponentModel.DataAnnotations;

namespace ESPORTSNews.Models.Esports
{
    /// <summary>Kullanıcının takip ettiği (favori) takım (Faz 4).</summary>
    public class FavoriteTeam
    {
        public int Id { get; set; }

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        public int TeamId { get; set; }
        public Team Team { get; set; } = null!;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    public enum NotificationType
    {
        MatchStarted = 0,
        MatchFinished = 1,
        NewPost = 2,
        NewComment = 3,
        Reply = 4,
        Moderation = 5,
        PickemResult = 6,
        PickemReminder = 7,
        WeeklyReport = 8,
        SquadInvite = 9,
        Squad = 10,
        ArenaTournament = 11,
        ArenaMatch = 12
    }

    /// <summary>Site içi bildirim (ör. favori takımın maçı başladı).</summary>
    public class Notification
    {
        public long Id { get; set; }

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        public NotificationType Type { get; set; }

        [MaxLength(200)]
        public string Title { get; set; } = "";

        [MaxLength(400)]
        public string? Body { get; set; }

        [MaxLength(300)]
        public string? Url { get; set; }

        public int? MatchId { get; set; }

        public int? PostId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? ReadAt { get; set; }
    }
}
