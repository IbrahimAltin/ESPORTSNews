using ESPORTSNews.Models.Esports;
using ESPORTSNews.Services.Pickem;

namespace ESPORTSNews.Models.Pickem
{
    public class PickemIndexViewModel
    {
        public List<Match> Matches { get; set; } = new();
        public Dictionary<int, Prediction> MyPredictions { get; set; } = new();
        public List<Game> Games { get; set; } = new();
        public string? Game { get; set; }
        public bool SignedIn { get; set; }
        public bool Banned { get; set; }
        /// <summary>Yeni hesap kısıtı (kayıttan sonraki ilk saatler) mesajı.</summary>
        public string? WaitMessage { get; set; }
        public User? Me { get; set; }
        public PickemLevel? Level { get; set; }
        public int? WeekRank { get; set; }
        public List<LeaderboardRow> WeekTop { get; set; } = new();
        public PickemOptions Options { get; set; } = new();
    }

    public class PickemLeaderboardViewModel
    {
        public LeaderboardPeriod Period { get; set; }
        public List<LeaderboardRow> Rows { get; set; } = new();
        public int? MyUserId { get; set; }
        public LeaderboardRow? MyRow { get; set; }
    }

    public class BracketListViewModel
    {
        public List<BracketModel> Brackets { get; set; } = new();
        public Dictionary<int, int> MyPickCounts { get; set; } = new();
        public Dictionary<int, int> Players { get; set; } = new();
    }

    public class BracketPageViewModel
    {
        public BracketModel Bracket { get; set; } = null!;
        public Dictionary<int, int> Picks { get; set; } = new();
        public Dictionary<int, List<int>> Candidates { get; set; } = new();
        public List<BracketRow> Leaderboard { get; set; } = new();
        public BracketRow? MyRow { get; set; }
        public int? MyUserId { get; set; }
        public bool SignedIn { get; set; }
        public bool Banned { get; set; }
        public string? WaitMessage { get; set; }
        public int Players { get; set; }
    }
}
