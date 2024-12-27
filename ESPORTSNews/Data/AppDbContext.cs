using Microsoft.EntityFrameworkCore;
using ESPORTSNews.Models;

namespace ESPORTSNews.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options)
            : base(options)
        {
        }

        public DbSet<User> Users { get; set; }
        // Diğer DbSet tanımlamaları burada olabilir
    }
}
