using System.ComponentModel.DataAnnotations;

namespace ESPORTSNews.Models.Esports
{
    /// <summary>Oyun: CS2, VALORANT, League of Legends...</summary>
    public class Game
    {
        public int Id { get; set; }

        /// <summary>URL'de kullanılan kısa ad (ör. "cs2", "valorant", "lol").</summary>
        [Required, MaxLength(64)]
        public string Slug { get; set; } = "";

        [Required, MaxLength(128)]
        public string Name { get; set; } = "";

        [MaxLength(128)]
        public string? Genre { get; set; }

        [MaxLength(512)]
        public string? ImageUrl { get; set; }

        /// <summary>Arama için ek anahtar kelimeler (ör. "counter strike cs go").</summary>
        [MaxLength(256)]
        public string? SearchAliases { get; set; }

        /// <summary>PandaScore URL önekindeki oyun adı (ör. "csgo", "valorant", "lol"). Boşsa senkronlanmaz.</summary>
        [MaxLength(32)]
        public string? PandaScoreSlug { get; set; }

        /// <summary>Faz 2: Twitch kategori (game) id.</summary>
        [MaxLength(32)]
        public string? TwitchGameId { get; set; }

        /// <summary>Faz 2: Kick kategori id.</summary>
        [MaxLength(32)]
        public string? KickCategoryId { get; set; }

        public int DisplayOrder { get; set; }

        public ICollection<Team> Teams { get; set; } = new List<Team>();
        public ICollection<Tournament> Tournaments { get; set; } = new List<Tournament>();
    }
}
