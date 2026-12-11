using ESPORTSNews.Data;
using ESPORTSNews.Models.Community;
using Microsoft.EntityFrameworkCore;
using CommunityEntity = ESPORTSNews.Models.Community.Community;

namespace ESPORTSNews.Services.Community
{
    /// <summary>Varsayılan toplulukları (Genel + her oyun) oluşturur.</summary>
    public static class CommunitySeeder
    {
        public static async Task SeedAsync(AppDbContext db)
        {
            var existing = await db.Communities.Select(c => c.Slug).ToListAsync();
            if (!existing.Contains("genel"))
                db.Communities.Add(new CommunityEntity
                {
                    Slug = "genel", Name = L.Key("Genel"), DisplayOrder = 0,
                    Description = L.Key("E-spor gündemi, duyurular ve her oyundan sohbet.")
                });

            var games = await db.Games.OrderBy(g => g.DisplayOrder).ToListAsync();
            foreach (var g in games.Where(g => !existing.Contains(g.Slug)))
                db.Communities.Add(new CommunityEntity
                {
                    Slug = g.Slug, Name = g.Name, GameId = g.Id, DisplayOrder = 10 + g.DisplayOrder,
                    Description = GameDescription(g.Name)
                });
            await db.SaveChangesAsync();
        }

        /// <summary>Oyun topluluğunun varsayılan açıklaması (Türkçe; görünümde çevrilir).</summary>
        public static string GameDescription(string game) => string.Format(DescriptionKey, game);
        public static readonly string DescriptionKey = L.Key("{0} maçları, takımları ve turnuvaları üzerine konular.");
    }
}
