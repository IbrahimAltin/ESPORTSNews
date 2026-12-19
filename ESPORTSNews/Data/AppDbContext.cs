using ESPORTSNews.Models;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Models.Community;
using CommunityEntity = ESPORTSNews.Models.Community.Community;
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

        // Faz 5: topluluk
        public DbSet<CommunityEntity> Communities => Set<CommunityEntity>();
        public DbSet<CommunityMember> CommunityMembers => Set<CommunityMember>();
        public DbSet<Post> Posts => Set<Post>();
        public DbSet<Clip> Clips => Set<Clip>();
        public DbSet<ClipVote> ClipVotes => Set<ClipVote>();
        public DbSet<ClipWeek> ClipWeeks => Set<ClipWeek>();
        public DbSet<QuizNight> QuizNights => Set<QuizNight>();
        public DbSet<QuizQuestion> QuizQuestions => Set<QuizQuestion>();
        public DbSet<QuizAnswer> QuizAnswers => Set<QuizAnswer>();
        public DbSet<QuizResult> QuizResults => Set<QuizResult>();
        public DbSet<QuizReminder> QuizReminders => Set<QuizReminder>();
        public DbSet<WatchParty> WatchParties => Set<WatchParty>();
        public DbSet<WatchMessage> WatchMessages => Set<WatchMessage>();
        public DbSet<WatchPresence> WatchPresences => Set<WatchPresence>();
        public DbSet<WatchReminder> WatchReminders => Set<WatchReminder>();
        public DbSet<WatchPrediction> WatchPredictions => Set<WatchPrediction>();
        public DbSet<WatchPredictionPick> WatchPredictionPicks => Set<WatchPredictionPick>();
        public DbSet<FeaturedEvent> FeaturedEvents => Set<FeaturedEvent>();
        public DbSet<PostFollow> PostFollows => Set<PostFollow>();
        public DbSet<PostLike> PostLikes => Set<PostLike>();
        public DbSet<Comment> Comments => Set<Comment>();
        public DbSet<CommentLike> CommentLikes => Set<CommentLike>();
        public DbSet<Poll> Polls => Set<Poll>();
        public DbSet<PollOption> PollOptions => Set<PollOption>();
        public DbSet<PollVote> PollVotes => Set<PollVote>();
        public DbSet<Report> Reports => Set<Report>();
        public DbSet<RoleAudit> RoleAudits => Set<RoleAudit>();
        public DbSet<ContactMessage> ContactMessages => Set<ContactMessage>();
        public DbSet<ESPORTSNews.Models.News.NewsArticle> NewsArticles => Set<ESPORTSNews.Models.News.NewsArticle>();

        // Pick'em ve sadakat puanları (Faz 8)
        public DbSet<ESPORTSNews.Models.Pickem.Prediction> Predictions => Set<ESPORTSNews.Models.Pickem.Prediction>();
        public DbSet<ESPORTSNews.Models.Pickem.PointTransaction> PointTransactions => Set<ESPORTSNews.Models.Pickem.PointTransaction>();
        public DbSet<ESPORTSNews.Models.Pickem.BracketPick> BracketPicks => Set<ESPORTSNews.Models.Pickem.BracketPick>();
        public DbSet<ESPORTSNews.Models.Pickem.BracketEntry> BracketEntries => Set<ESPORTSNews.Models.Pickem.BracketEntry>();

        // Yayıncı raporu ve Web Push (Faz 9)
        public DbSet<ESPORTSNews.Models.Reports.StreamDailyStat> StreamDailyStats => Set<ESPORTSNews.Models.Reports.StreamDailyStat>();
        public DbSet<ESPORTSNews.Models.Reports.PushSubscriptionEntity> PushSubscriptions => Set<ESPORTSNews.Models.Reports.PushSubscriptionEntity>();

        // Arena: site takımları ve topluluk turnuvaları (Faz 10)
        public DbSet<ESPORTSNews.Models.Arena.Squad> Squads => Set<ESPORTSNews.Models.Arena.Squad>();
        public DbSet<ESPORTSNews.Models.Arena.SquadMember> SquadMembers => Set<ESPORTSNews.Models.Arena.SquadMember>();
        public DbSet<ESPORTSNews.Models.Arena.SquadInvite> SquadInvites => Set<ESPORTSNews.Models.Arena.SquadInvite>();
        public DbSet<ESPORTSNews.Models.Arena.GameAccount> GameAccounts => Set<ESPORTSNews.Models.Arena.GameAccount>();
        public DbSet<ESPORTSNews.Models.Arena.LfgPost> LfgPosts => Set<ESPORTSNews.Models.Arena.LfgPost>();
        public DbSet<ESPORTSNews.Models.Arena.ArenaTournament> ArenaTournaments => Set<ESPORTSNews.Models.Arena.ArenaTournament>();
        public DbSet<ESPORTSNews.Models.Arena.ArenaEntry> ArenaEntries => Set<ESPORTSNews.Models.Arena.ArenaEntry>();
        public DbSet<ESPORTSNews.Models.Arena.ArenaEntryPlayer> ArenaEntryPlayers => Set<ESPORTSNews.Models.Arena.ArenaEntryPlayer>();
        public DbSet<ESPORTSNews.Models.Arena.ArenaMatch> ArenaMatches => Set<ESPORTSNews.Models.Arena.ArenaMatch>();
        public DbSet<ESPORTSNews.Models.Arena.ArenaScoreReport> ArenaScoreReports => Set<ESPORTSNews.Models.Arena.ArenaScoreReport>();
        public DbSet<ESPORTSNews.Models.Arena.ArenaVetoStep> ArenaVetoSteps => Set<ESPORTSNews.Models.Arena.ArenaVetoStep>();
        public DbSet<ESPORTSNews.Models.Arena.ArenaBrGame> ArenaBrGames => Set<ESPORTSNews.Models.Arena.ArenaBrGame>();
        public DbSet<ESPORTSNews.Models.Arena.ArenaBrResult> ArenaBrResults => Set<ESPORTSNews.Models.Arena.ArenaBrResult>();
        public DbSet<ESPORTSNews.Models.Arena.ArenaPrediction> ArenaPredictions => Set<ESPORTSNews.Models.Arena.ArenaPrediction>();
        public DbSet<ESPORTSNews.Models.Arena.ArenaSeason> ArenaSeasons => Set<ESPORTSNews.Models.Arena.ArenaSeason>();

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
                e.Property(u => u.LegacyPhoneNumber).HasColumnName("PhoneNumber").HasMaxLength(32);
                e.Property(u => u.PhoneHash).HasMaxLength(64).IsUnicode(false);
                e.HasIndex(u => u.PhoneHash).IsUnique().HasFilter("[PhoneHash] IS NOT NULL");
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

            ConfigureCommunity(modelBuilder);

            modelBuilder.Entity<ESPORTSNews.Models.News.NewsArticle>(e =>
            {
                e.HasIndex(n => n.SourceUrl).IsUnique();
                e.HasIndex(n => new { n.IsHidden, n.PublishedAt });
                e.HasIndex(n => new { n.GameId, n.PublishedAt });
                e.HasOne(n => n.Game).WithMany().HasForeignKey(n => n.GameId).OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<ESPORTSNews.Models.Pickem.Prediction>(e =>
            {
                e.HasIndex(p => new { p.UserId, p.MatchId }).IsUnique();
                e.HasIndex(p => new { p.Status, p.MatchId });
                e.HasOne(p => p.User).WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(p => p.Match).WithMany().HasForeignKey(p => p.MatchId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<ESPORTSNews.Models.Pickem.BracketPick>(e =>
            {
                e.HasIndex(p => new { p.UserId, p.MatchId }).IsUnique();
                e.HasIndex(p => new { p.TournamentId, p.UserId });
                e.HasOne(p => p.User).WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(p => p.Tournament).WithMany().HasForeignKey(p => p.TournamentId).OnDelete(DeleteBehavior.NoAction);
                e.HasOne(p => p.Match).WithMany().HasForeignKey(p => p.MatchId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<ESPORTSNews.Models.Pickem.BracketEntry>(e =>
            {
                e.HasIndex(x => new { x.TournamentId, x.UserId }).IsUnique();
                e.HasIndex(x => new { x.UserId, x.Rank });
                e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.Tournament).WithMany().HasForeignKey(x => x.TournamentId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<ESPORTSNews.Models.Pickem.PointTransaction>(e =>
            {
                e.HasIndex(t => new { t.UserId, t.Reason, t.RefId }).IsUnique();
                e.HasIndex(t => t.CreatedAt);
                e.HasOne(t => t.User).WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<ESPORTSNews.Models.Reports.StreamDailyStat>(e =>
            {
                e.HasIndex(d => new { d.StreamId, d.Day }).IsUnique();
                e.HasIndex(d => new { d.Day, d.Language });
                e.HasOne(d => d.Stream).WithMany().HasForeignKey(d => d.StreamId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<ESPORTSNews.Models.Reports.PushSubscriptionEntity>(e =>
            {
                e.ToTable("PushSubscriptions");
                e.HasIndex(p => p.Endpoint).IsUnique();
                e.HasIndex(p => p.UserId);
                e.HasOne(p => p.User).WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<ESPORTSNews.Models.Arena.Squad>(e =>
            {
                e.HasIndex(q => new { q.GameId, q.Name }).IsUnique().HasFilter("[DisbandedAt] IS NULL AND [IsSolo] = 0");
                e.HasIndex(q => q.CaptainId);
                e.HasOne(q => q.Game).WithMany().HasForeignKey(q => q.GameId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(q => q.Captain).WithMany().HasForeignKey(q => q.CaptainId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ESPORTSNews.Models.Arena.SquadMember>(e =>
            {
                e.HasIndex(m => new { m.SquadId, m.UserId }).IsUnique();
                e.HasIndex(m => m.UserId);
                e.HasOne(m => m.Squad).WithMany(q => q.Members).HasForeignKey(m => m.SquadId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(m => m.User).WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.NoAction);
            });
            modelBuilder.Entity<ESPORTSNews.Models.Arena.SquadInvite>(e =>
            {
                e.HasIndex(i => i.Token).IsUnique();
                e.HasIndex(i => new { i.UserId, i.Status });
                e.HasIndex(i => new { i.Email, i.Status });
                e.HasIndex(i => new { i.SquadId, i.Status });
                e.HasOne(i => i.Squad).WithMany(q => q.Invites).HasForeignKey(i => i.SquadId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(i => i.User).WithMany().HasForeignKey(i => i.UserId).OnDelete(DeleteBehavior.NoAction);
            });
            modelBuilder.Entity<ESPORTSNews.Models.Arena.GameAccount>(e =>
            {
                e.HasIndex(a => new { a.UserId, a.GameId }).IsUnique();
                e.HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(a => a.Game).WithMany().HasForeignKey(a => a.GameId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<ESPORTSNews.Models.Arena.LfgPost>(e =>
            {
                e.HasIndex(l => new { l.GameId, l.Kind, l.ClosedAt, l.ExpiresAt });
                e.HasIndex(l => l.UserId);
                e.HasOne(l => l.User).WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(l => l.Game).WithMany().HasForeignKey(l => l.GameId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(l => l.Squad).WithMany().HasForeignKey(l => l.SquadId).OnDelete(DeleteBehavior.NoAction);
            });
            modelBuilder.Entity<ESPORTSNews.Models.Arena.ArenaTournament>(e =>
            {
                e.HasIndex(t => new { t.Status, t.StartsAt });
                e.HasIndex(t => t.GameId);
                e.HasOne(t => t.Game).WithMany().HasForeignKey(t => t.GameId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(t => t.CreatedBy).WithMany().HasForeignKey(t => t.CreatedById).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(t => t.Season).WithMany(x => x.Tournaments).HasForeignKey(t => t.SeasonId).OnDelete(DeleteBehavior.SetNull);
            });
            modelBuilder.Entity<Clip>(e =>
            {
                e.HasIndex(x => new { x.WeekStart, x.VoteCount });
                e.HasIndex(x => new { x.UserId, x.WeekStart });
                e.HasIndex(x => new { x.Platform, x.VideoKey, x.WeekStart });
                e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.Game).WithMany().HasForeignKey(x => x.GameId).OnDelete(DeleteBehavior.SetNull);
            });
            modelBuilder.Entity<ClipVote>(e =>
            {
                e.HasIndex(x => new { x.ClipId, x.UserId }).IsUnique();
                e.HasIndex(x => new { x.UserId, x.WeekStart });
                e.HasOne(x => x.Clip).WithMany(c => c.Votes).HasForeignKey(x => x.ClipId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            });
            modelBuilder.Entity<ClipWeek>(e => e.HasIndex(x => x.WeekStart).IsUnique());
            modelBuilder.Entity<QuizNight>(e =>
            {
                e.HasIndex(x => new { x.IsPublished, x.StartsAt });
                e.HasOne(x => x.Game).WithMany().HasForeignKey(x => x.GameId).OnDelete(DeleteBehavior.SetNull);
            });
            modelBuilder.Entity<QuizQuestion>(e =>
            {
                e.HasIndex(x => new { x.QuizNightId, x.Order });
                e.HasOne(x => x.QuizNight).WithMany(q => q.Questions).HasForeignKey(x => x.QuizNightId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<QuizAnswer>(e =>
            {
                e.HasIndex(x => new { x.QuestionId, x.UserId }).IsUnique();
                e.HasIndex(x => new { x.QuizNightId, x.UserId });
                e.HasOne(x => x.Question).WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            });
            modelBuilder.Entity<QuizResult>(e =>
            {
                e.HasIndex(x => new { x.QuizNightId, x.UserId }).IsUnique();
                e.HasIndex(x => new { x.UserId, x.Rank });
                e.HasOne(x => x.QuizNight).WithMany().HasForeignKey(x => x.QuizNightId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            });
            modelBuilder.Entity<FeaturedEvent>(e => e.HasIndex(x => new { x.IsActive, x.SortOrder }));
            // Faz 11a-6: ortak yayınlar.
            modelBuilder.Entity<WatchParty>(e =>
            {
                e.HasIndex(x => new { x.IsPublished, x.StartsAt });
                e.HasOne(x => x.Game).WithMany().HasForeignKey(x => x.GameId).OnDelete(DeleteBehavior.SetNull);
                e.HasOne(x => x.Match).WithMany().HasForeignKey(x => x.MatchId).OnDelete(DeleteBehavior.SetNull);
            });
            modelBuilder.Entity<WatchMessage>(e =>
            {
                e.HasIndex(x => new { x.WatchPartyId, x.Id });
                e.HasIndex(x => new { x.UserId, x.CreatedAt });
                e.HasOne(x => x.WatchParty).WithMany().HasForeignKey(x => x.WatchPartyId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            });
            modelBuilder.Entity<WatchPresence>(e =>
            {
                e.HasIndex(x => new { x.WatchPartyId, x.UserId }).IsUnique();
                e.HasIndex(x => new { x.UserId, x.Qualified });
                e.HasOne(x => x.WatchParty).WithMany().HasForeignKey(x => x.WatchPartyId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            });
            modelBuilder.Entity<WatchReminder>(e =>
            {
                e.HasIndex(x => new { x.WatchPartyId, x.UserId }).IsUnique();
                e.HasOne(x => x.WatchParty).WithMany().HasForeignKey(x => x.WatchPartyId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            });
            modelBuilder.Entity<WatchPrediction>(e =>
            {
                e.HasIndex(x => new { x.WatchPartyId, x.OpensAt });
                e.HasOne(x => x.WatchParty).WithMany(p => p.Predictions).HasForeignKey(x => x.WatchPartyId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<WatchPredictionPick>(e =>
            {
                e.HasIndex(x => new { x.WatchPredictionId, x.UserId }).IsUnique();
                e.HasOne(x => x.WatchPrediction).WithMany(p => p.Picks).HasForeignKey(x => x.WatchPredictionId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            });
            modelBuilder.Entity<QuizReminder>(e =>
            {
                e.HasIndex(x => new { x.QuizNightId, x.UserId }).IsUnique();
                e.HasOne<QuizNight>().WithMany().HasForeignKey(x => x.QuizNightId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            });
            modelBuilder.Entity<ESPORTSNews.Models.Arena.ArenaSeason>(e =>
            {
                e.HasIndex(x => new { x.GameId, x.StartsAt });
                e.HasIndex(x => x.FinalTournamentId);
                e.HasOne(x => x.Game).WithMany().HasForeignKey(x => x.GameId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ESPORTSNews.Models.Arena.ArenaEntry>(e =>
            {
                e.HasIndex(x => new { x.TournamentId, x.SquadId }).IsUnique();
                e.HasIndex(x => new { x.TournamentId, x.Status });
                e.HasOne(x => x.Tournament).WithMany(t => t.Entries).HasForeignKey(x => x.TournamentId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.Squad).WithMany().HasForeignKey(x => x.SquadId).OnDelete(DeleteBehavior.NoAction);
            });
            modelBuilder.Entity<ESPORTSNews.Models.Arena.ArenaEntryPlayer>(e =>
            {
                e.HasIndex(x => new { x.TournamentId, x.UserId }).IsUnique();
                e.HasIndex(x => x.UserId);
                e.HasOne(x => x.Entry).WithMany(y => y.Players).HasForeignKey(x => x.EntryId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            });
            modelBuilder.Entity<ESPORTSNews.Models.Arena.ArenaMatch>(e =>
            {
                e.HasIndex(x => new { x.TournamentId, x.Bracket, x.Round, x.Position }).IsUnique();
                e.HasIndex(x => x.Status);
                e.HasOne(x => x.Tournament).WithMany(t => t.Matches).HasForeignKey(x => x.TournamentId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.Entry1).WithMany().HasForeignKey(x => x.Entry1Id).OnDelete(DeleteBehavior.NoAction);
                e.HasOne(x => x.Entry2).WithMany().HasForeignKey(x => x.Entry2Id).OnDelete(DeleteBehavior.NoAction);
            });
            modelBuilder.Entity<ESPORTSNews.Models.Arena.ArenaScoreReport>(e =>
            {
                e.HasIndex(x => new { x.MatchId, x.EntryId });
                e.HasOne(x => x.Match).WithMany(m => m.Reports).HasForeignKey(x => x.MatchId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.ReportedBy).WithMany().HasForeignKey(x => x.ReportedById).OnDelete(DeleteBehavior.NoAction);
            });
            modelBuilder.Entity<ESPORTSNews.Models.Arena.ArenaBrGame>(e =>
            {
                e.HasIndex(x => new { x.TournamentId, x.No }).IsUnique();
                e.HasOne(x => x.Tournament).WithMany(t => t.BrGameList).HasForeignKey(x => x.TournamentId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<ESPORTSNews.Models.Arena.ArenaBrResult>(e =>
            {
                e.HasIndex(x => new { x.GameId, x.EntryId }).IsUnique();
                e.HasOne(x => x.Game).WithMany(g => g.Results).HasForeignKey(x => x.GameId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.Entry).WithMany().HasForeignKey(x => x.EntryId).OnDelete(DeleteBehavior.NoAction);
                e.HasOne(x => x.ReportedBy).WithMany().HasForeignKey(x => x.ReportedById).OnDelete(DeleteBehavior.NoAction);
            });
            modelBuilder.Entity<ESPORTSNews.Models.Arena.ArenaVetoStep>(e =>
            {
                e.HasIndex(x => new { x.MatchId, x.Step }).IsUnique();
                e.HasOne(x => x.Match).WithMany(m => m.Vetoes).HasForeignKey(x => x.MatchId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<ESPORTSNews.Models.Arena.ArenaPrediction>(e =>
            {
                e.HasIndex(x => new { x.MatchId, x.UserId }).IsUnique();
                e.HasOne(x => x.Match).WithMany(m => m.Predictions).HasForeignKey(x => x.MatchId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            });

            foreach (var entity in modelBuilder.Model.GetEntityTypes().Where(t =>
                         t.ClrType.Namespace == typeof(Game).Namespace || t.ClrType.Namespace == typeof(Post).Namespace
                         || t.ClrType.Namespace == typeof(ESPORTSNews.Models.News.NewsArticle).Namespace
                         || t.ClrType.Namespace == typeof(ESPORTSNews.Models.Pickem.Prediction).Namespace
                         || t.ClrType.Namespace == typeof(ESPORTSNews.Models.Reports.StreamDailyStat).Namespace
                         || t.ClrType.Namespace == typeof(ESPORTSNews.Models.Arena.Squad).Namespace))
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

        private static void ConfigureCommunity(ModelBuilder b)
        {
            b.Entity<CommunityEntity>(e =>
            {
                e.HasIndex(c => c.Slug).IsUnique();
                e.HasOne(c => c.Game).WithMany().HasForeignKey(c => c.GameId).OnDelete(DeleteBehavior.SetNull);
            });
            b.Entity<CommunityMember>(e =>
            {
                e.HasIndex(m => new { m.CommunityId, m.UserId }).IsUnique();
                e.HasIndex(m => m.UserId);
                e.HasOne(m => m.Community).WithMany(c => c.Members).HasForeignKey(m => m.CommunityId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(m => m.User).WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
            });
            b.Entity<Post>(e =>
            {
                e.HasIndex(p => new { p.CommunityId, p.IsHidden, p.LastActivityAt });
                e.HasIndex(p => p.CreatedAt);
                e.HasOne(p => p.Community).WithMany(c => c.Posts).HasForeignKey(p => p.CommunityId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(p => p.Author).WithMany().HasForeignKey(p => p.AuthorId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(p => p.Team).WithMany().HasForeignKey(p => p.TeamId).OnDelete(DeleteBehavior.SetNull);
                e.HasOne(p => p.Tournament).WithMany().HasForeignKey(p => p.TournamentId).OnDelete(DeleteBehavior.NoAction);
                e.HasOne(p => p.Match).WithMany().HasForeignKey(p => p.MatchId).OnDelete(DeleteBehavior.NoAction);
                e.HasOne(p => p.ArenaTournament).WithMany().HasForeignKey(p => p.ArenaTournamentId).OnDelete(DeleteBehavior.NoAction);
            });
            b.Entity<PostFollow>(e =>
            {
                e.HasIndex(f => new { f.PostId, f.UserId }).IsUnique();
                e.HasOne(f => f.Post).WithMany().HasForeignKey(f => f.PostId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(f => f.User).WithMany().HasForeignKey(f => f.UserId).OnDelete(DeleteBehavior.NoAction);
            });
            b.Entity<PostLike>(e =>
            {
                e.HasIndex(l => new { l.PostId, l.UserId }).IsUnique();
                e.HasOne(l => l.Post).WithMany().HasForeignKey(l => l.PostId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(l => l.User).WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.NoAction);
            });
            b.Entity<Comment>(e =>
            {
                e.HasIndex(c => new { c.PostId, c.CreatedAt });
                e.HasIndex(c => new { c.AuthorId, c.CreatedAt });
                e.HasOne(c => c.Post).WithMany(p => p.Comments).HasForeignKey(c => c.PostId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(c => c.Author).WithMany().HasForeignKey(c => c.AuthorId).OnDelete(DeleteBehavior.NoAction);
                e.HasOne(c => c.Parent).WithMany(c => c.Replies).HasForeignKey(c => c.ParentId).OnDelete(DeleteBehavior.NoAction);
            });
            b.Entity<CommentLike>(e =>
            {
                e.HasIndex(l => new { l.CommentId, l.UserId }).IsUnique();
                e.HasOne(l => l.Comment).WithMany().HasForeignKey(l => l.CommentId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(l => l.User).WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.NoAction);
            });
            b.Entity<Poll>(e =>
            {
                e.HasOne(p => p.Post).WithMany(p => p.Polls).HasForeignKey(p => p.PostId).OnDelete(DeleteBehavior.Cascade);
            });
            b.Entity<PollOption>(e =>
            {
                e.HasOne(o => o.Poll).WithMany(p => p.Options).HasForeignKey(o => o.PollId).OnDelete(DeleteBehavior.Cascade);
            });
            b.Entity<PollVote>(e =>
            {
                e.HasIndex(v => new { v.PollId, v.UserId }).IsUnique();
                e.HasOne(v => v.Poll).WithMany(p => p.Votes).HasForeignKey(v => v.PollId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(v => v.Option).WithMany().HasForeignKey(v => v.OptionId).OnDelete(DeleteBehavior.NoAction);
                e.HasOne(v => v.User).WithMany().HasForeignKey(v => v.UserId).OnDelete(DeleteBehavior.NoAction);
            });
            b.Entity<Report>(e =>
            {
                e.HasIndex(r => new { r.ResolvedAt, r.CreatedAt });
                e.HasOne(r => r.Reporter).WithMany().HasForeignKey(r => r.ReporterId).OnDelete(DeleteBehavior.Cascade);
            });

            b.Entity<RoleAudit>(e =>
            {
                e.HasIndex(a => new { a.UserId, a.CreatedAt });
                e.HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(a => a.ChangedBy).WithMany().HasForeignKey(a => a.ChangedById).OnDelete(DeleteBehavior.NoAction);
            });

            b.Entity<ContactMessage>(e =>
            {
                e.HasIndex(m => new { m.Status, m.CreatedAt });
                e.HasIndex(m => new { m.SenderHash, m.CreatedAt });
                e.HasOne(m => m.User).WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.SetNull);
                e.HasOne(m => m.ReviewedBy).WithMany().HasForeignKey(m => m.ReviewedById).OnDelete(DeleteBehavior.NoAction);
            });
        }
    }
}
