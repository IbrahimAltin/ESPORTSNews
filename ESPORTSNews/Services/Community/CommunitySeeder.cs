using ESPORTSNews.Data;
using ESPORTSNews.Models.Community;
using Microsoft.EntityFrameworkCore;
using CommunityEntity = ESPORTSNews.Models.Community.Community;

namespace ESPORTSNews.Services.Community
{
    /// <summary>Varsayılan toplulukları (Genel + her oyun) oluşturur ve ayarlardaki kullanıcıları Admin yapar.</summary>
    public static class CommunitySeeder
    {
        public static async Task SeedAsync(AppDbContext db, CommunityOptions options)
        {
            var existing = await db.Communities.Select(c => c.Slug).ToListAsync();
            if (!existing.Contains("genel"))
                db.Communities.Add(new CommunityEntity
                {
                    Slug = "genel", Name = "Genel", DisplayOrder = 0,
                    Description = "E-spor gündemi, duyurular ve her oyundan sohbet."
                });

            var games = await db.Games.OrderBy(g => g.DisplayOrder).ToListAsync();
            foreach (var g in games.Where(g => !existing.Contains(g.Slug)))
                db.Communities.Add(new CommunityEntity
                {
                    Slug = g.Slug, Name = g.Name, GameId = g.Id, DisplayOrder = 10 + g.DisplayOrder,
                    Description = $"{g.Name} maçları, takımları ve turnuvaları üzerine konular."
                });
            await db.SaveChangesAsync();

            var admins = options.AdminUsernames.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n.Trim()).ToList();
            if (admins.Count > 0)
                await db.Users.Where(u => admins.Contains(u.Username) && u.Role != UserRole.Admin)
                    .ExecuteUpdateAsync(u => u.SetProperty(x => x.Role, UserRole.Admin));
        }
    }
}
