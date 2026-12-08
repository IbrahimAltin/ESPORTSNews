using System.ComponentModel.DataAnnotations;

namespace ESPORTSNews.Models.Esports
{
    /// <summary>Kulüp/organizasyon (ör. NAVI). Her oyunda ayrı bir <see cref="Team"/>'i olabilir.</summary>
    public class Organization
    {
        public int Id { get; set; }

        [Required, MaxLength(128)]
        public string Slug { get; set; } = "";

        [Required, MaxLength(128)]
        public string Name { get; set; } = "";

        [MaxLength(64)]
        public string? Country { get; set; }

        [MaxLength(512)]
        public string? LogoUrl { get; set; }

        public ICollection<Team> Teams { get; set; } = new List<Team>();
    }
}
