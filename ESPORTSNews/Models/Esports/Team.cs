using System.ComponentModel.DataAnnotations;

namespace ESPORTSNews.Models.Esports
{
    /// <summary>Bir organizasyonun belirli bir oyundaki takımı (ör. NAVI CS2).</summary>
    public class Team
    {
        public int Id { get; set; }

        public int GameId { get; set; }
        public Game Game { get; set; } = null!;

        public int? OrganizationId { get; set; }
        public Organization? Organization { get; set; }

        [Required, MaxLength(128)]
        public string Slug { get; set; } = "";

        [Required, MaxLength(128)]
        public string Name { get; set; } = "";

        [MaxLength(32)]
        public string? Acronym { get; set; }

        [MaxLength(64)]
        public string? Region { get; set; }

        [MaxLength(512)]
        public string? LogoUrl { get; set; }

        [MaxLength(256)]
        public string? SearchAliases { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>Kadronun sağlayıcıdan en son ne zaman yenilendiği.</summary>
        public DateTime? RosterSyncedAt { get; set; }

        /// <summary>Kadronun Liquipedia'dan en son kontrol edildiği zaman.</summary>
        public DateTime? LiquipediaSyncedAt { get; set; }

        public ICollection<RosterMembership> Roster { get; set; } = new List<RosterMembership>();
        public ICollection<MatchOpponent> MatchOpponents { get; set; } = new List<MatchOpponent>();
    }
}
