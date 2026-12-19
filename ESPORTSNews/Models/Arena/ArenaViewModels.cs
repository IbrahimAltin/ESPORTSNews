using ESPORTSNews.Models.Esports;
using ESPORTSNews.Services.Arena;

namespace ESPORTSNews.Models.Arena
{
    public class ArenaHubViewModel
    {
        /// <summary>Faz 11a-2: süren sezonlar.</summary>
        public List<ESPORTSNews.Controllers.ArenaSeasonCard> Seasons { get; set; } = new();
        public bool SignedIn { get; set; }
        public List<Squad> MySquads { get; set; } = new();
        public int PendingInvites { get; set; }
        public List<LfgPost> LatestPosts { get; set; } = new();
        public List<Squad> NewestSquads { get; set; } = new();
        public int SquadCount { get; set; }
        public int PlayerCount { get; set; }
        public int OpenPostCount { get; set; }
        public List<ArenaTournament> ActiveTournaments { get; set; } = new();
        public Dictionary<int, int> TournamentTeamCounts { get; set; } = new();
    }

    public class MySquadsViewModel
    {
        public List<Squad> Squads { get; set; } = new();
        public List<SquadInvite> Invites { get; set; } = new();
    }

    public class SquadFormViewModel
    {
        public int GameId { get; set; }
        public string? Name { get; set; }
        public string? Tag { get; set; }
        public string? Description { get; set; }
        public string? InGameName { get; set; }
        public string? Error { get; set; }
        public List<Game> Games { get; set; } = new();
        public Dictionary<int, string> MyAccounts { get; set; } = new();
    }

    public class SquadDetailViewModel
    {
        public Squad Squad { get; set; } = null!;
        public SquadRule Rule { get; set; } = null!;
        public int? MeId { get; set; }
        public bool IsCaptain { get; set; }
        public bool IsMember { get; set; }
        public SquadInvite? MyPending { get; set; }
        public string? MyInGameName { get; set; }
        public List<SquadInvite> PendingInvites { get; set; } = new();
        public List<SquadInvite> PendingRequests { get; set; } = new();
        /// <summary>Kaptan e-postayla davet ettiyse paylaşabileceği bağlantı (bir kez gösterilir).</summary>
        public string? InviteLink { get; set; }
        /// <summary>Takımın katıldığı topluluk turnuvaları (en yeni önce) ve kazandıkları.</summary>
        public List<ArenaEntry> Entries { get; set; } = new();
        public int Titles => Entries.Count(e => e.Tournament.ChampionEntryId == e.Id && e.Tournament.Status == ArenaTournamentStatus.Finished);
    }

    public class GameAccountsViewModel
    {
        public List<Game> Games { get; set; } = new();
        public Dictionary<int, string> Accounts { get; set; } = new();
    }

    public class LfgBoardViewModel
    {
        public string? Game { get; set; }
        public LfgKind? Kind { get; set; }
        public List<Game> Games { get; set; } = new();
        public List<LfgPost> Posts { get; set; } = new();
        public int? MeId { get; set; }
        public bool IsStaff { get; set; }
        /// <summary>Giriş yapan üyenin kaptanı olduğu takımlar (ilan vermek ve oyuncu davet etmek için).</summary>
        public List<Squad> MyCaptainSquads { get; set; } = new();
        public Dictionary<int, string> MyAccounts { get; set; } = new();
        /// <summary>Kullanıcının bekleyen katılma isteği olan takımlar.</summary>
        public HashSet<int> RequestedSquadIds { get; set; } = new();
        public HashSet<int> MySquadIds { get; set; } = new();
        public string? Error { get; set; }
    }
}
