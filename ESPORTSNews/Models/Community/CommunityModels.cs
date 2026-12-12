using System.ComponentModel.DataAnnotations;
using ESPORTSNews.Models.Esports;

namespace ESPORTSNews.Models.Community
{
    /// <summary>
    /// Kullanıcı rolü. Üye yorum yazar; Moderatör (editör seviyesi) konu ve anket açar; Admin raporları,
    /// başvuruları inceler ve içerik/üye moderasyonu yapar; Süper Admin ayrıca rol verir ve topluluk açar.
    /// Rol, veritabanında <see cref="ESPORTSNews.Models.User.RoleSignature"/> HMAC imzasıyla korunur:
    /// imzası tutmayan rol yok sayılır (Üye kabul edilir).
    /// </summary>
    public enum UserRole
    {
        Member = 0,
        Moderator = 1,
        Admin = 2,
        SuperAdmin = 3
    }

    /// <summary>Konuların toplandığı topluluk (Reddit'teki alt forumlar gibi), ör. "CS2" ya da "Genel".</summary>
    public class Community
    {
        public int Id { get; set; }

        [MaxLength(64)]
        public string Slug { get; set; } = "";

        [MaxLength(100)]
        public string Name { get; set; } = "";

        [MaxLength(400)]
        public string? Description { get; set; }

        /// <summary>Topluluk bir oyuna aitse (ikon ve renk için).</summary>
        public int? GameId { get; set; }
        public Game? Game { get; set; }

        public int DisplayOrder { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<CommunityMember> Members { get; set; } = new List<CommunityMember>();
        public ICollection<Post> Posts { get; set; } = new List<Post>();
    }

    /// <summary>Kullanıcının üye olduğu (takip ettiği) topluluk.</summary>
    public class CommunityMember
    {
        public int Id { get; set; }
        public int CommunityId { get; set; }
        public Community Community { get; set; } = null!;
        public int UserId { get; set; }
        public User User { get; set; } = null!;
        public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Editörün açtığı konu (paylaşım).</summary>
    public class Post
    {
        public int Id { get; set; }

        public int CommunityId { get; set; }
        public Community Community { get; set; } = null!;

        public int AuthorId { get; set; }
        public User Author { get; set; } = null!;

        [MaxLength(200)]
        public string Title { get; set; } = "";

        /// <summary>Markdown metin. Gösterilirken HTML'e çevrilip temizlenir.</summary>
        [MaxLength(20000)]
        public string Body { get; set; } = "";

        /// <summary>İsteğe bağlı etiketler: konu bir takım, turnuva ya da maçla ilgiliyse.</summary>
        public int? TeamId { get; set; }
        public Team? Team { get; set; }
        public int? TournamentId { get; set; }
        public Tournament? Tournament { get; set; }
        public int? MatchId { get; set; }
        public Match? Match { get; set; }
        /// <summary>Topluluk turnuvası (Arena) için otomatik açılan konu (Faz 10d).</summary>
        public int? ArenaTournamentId { get; set; }
        public ESPORTSNews.Models.Arena.ArenaTournament? ArenaTournament { get; set; }

        public bool IsPinned { get; set; }
        /// <summary>Kilitli konuya yeni yorum yazılamaz.</summary>
        public bool IsLocked { get; set; }
        /// <summary>Moderatörün gizlediği konu yalnızca yetkililere görünür.</summary>
        public bool IsHidden { get; set; }

        public int LikeCount { get; set; }
        public int CommentCount { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
        public DateTime LastActivityAt { get; set; } = DateTime.UtcNow;

        public ICollection<Comment> Comments { get; set; } = new List<Comment>();
        public ICollection<Poll> Polls { get; set; } = new List<Poll>();
    }

    /// <summary>Konuyu takip eden kullanıcı: yeni yorumlarda bildirim alır.</summary>
    public class PostFollow
    {
        public int Id { get; set; }
        public int PostId { get; set; }
        public Post Post { get; set; } = null!;
        public int UserId { get; set; }
        public User User { get; set; } = null!;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    public class PostLike
    {
        public int Id { get; set; }
        public int PostId { get; set; }
        public Post Post { get; set; } = null!;
        public int UserId { get; set; }
        public User User { get; set; } = null!;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Konuya yorum. ParentId doluysa bir yoruma yanıttır (tek seviye).</summary>
    public class Comment
    {
        public int Id { get; set; }

        public int PostId { get; set; }
        public Post Post { get; set; } = null!;

        public int AuthorId { get; set; }
        public User Author { get; set; } = null!;

        public int? ParentId { get; set; }
        public Comment? Parent { get; set; }
        public ICollection<Comment> Replies { get; set; } = new List<Comment>();

        [MaxLength(4000)]
        public string Body { get; set; } = "";

        public int LikeCount { get; set; }

        public bool IsHidden { get; set; }
        /// <summary>Yazarı sildiyse metin gösterilmez, yanıtlar korunur.</summary>
        public bool IsDeleted { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? EditedAt { get; set; }
    }

    public class CommentLike
    {
        public int Id { get; set; }
        public int CommentId { get; set; }
        public Comment Comment { get; set; } = null!;
        public int UserId { get; set; }
        public User User { get; set; } = null!;
    }

    /// <summary>Editörün konu altında açtığı anket ya da tahmin oylaması. Para ya da ödül içermez.</summary>
    public class Poll
    {
        public int Id { get; set; }

        public int PostId { get; set; }
        public Post Post { get; set; } = null!;

        [MaxLength(200)]
        public string Question { get; set; } = "";

        /// <summary>Bu tarihten sonra oy verilemez. Boşsa süresiz.</summary>
        public DateTime? ClosesAt { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<PollOption> Options { get; set; } = new List<PollOption>();
        public ICollection<PollVote> Votes { get; set; } = new List<PollVote>();

        public bool IsOpen(DateTime now) => ClosesAt == null || ClosesAt > now;
    }

    public class PollOption
    {
        public int Id { get; set; }
        public int PollId { get; set; }
        public Poll Poll { get; set; } = null!;

        [MaxLength(120)]
        public string Text { get; set; } = "";

        public int DisplayOrder { get; set; }
    }

    /// <summary>Her kullanıcının bir ankette tek oyu vardır (fikrini değiştirebilir).</summary>
    public class PollVote
    {
        public int Id { get; set; }
        public int PollId { get; set; }
        public Poll Poll { get; set; } = null!;
        public int OptionId { get; set; }
        public PollOption Option { get; set; } = null!;
        public int UserId { get; set; }
        public User User { get; set; } = null!;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    public enum ReportTarget
    {
        Post = 0,
        Comment = 1
    }

    /// <summary>Üyelerin uygunsuz içerik bildirimi; moderatör panelinde görünür.</summary>
    public class Report
    {
        public int Id { get; set; }
        public ReportTarget TargetType { get; set; }
        public int TargetId { get; set; }

        public int ReporterId { get; set; }
        public User Reporter { get; set; } = null!;

        [MaxLength(300)]
        public string Reason { get; set; } = "";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ResolvedAt { get; set; }
        public int? ResolvedById { get; set; }

        [MaxLength(40)]
        public string? Resolution { get; set; }
    }
}
