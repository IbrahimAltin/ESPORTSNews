using ESPORTSNews.Services.Esports;

namespace ESPORTSNews.Models.Esports
{
    public class GamesIndexViewModel
    {
        public List<GameSummary> Games { get; set; } = new();
    }

    public class GameDetailsViewModel
    {
        public Game Game { get; set; } = null!;
        public List<Match> LiveMatches { get; set; } = new();
        public List<Match> UpcomingMatches { get; set; } = new();
        public List<Team> CompetingTeams { get; set; } = new();
        public ESPORTSNews.Services.Esports.GameViewers? Viewers { get; set; }
        public List<LiveStream> TopStreams { get; set; } = new();
    }

    public class TeamsIndexViewModel
    {
        public List<Team> Teams { get; set; } = new();
        public List<Game> Games { get; set; } = new();
        public string? Game { get; set; }
        public string? Query { get; set; }
        public int Total { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; }
        public int PageCount => PageSize == 0 ? 1 : (int)Math.Ceiling(Total / (double)PageSize);
    }

    public class TeamDetailsViewModel
    {
        public Team Team { get; set; } = null!;
        public List<Match> Matches { get; set; } = new();
        /// <summary>Kadro Liquipedia'dan geliyorsa takımın Liquipedia sayfası (CC-BY-SA kaynak gösterimi için).</summary>
        public string? LiquipediaUrl { get; set; }
        /// <summary>Giriş yapmış kullanıcı bu takımı favorilere eklemiş mi (Faz 4).</summary>
        public bool IsFavorite { get; set; }
        public bool IsSignedIn { get; set; }
        public int FollowerCount { get; set; }
        public List<RosterMembership> Players =>
            Team.Roster.Where(r => r.IsCurrent && r.Role is RosterRole.Player or RosterRole.Substitute)
                .OrderBy(r => r.Role).ThenBy(r => r.Person.Nickname).ToList();
        public List<RosterMembership> Staff =>
            Team.Roster.Where(r => r.IsCurrent && r.Role is not (RosterRole.Player or RosterRole.Substitute))
                .OrderBy(r => r.Role).ThenBy(r => r.Person.Nickname).ToList();
        public List<RosterMembership> Former =>
            Team.Roster.Where(r => !r.IsCurrent).OrderByDescending(r => r.EndDate).ThenByDescending(r => r.StartDate).Take(60).ToList();
    }

    public class TournamentIndexViewModel
    {
        public List<Tournament> Tournaments { get; set; } = new();
        public List<Game> Games { get; set; } = new();
        public string? Game { get; set; }
        public TournamentStatus? Status { get; set; }
        public string? Query { get; set; }
    }

    public static class EsportsDisplay
    {
        public static string RoleName(RosterRole role) => role switch
        {
            RosterRole.Player => "Oyuncu",
            RosterRole.Substitute => "Yedek",
            RosterRole.Coach => "Koç",
            RosterRole.AssistantCoach => "Yardımcı Koç",
            RosterRole.Analyst => "Analist",
            RosterRole.Manager => "Menajer",
            _ => role.ToString()
        };

        public static string StatusName(MatchStatus s) => s switch
        {
            MatchStatus.Live => "CANLI",
            MatchStatus.Upcoming => "Yaklaşan",
            MatchStatus.Finished => "Bitti",
            MatchStatus.Canceled => "İptal",
            MatchStatus.Postponed => "Ertelendi",
            _ => s.ToString()
        };

        public static string StatusCss(MatchStatus s) => s switch
        {
            MatchStatus.Live => "live",
            MatchStatus.Upcoming => "upcoming",
            _ => "finished"
        };

        public static string TournamentStatusName(TournamentStatus s) => s switch
        {
            TournamentStatus.Running => "Devam ediyor",
            TournamentStatus.Upcoming => "Yaklaşan",
            TournamentStatus.Finished => "Bitti",
            _ => s.ToString()
        };

        public static string TournamentStatusCss(TournamentStatus s) => s switch
        {
            TournamentStatus.Running => "live",
            TournamentStatus.Upcoming => "upcoming",
            _ => "finished"
        };

        private static readonly TimeZoneInfo Istanbul = FindIstanbul();

        private static TimeZoneInfo FindIstanbul()
        {
            foreach (var id in new[] { "Europe/Istanbul", "Turkey Standard Time" })
            {
                try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch { }
            }
            return TimeZoneInfo.Utc;
        }

        /// <summary>UTC tarihi Türkiye saatine çevirip "08.12 21:30" biçiminde yazar.</summary>
        public static string Time(DateTime? utc)
        {
            if (utc == null) return "Tarih belirsiz";
            var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc.Value, DateTimeKind.Utc), Istanbul);
            return local.ToString("dd.MM.yyyy HH:mm");
        }

        public const string TeamPlaceholder = "/images/logo/favicon.ico";
    }

    /// <summary>Favorilerim sayfası (Faz 4).</summary>
    public class FavoritesViewModel
    {
        public List<Team> Teams { get; set; } = new();
        public List<Match> Live { get; set; } = new();
        public List<Match> Upcoming { get; set; } = new();
        public List<Match> Recent { get; set; } = new();
    }
}
