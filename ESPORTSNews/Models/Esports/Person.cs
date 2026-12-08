using System.ComponentModel.DataAnnotations;

namespace ESPORTSNews.Models.Esports
{
    /// <summary>Oyuncu, koç, analist vb. Rol bilgisi <see cref="RosterMembership"/> üzerinde tutulur.</summary>
    public class Person
    {
        public int Id { get; set; }

        /// <summary>Oyun içi takma ad (ör. "s1mple").</summary>
        [Required, MaxLength(128)]
        public string Nickname { get; set; } = "";

        [MaxLength(128)]
        public string? FirstName { get; set; }

        [MaxLength(128)]
        public string? LastName { get; set; }

        [MaxLength(64)]
        public string? Nationality { get; set; }

        [MaxLength(512)]
        public string? ImageUrl { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<RosterMembership> Memberships { get; set; } = new List<RosterMembership>();

        public string FullName => string.Join(' ', new[] { FirstName, LastName }.Where(s => !string.IsNullOrWhiteSpace(s)));
    }
}
