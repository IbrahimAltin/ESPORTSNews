using System.ComponentModel.DataAnnotations;

namespace ESPORTSNews.Models.Esports
{
    public class Match
    {
        public int Id { get; set; }

        public int TournamentId { get; set; }
        public Tournament Tournament { get; set; } = null!;

        [MaxLength(256)]
        public string? Name { get; set; }

        public MatchStatus Status { get; set; }

        /// <summary>Kaç maçlık seri (Bo1, Bo3, Bo5).</summary>
        public int? BestOf { get; set; }

        public DateTime? ScheduledAt { get; set; }
        public DateTime? BeginAt { get; set; }
        public DateTime? EndAt { get; set; }

        public int? WinnerTeamId { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>Favori takım bildirimi: "maç başladı" bildiriminin gönderildiği an (Faz 4).</summary>
        public DateTime? LiveNotifiedAt { get; set; }

        /// <summary>Favori takım bildirimi: "maç bitti" bildiriminin gönderildiği an (Faz 4).</summary>
        public DateTime? FinishedNotifiedAt { get; set; }

        /// <summary>Favori takım sahiplerine "tahmin kapanıyor" hatırlatmasının gönderildiği an (Faz 9).</summary>
        public DateTime? PickemRemindedAt { get; set; }

        public ICollection<MatchOpponent> Opponents { get; set; } = new List<MatchOpponent>();
        public ICollection<LiveStream> Streams { get; set; } = new List<LiveStream>();
    }

    /// <summary>Maçtaki taraf (genelde iki takım) ve skoru.</summary>
    public class MatchOpponent
    {
        public int Id { get; set; }

        public int MatchId { get; set; }
        public Match Match { get; set; } = null!;

        public int TeamId { get; set; }
        public Team Team { get; set; } = null!;

        /// <summary>0 = sol/ilk taraf, 1 = sağ/ikinci taraf.</summary>
        public int Position { get; set; }

        public int? Score { get; set; }
    }
}
