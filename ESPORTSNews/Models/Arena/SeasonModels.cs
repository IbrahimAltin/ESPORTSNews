using System.ComponentModel.DataAnnotations;
using ESPORTSNews.Models.Esports;

namespace ESPORTSNews.Models.Arena
{
    /// <summary>
    /// Faz 11a-2: aylık sezon. Bir oyunun belirli tarihler arasındaki topluluk turnuvaları sezona bağlanır; biten her turnuva
    /// takımlara sezon puanı verir (katılım, galibiyet, ikincilik, şampiyonluk). Sezon puanı yalnızca sıralama içindir,
    /// sadakat puanı değildir, harcanmaz. Sezon bitince en çok puan toplayan takımlar davetli sezon finalinde oynar.
    /// Sıralama her seferinde biten turnuvaların sonuçlarından hesaplanır (saklanmaz), böylece yönetici bir sonucu
    /// düzeltirse sıralama da kendiliğinden düzelir.
    /// </summary>
    public class ArenaSeason
    {
        public int Id { get; set; }

        public int GameId { get; set; }
        public Game Game { get; set; } = null!;

        [Required, MaxLength(60)]
        public string Name { get; set; } = "";

        [Required, MaxLength(70)]
        public string Slug { get; set; } = "";

        [MaxLength(2000)]
        public string? Description { get; set; }

        /// <summary>Sezonun başlangıcı ve bitişi (UTC; bitiş hariç). Bu aralıkta başlayan turnuvalar sezona bağlanabilir.</summary>
        public DateTime StartsAt { get; set; }
        public DateTime EndsAt { get; set; }

        /// <summary>Taslak sezon yalnızca yöneticilere görünür.</summary>
        public bool IsPublished { get; set; }

        // Sezon puanları (turnuva başına, takıma)
        public int ParticipationPoints { get; set; } = 10;
        public int WinPoints { get; set; } = 15;
        public int RunnerUpPoints { get; set; } = 30;
        public int ChampionPoints { get; set; } = 60;

        /// <summary>Sezon finaline davet edilecek takım sayısı (2-16).</summary>
        public int FinalTeams { get; set; } = 4;

        /// <summary>Sezon finali (davetli turnuva). Finalin kendisi sezon puanı vermez.</summary>
        public int? FinalTournamentId { get; set; }

        public int CreatedById { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public List<ArenaTournament> Tournaments { get; set; } = new();
    }
}
