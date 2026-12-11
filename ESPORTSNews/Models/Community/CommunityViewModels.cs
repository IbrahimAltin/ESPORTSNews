using ESPORTSNews.Models.Esports;
using ESPORTSNews.Services.Community;
using ESPORTSNews.Services.Live;
using CommunityEntity = ESPORTSNews.Models.Community.Community;

namespace ESPORTSNews.Models.Community
{
    public class CommunityIndexViewModel
    {
        public List<CommunityEntity> Communities { get; set; } = new();
        public Dictionary<int, (int Members, int Posts)> Stats { get; set; } = new();
        public HashSet<int> Joined { get; set; } = new();
        public CommunityEntity? Current { get; set; }
        public List<PostListItem> Posts { get; set; } = new();
        public int Total { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public PostSort Sort { get; set; }
        /// <summary>"joined": yalnızca üye olunan topluluklar.</summary>
        public string? Feed { get; set; }
        public string? Query { get; set; }
        public SessionUser? User { get; set; }
        public int TotalPages => Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));
    }

    public class PostDetailsViewModel
    {
        public Post Post { get; set; } = null!;
        public List<Comment> Comments { get; set; } = new();
        public SessionUser? User { get; set; }
        public bool Following { get; set; }
        public bool Liked { get; set; }
        public HashSet<int> LikedComments { get; set; } = new();
        public Dictionary<int, int> MyVotes { get; set; } = new();
        public bool IsMember { get; set; }
        public string? Error { get; set; }

        public bool CanEdit => User != null && (User.CanModerate || (User.CanPost && User.Id == Post.AuthorId));
        public List<Comment> TopLevel => Comments.Where(c => c.ParentId == null).ToList();
        public List<Comment> RepliesOf(int id) => Comments.Where(c => c.ParentId == id).ToList();
    }

    public class PostEditViewModel
    {
        public int? Id { get; set; }
        public int CommunityId { get; set; }
        public string Title { get; set; } = "";
        public string Body { get; set; } = "";
        public int? TeamId { get; set; }
        public int? TournamentId { get; set; }
        public int? MatchId { get; set; }
        public string? PollQuestion { get; set; }
        public string? PollOptions { get; set; }
        public DateTime? PollClosesAt { get; set; }
        public bool HasPoll { get; set; }

        public List<CommunityEntity> Communities { get; set; } = new();
        public List<(int Id, string Name)> Teams { get; set; } = new();
        public List<(int Id, string Name)> Tournaments { get; set; } = new();
        public List<(int Id, string Name)> Matches { get; set; } = new();
        public string? Error { get; set; }
    }

    public class AdminUserRow
    {
        public int Id { get; set; }
        public string Username { get; set; } = "";
        public string FullName { get; set; } = "";
        public UserRole Role { get; set; }
        public DateTime? MutedUntil { get; set; }
        public DateTime EnrollmentDate { get; set; }
        public int CommentCount { get; set; }
        public int PostCount { get; set; }
    }

    public class AdminReportRow
    {
        public Report Report { get; set; } = null!;
        public string ReporterName { get; set; } = "";
        public string? TargetTitle { get; set; }
        public string? TargetText { get; set; }
        public string? TargetAuthor { get; set; }
        public string? Url { get; set; }
        public bool TargetHidden { get; set; }
        public int SameTargetCount { get; set; }
    }

    public class AdminViewModel
    {
        public SessionUser User { get; set; } = null!;
        public List<AdminUserRow> Users { get; set; } = new();
        public List<AdminReportRow> Reports { get; set; } = new();
        public List<CommunityEntity> Communities { get; set; } = new();
        public List<Game> Games { get; set; } = new();
        public string? Query { get; set; }
        public List<ContactMessage> ContactMessages { get; set; } = new();
        public ContactType? MessageType { get; set; }
        public ContactStatus? MessageStatus { get; set; }
        public List<RoleAudit> Audits { get; set; } = new();
        public int OpenMessages { get; set; }
        public int OpenApplications { get; set; }
        public int OpenReports { get; set; }
        public int UserCount { get; set; }
        public int PostCount { get; set; }
        public int CommentCount { get; set; }
        public string? Message { get; set; }

        // Pick'em puan yönetimi (Faz 8)
        public List<AdminPointsRow> PointUsers { get; set; } = new();
        public List<ESPORTSNews.Models.Pickem.PointTransaction> PointTransactions { get; set; } = new();

        // Yayıncı raporu, tüm diller (Faz 9)
        public ESPORTSNews.Services.Reports.StreamReport? Report { get; set; }
    }

    public class AdminPointsRow
    {
        public int Id { get; set; }
        public string Username { get; set; } = "";
        public int Points { get; set; }
        public int Predictions { get; set; }
        public int Correct { get; set; }
        public int BestStreak { get; set; }
        public bool Banned { get; set; }
        public DateTime EnrollmentDate { get; set; }
    }

    public static class CommunityDisplay
    {
        public static string RoleName(UserRole r) => L.T(RoleKey(r));

        /// <summary>Rolün çevrilmemiş (Türkçe) adı; belirli bir dile çevirmek için L.For ile kullanılır.</summary>
        public static string RoleKey(UserRole r) => r switch
        {
            UserRole.Moderator => L.Key("Moderatör"),
            UserRole.Admin => L.Key("Admin"),
            UserRole.SuperAdmin => L.Key("Süper Admin"),
            _ => L.Key("Üye")
        };

        /// <summary>Topluluk adı: varsayılan "Genel" çevrilir, oyun toplulukları oyun adıdır.</summary>
        public static string Name(CommunityEntity c) => L.T(c.Name);

        /// <summary>Topluluk açıklaması: seed ile gelen varsayılan metinler isteğin diline çevrilir.</summary>
        public static string? Description(CommunityEntity c)
        {
            if (string.IsNullOrEmpty(c.Description)) return c.Description;
            foreach (var g in new[] { c.Name, c.Game?.Name })
                if (g != null && c.Description == ESPORTSNews.Services.Community.CommunitySeeder.GameDescription(g))
                    return L.T(ESPORTSNews.Services.Community.CommunitySeeder.DescriptionKey, g);
            return L.T(c.Description);
        }

        public static string Ago(DateTime utc)
        {
            var d = DateTime.UtcNow - utc;
            if (d.TotalMinutes < 1) return L.T("az önce");
            if (d.TotalMinutes < 60) return L.T("{0} dk önce", (int)d.TotalMinutes);
            if (d.TotalHours < 24) return L.T("{0} sa önce", (int)d.TotalHours);
            if (d.TotalDays < 30) return L.T("{0} gün önce", (int)d.TotalDays);
            var tz = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
            return TimeZoneInfo.ConvertTimeFromUtc(utc, tz).ToString("d", System.Globalization.CultureInfo.CurrentCulture);
        }
    }
}
