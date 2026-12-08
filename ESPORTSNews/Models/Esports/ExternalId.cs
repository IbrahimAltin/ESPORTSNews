using System.ComponentModel.DataAnnotations;

namespace ESPORTSNews.Models.Esports
{
    /// <summary>
    /// Yerel kaydın harici sağlayıcıdaki karşılığı. Aynı takımın PandaScore ve Liquipedia
    /// kayıtlarını tek bir yerel kayıtta birleştirmek için kullanılır.
    /// </summary>
    public class ExternalId
    {
        public int Id { get; set; }

        public EntityType EntityType { get; set; }

        public int EntityId { get; set; }

        public DataProvider Provider { get; set; }

        [Required, MaxLength(128)]
        public string ExternalKey { get; set; } = "";
    }
}
