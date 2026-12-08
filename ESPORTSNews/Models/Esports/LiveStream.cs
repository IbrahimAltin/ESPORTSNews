using System.ComponentModel.DataAnnotations;

namespace ESPORTSNews.Models.Esports
{
    /// <summary>Bir yayın kanalı. Faz 2'de canlı yayın toplayıcı tarafından doldurulup maçlarla eşleştirilecek.</summary>
    public class LiveStream
    {
        public int Id { get; set; }

        public StreamPlatform Platform { get; set; }

        /// <summary>Kanal adı (Twitch login / Kick slug).</summary>
        [Required, MaxLength(128)]
        public string Channel { get; set; } = "";

        [Required, MaxLength(512)]
        public string Url { get; set; } = "";

        [MaxLength(16)]
        public string? Language { get; set; }

        [MaxLength(512)]
        public string? Title { get; set; }

        public int? MatchId { get; set; }
        public Match? Match { get; set; }

        /// <summary>Turnuvanın resmi yayını mı (true) yoksa co-stream mi.</summary>
        public bool IsOfficial { get; set; }

        public bool IsLive { get; set; }

        public int? ViewerCount { get; set; }

        public DateTime? LastSeenAt { get; set; }

        public ICollection<StreamSnapshot> Snapshots { get; set; } = new List<StreamSnapshot>();
    }

    /// <summary>Yayın izleyici sayısının zaman serisi (Faz 2).</summary>
    public class StreamSnapshot
    {
        public long Id { get; set; }

        public int StreamId { get; set; }
        public LiveStream Stream { get; set; } = null!;

        public DateTime CapturedAt { get; set; }

        public int ViewerCount { get; set; }
    }
}
