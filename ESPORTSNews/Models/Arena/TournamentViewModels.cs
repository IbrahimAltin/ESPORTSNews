using ESPORTSNews.Models.Esports;

namespace ESPORTSNews.Models.Arena
{
    public class ArenaTournamentListViewModel
    {
        public List<ArenaTournament> Tournaments { get; set; } = new();
        public Dictionary<int, int> TeamCounts { get; set; } = new();
        public List<Game> Games { get; set; } = new();
        public string? Game { get; set; }
        /// <summary>"prize" | "noprize" | null</summary>
        public string? Prize { get; set; }
        /// <summary>"open" | "running" | "finished" | null</summary>
        public string? Status { get; set; }
    }

    /// <summary>Ağaçtaki bir tur.</summary>
    public class BracketRound
    {
        public ArenaBracket Bracket { get; set; }
        public int Round { get; set; }
        public string Name { get; set; } = "";
        public int BestOf { get; set; }
        public List<ArenaMatch> Matches { get; set; } = new();
    }

    public class ArenaGroupView
    {
        public int No { get; set; }
        public List<ESPORTSNews.Services.Arena.ArenaGroupRow> Rows { get; set; } = new();
        public List<BracketRound> Rounds { get; set; } = new();
    }

    public class ArenaTournamentViewModel
    {
        /// <summary>Faz 11a-2: turnuvanın puan verdiği sezon ya da finali olduğu sezon (yayındaysa).</summary>
        public ArenaSeason? Season { get; set; }
        public ArenaSeason? FinalOfSeason { get; set; }
        public List<ArenaGroupView> Groups { get; set; } = new();
        /// <summary>Battle royale: lobi oyunları (sonuçlarıyla) ve liderlik tablosu.</summary>
        public List<ArenaBrGame> BrGames { get; set; } = new();
        public List<ESPORTSNews.Services.Arena.ArenaBrRow> BrRows { get; set; } = new();
        public ArenaTournament Tournament { get; set; } = null!;
        public ESPORTSNews.Services.Arena.BracketShape Shape { get; set; } = ESPORTSNews.Services.Arena.BracketShape.Empty;
        /// <summary>Turnuva için otomatik açılan topluluk konusu (varsa).</summary>
        public ESPORTSNews.Models.Community.Post? Thread { get; set; }
        public int? MeId { get; set; }
        public bool IsStaff { get; set; }
        public bool RegistrationOpen { get; set; }
        public List<ArenaEntry> Registered { get; set; } = new();
        public List<ArenaEntry> Waitlist { get; set; } = new();
        public List<ArenaEntry> Invited { get; set; } = new();
        public List<BracketRound> Rounds { get; set; } = new();
        public Dictionary<int, ArenaEntry> EntriesById { get; set; } = new();
        /// <summary>Kullanıcının kaptanı olduğu, bu oyundaki takımlar ve (varsa) kayıtları.</summary>
        public List<(Squad Squad, ArenaEntry? Entry)> MyCaptainSquads { get; set; } = new();
        /// <summary>Tek kişilik turnuvada kullanıcının kendi kaydı ve oyun içi adı.</summary>
        public ArenaEntry? MySoloEntry { get; set; }
        public string? SoloInGameName { get; set; }
        /// <summary>Kullanıcının oynadığı kayıt (kaptan değilse de).</summary>
        public ArenaEntry? MyEntry { get; set; }
        public ArenaMatch? MyNextMatch { get; set; }
        public ArenaEntry? Champion { get; set; }
        public Microsoft.AspNetCore.Html.IHtmlContent? RulesHtml { get; set; }
    }

    public class ArenaRegisterViewModel
    {
        public ArenaTournament Tournament { get; set; } = null!;
        public Squad Squad { get; set; } = null!;
        public ArenaEntry? Entry { get; set; }
        public string? Error { get; set; }
    }

    public class ArenaMatchViewModel
    {
        public ESPORTSNews.Services.Arena.ArenaPredictionSummary Prediction { get; set; } = new();
        public ArenaMatch Match { get; set; } = null!;
        public ESPORTSNews.Services.Arena.BracketShape Shape { get; set; } = ESPORTSNews.Services.Arena.BracketShape.Empty;
        public int? MeId { get; set; }
        public bool IsStaff { get; set; }
        /// <summary>1 ya da 2: kullanıcının kaptanı olduğu taraf; 0 değilse.</summary>
        public int CaptainSide { get; set; }
        /// <summary>Kullanıcı maçtaki takımlardan birinde oynuyor mu (lobi bilgisini görür).</summary>
        public bool IsParticipant { get; set; }
        public ArenaScoreReport? Report1 { get; set; }
        public ArenaScoreReport? Report2 { get; set; }
    }
}
