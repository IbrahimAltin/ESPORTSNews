using System.ComponentModel.DataAnnotations;

namespace ESPORTSNews.Models.Esports
{
    public class Tournament
    {
        public int Id { get; set; }

        public int GameId { get; set; }
        public Game Game { get; set; } = null!;

        [Required, MaxLength(256)]
        public string Name { get; set; } = "";

        /// <summary>Lig adı (ör. "PGL Major", "LCK").</summary>
        [MaxLength(128)]
        public string? LeagueName { get; set; }

        /// <summary>Sezon/seri adı (ör. "Copenhagen 2024").</summary>
        [MaxLength(128)]
        public string? SerieName { get; set; }

        /// <summary>Turnuva seviyesi (PandaScore: s, a, b, c, d).</summary>
        [MaxLength(8)]
        public string? Tier { get; set; }

        [MaxLength(64)]
        public string? Region { get; set; }

        [MaxLength(512)]
        public string? ImageUrl { get; set; }

        public DateTime? BeginAt { get; set; }
        public DateTime? EndAt { get; set; }

        public TournamentStatus Status { get; set; }

        /// <summary>Eleme ağacı en son ne zaman alındı (Faz 11a-1); ağaç tahmini sonuçlandıysa zamanı.</summary>
        public DateTime? BracketSyncedAt { get; set; }
        public DateTime? BracketSettledAt { get; set; }

        public ICollection<Match> Matches { get; set; } = new List<Match>();

        /// <summary>"Lig + Seri + Turnuva" adı; birbirini içeren parçalar tekrar yazılmaz.</summary>
        public string DisplayName
        {
            get
            {
                var parts = new[] { LeagueName, SerieName, Name }
                    .Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim()).Distinct().ToList();
                return string.Join(" ", parts.Where(p => !parts.Any(o => o != p && o.Contains(p, StringComparison.OrdinalIgnoreCase))));
            }
        }
    }
}
