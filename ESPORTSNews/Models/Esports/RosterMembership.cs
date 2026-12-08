using System.ComponentModel.DataAnnotations;

namespace ESPORTSNews.Models.Esports
{
    /// <summary>Kişinin bir takımdaki görevi. EndDate boşsa güncel kadrodadır.</summary>
    public class RosterMembership
    {
        public int Id { get; set; }

        public int TeamId { get; set; }
        public Team Team { get; set; } = null!;

        public int PersonId { get; set; }
        public Person Person { get; set; } = null!;

        public RosterRole Role { get; set; }

        /// <summary>Oyun içi pozisyon (ör. "AWPer", "Mid", "Duelist").</summary>
        [MaxLength(64)]
        public string? Position { get; set; }

        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }

        public DataProvider Source { get; set; }

        public bool IsCurrent => EndDate == null;
    }
}
