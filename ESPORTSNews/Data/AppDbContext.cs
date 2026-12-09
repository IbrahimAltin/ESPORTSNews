using ESPORTSNews.Models;
using ESPORTSNews.Models.Esports;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ESPORTSNews.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options)
            : base(options)
        {
        }

        public DbSet<User> Users => Set<User>();

        public DbSet<Game> Games => Set<Game>();
        public DbSet<Organization> Organizations => Set<Organization>();
        public DbSet<Team> Teams => Set<Team>();
        public DbSet<Person> People => Set<Person>();
        public DbSet<RosterMembership> RosterMemberships => Set<RosterMembership>();
        public DbSet<Tournament> Tournaments => Set<Tournament>();
        public DbSet<Match> Matches => Set<Match>();
        public DbSet<MatchOpponent> MatchOpponents => Set<MatchOpponent>();
        public DbSet<LiveStream> Streams => Set<LiveStream>();
        public DbSet<StreamSnapshot> StreamSnapshots => Set<StreamSnapshot>();
        public DbSet<GameViewerSnapshot> GameViewerSnapshots => Set<GameViewerSnapshot>();
        public DbSet<ExternalId> ExternalIds => Set<ExternalId>();
        public DbSet<FavoriteTeam> FavoriteTeams => Set<FavoriteTeam>();
        public DbSet<Notification> Notifications => Set<Notification>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Tüm tarihler UTC saklanır; okurken de UTC olarak işaretle (API'de "Z" ile döner).
            var utc = new ValueConverter<DateTime, DateTime>(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            var utcNullable = new ValueConverter<DateTime?, DateTime?>(v => v, v => v == null ? v : DateTime.SpecifyKind(v.Value, DateTimeKind.Utc));

            modelBuilder.Entity<User>(e =>
            {
                e.Property(u => u.Username).HasMaxLength(64);
                e.Property(u => u.Email).HasMaxLength(256);
                e.Property(u => u.PhoneNumber).HasMaxLength(32);
                e.HasIndex(u => u.Username).IsUnique();
                e.HasIndex(u => u.Email).IsUnique();
            });

            modelBuilder.Entity<Game>(e =>
            {
                e.HasIndex(g => g.Slug).IsUnique();
            });

            modelBuilder.Entity<Organization>(e =>
            {
                e.HasIndex(o => o.Slug).IsUnique();
                e.HasIndex(o => o.Name);
            });

            modelBuilder.Entity<Team>(e =>
            {
                e.HasIndex(t => new { t.GameId, t.Slug }).IsUnique();
                e.HasIndex(t => t.Name);
                e.HasOne(t => t.Game).WithMany(g => g.Teams).HasForeignKey(t => t.GameId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(t => t.Organization).WithMany(o => o.Teams).HasForeignKey(t => t.OrganizationId).OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<Person>(e =>
            {
                e.HasIndex(p => p.Nickname);
            });

            modelBuilder.Entity<RosterMembership>(e =>
            {
                e.HasIndex(r => new { r.TeamId, r.PersonId, r.Role, r.EndDate });
                e.HasOne(r => r.Team).WithMany(t => t.Roster).HasForeignKey(r => r.TeamId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(r => r.Person).WithMany(p => p.Memberships).HasForeignKey(r => r.PersonId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<Tournament>(e =>
            {
                e.HasIndex(t => new { t.GameId, t.Status });
                e.HasIndex(t => t.Name);
                e.HasOne(t => t.Game).WithMany(g => g.Tournaments).HasForeignKey(t => t.GameId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Match>(e =>
            {
                e.HasIndex(m => new { m.Status, m.ScheduledAt });
                e.HasOne(m => m.Tournament).WithMany(t => t.Matches).HasForeignKey(m => m.TournamentId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<MatchOpponent>(e =>
            {
                e.HasIndex(o => new { o.MatchId, o.TeamId }).IsUnique();
                e.HasOne(o => o.Match).WithMany(m => m.Opponents).HasForeignKey(o => o.MatchId).OnDelete(DeleteBehavior.Cascade);
                // Takım silinirse maç geçmişi korunmalı; SQL Server çoklu cascade yolunu da engeller.
                e.HasOne(o => o.Team).WithMany(t => t.MatchOpponents).HasForeignKey(o => o.TeamId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<LiveStream>(e =>
            {
                e.ToTable("Streams");
                e.HasIndex(s => new { s.Platform, s.Channel }).IsUnique();
                e.HasIndex(s => new { s.IsLive, s.MatchId });
                e.HasIndex(s => new { s.IsLive, s.GameId, s.ViewerCount });
                e.HasOne(s => s.Match).WithMany(m => m.Streams).HasForeignKey(s => s.MatchId).OnDelete(DeleteBehavior.SetNull);
                e.HasOne(s => s.Game).WithMany().HasForeignKey(s => s.GameId).OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<StreamSnapshot>(e =>
            {
                e.HasIndex(s => new { s.StreamId, s.CapturedAt });
                e.HasOne(s => s.Stream).WithMany(st => st.Snapshots).HasForeignKey(s => s.StreamId).OnDelete(DeleteBehavior.Cascade);
            });

            foreach (var entity in modelBuilder.Model.GetEntityTypes().Where(t => t.ClrType.Namespace == typeof(Game).Namespace))
            {
                foreach (var prop in entity.GetProperties())
                {
                    if (prop.ClrType == typeof(DateTime)) prop.SetValueConverter(utc);
                    else if (prop.ClrType == typeof(DateTime?)) prop.SetValueConverter(utcNullable);
                }
            }

            modelBuilder.Entity<GameViewerSnapshot>(e =>
            {
                e.HasIndex(s => new { s.GameId, s.CapturedAt });
                e.HasOne(s => s.Game).WithMany().HasForeignKey(s => s.GameId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<FavoriteTeam>(e =>
            {
                e.HasIndex(f => new { f.UserId, f.TeamId }).IsUnique();
                e.HasIndex(f => f.TeamId);
                e.HasOne(f => f.User).WithMany().HasForeignKey(f => f.UserId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(f => f.Team).WithMany().HasForeignKey(f => f.TeamId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<Notification>(e =>
            {
                e.HasIndex(n => new { n.UserId, n.ReadAt, n.CreatedAt });
                e.HasOne(n => n.User).WithMany().HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<ExternalId>(e =>
            {
                e.HasIndex(x => new { x.Provider, x.EntityType, x.ExternalKey }).IsUnique();
                e.HasIndex(x => new { x.EntityType, x.EntityId });
            });
        }
    }
}
