using ESPORTSNews.Data;
using ESPORTSNews.Models;
using ESPORTSNews.Models.Arena;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Models.Pickem;
using ESPORTSNews.Services.Live;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ESPORTSNews.Services.Pickem
{
    public enum LeaderboardPeriod { Week, Month, All }

    public record LeaderboardRow(int Rank, int UserId, string Username, int Points, string Level);

    public record PickemLevel(string Name, int MinPoints, int? NextAt);

    public record PickemBadge(string Icon, string Name, string Description, bool Earned);

    public class PickemProfile
    {
        public User User { get; set; } = null!;
        public PickemLevel Level { get; set; } = null!;
        public int Total { get; set; }
        public int Correct { get; set; }
        public int Wrong { get; set; }
        public int Pending { get; set; }
        public int ExactScores { get; set; }
        public int RewardedComments { get; set; }
        public double Accuracy => Correct + Wrong == 0 ? 0 : (double)Correct / (Correct + Wrong);
        public int? WeekRank { get; set; }
        public List<PickemBadge> Badges { get; set; } = new();
        public int ArenaWins { get; set; }
        public int ArenaTitles { get; set; }
        public List<Prediction> Recent { get; set; } = new();
        public List<PointTransaction> Transactions { get; set; } = new();
    }

    /// <summary>
    /// Pick'em tahmin ligi ve sadakat puanları (Faz 8).
    /// Kurallar: tahmin yalnızca maç başlamadan önce yapılır/değiştirilir; sonuç PandaScore'dan gelince puanlar dağıtılır.
    /// Puanlar yalnızca katılımla kazanılır; satın alınamaz, devredilemez, paraya çevrilemez.
    /// </summary>
    public class PickemService
    {
        private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

        public static readonly PickemLevel[] Levels =
        {
            new(L.Key("Çaylak"), 0, 100), new(L.Key("Amatör"), 100, 300), new(L.Key("Yarı Profesyonel"), 300, 750),
            new(L.Key("Profesyonel"), 750, 1500), new(L.Key("Usta"), 1500, 3000), new(L.Key("Efsane"), 3000, null)
        };

        private readonly AppDbContext _db;
        private readonly PickemOptions _options;
        private readonly LiveNotifier _notifier;
        private readonly ILogger<PickemService> _logger;

        public PickemService(AppDbContext db, IOptions<PickemOptions> options, LiveNotifier notifier, ILogger<PickemService> logger)
        {
            _db = db;
            _options = options.Value;
            _notifier = notifier;
            _logger = logger;
        }

        public PickemOptions Options => _options;

        public static PickemLevel LevelFor(int points) => Levels.Last(l => points >= l.MinPoints);

        /// <summary>Maç tahmine açık mı: henüz başlamamış, saati belli ve saati geçmemiş.</summary>
        public static bool IsOpen(Match m, DateTime now) =>
            m.Status == MatchStatus.Upcoming && m.ScheduledAt != null && m.ScheduledAt > now && m.Opponents.Count == 2;

        /// <summary>Bo3 için 2-0 / 2-1, Bo5 için 3-0 / 3-1 / 3-2 gibi geçerli seri skorları (kazanan tarafından).</summary>
        public static IEnumerable<(int Win, int Lose)> ValidScores(int? bestOf)
        {
            if (bestOf is not >= 3) yield break;
            var need = bestOf.Value / 2 + 1;
            for (var lose = 0; lose < need; lose++) yield return (need, lose);
        }

        public IQueryable<Match> OpenMatchesQuery(DateTime now, string? game)
        {
            var until = now.AddDays(_options.OpenDaysAhead);
            var q = _db.Matches.AsNoTracking()
                .Include(m => m.Tournament).ThenInclude(t => t.Game)
                .Include(m => m.Opponents).ThenInclude(o => o.Team)
                .Where(m => m.Status == MatchStatus.Upcoming && m.ScheduledAt > now && m.ScheduledAt <= until && m.Opponents.Count == 2);
            if (!string.IsNullOrEmpty(game)) q = q.Where(m => m.Tournament.Game.Slug == game);
            return q.OrderBy(m => m.ScheduledAt);
        }

        /// <summary>Tahmini kaydeder ya da günceller. Hata varsa Türkçe mesaj döner.</summary>
        public async Task<string?> SubmitAsync(int userId, int matchId, int winnerTeamId, int? loserScore, CancellationToken ct)
        {
            if (!_options.Enabled) return L.T("Tahmin ligi şu an kapalı.");
            var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (user == null) return L.T("Giriş yapmalısın.");
            if (user.PickemBanned) return L.T("Hesabın tahmin liginden çıkarıldı. Bir hata olduğunu düşünüyorsan İletişim sayfasından yaz.");
            var wait = NewAccountBlock(user);
            if (wait != null) return wait;

            var match = await _db.Matches.Include(m => m.Opponents).FirstOrDefaultAsync(m => m.Id == matchId, ct);
            if (match == null) return L.T("Maç bulunamadı.");
            if (!IsOpen(match, DateTime.UtcNow)) return L.T("Bu maç için tahminler kapandı.");
            var sides = match.Opponents.OrderBy(o => o.Position).ToList();
            var winner = sides.FirstOrDefault(o => o.TeamId == winnerTeamId);
            if (winner == null) return L.T("Geçersiz takım seçimi.");

            int? scoreA = null, scoreB = null;
            if (loserScore != null)
            {
                var valid = ValidScores(match.BestOf).FirstOrDefault(s => s.Lose == loserScore);
                if (valid == default) return L.T("Geçersiz skor tahmini.");
                var winnerIsA = winner.Position == sides[0].Position;
                scoreA = winnerIsA ? valid.Win : valid.Lose;
                scoreB = winnerIsA ? valid.Lose : valid.Win;
            }

            var now = DateTime.UtcNow;
            var p = await _db.Predictions.FirstOrDefaultAsync(x => x.UserId == userId && x.MatchId == matchId, ct);
            if (p == null)
            {
                p = new Prediction { UserId = userId, MatchId = matchId, CreatedAt = now };
                _db.Predictions.Add(p);
            }
            p.PredictedWinnerTeamId = winnerTeamId;
            p.PredictedScoreA = scoreA;
            p.PredictedScoreB = scoreB;
            p.UpdatedAt = now;
            await _db.SaveChangesAsync(ct);
            return null;
        }

        public async Task<bool> RemoveAsync(int userId, int matchId, CancellationToken ct)
        {
            var p = await _db.Predictions.Include(x => x.Match).ThenInclude(m => m.Opponents)
                .FirstOrDefaultAsync(x => x.UserId == userId && x.MatchId == matchId, ct);
            if (p == null || !IsOpen(p.Match, DateTime.UtcNow)) return false;
            _db.Predictions.Remove(p);
            await _db.SaveChangesAsync(ct);
            return true;
        }

        /// <summary>Biten ya da iptal edilen maçların bekleyen tahminlerini sonuçlandırır. Senkron işinden sonra çağrılır.</summary>
        public async Task<int> SettleAsync(CancellationToken ct)
        {
            var pending = await _db.Predictions
                .Include(p => p.Match).ThenInclude(m => m.Opponents).ThenInclude(o => o.Team)
                .Where(p => p.Status == PredictionStatus.Pending
                            && (p.Match.Status == MatchStatus.Finished || p.Match.Status == MatchStatus.Canceled))
                .OrderBy(p => p.Match.EndAt ?? p.Match.ScheduledAt).ThenBy(p => p.Id)
                .Take(2000)
                .ToListAsync(ct);
            if (pending.Count == 0) return 0;

            var now = DateTime.UtcNow;
            var userIds = pending.Select(p => p.UserId).Distinct().ToList();
            var users = await _db.Users.Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, ct);
            var notifications = new List<Notification>();

            foreach (var p in pending)
            {
                var m = p.Match;
                var user = users[p.UserId];
                var sides = m.Opponents.OrderBy(o => o.Position).ToList();
                var vs = string.Join(" vs ", sides.Select(o => o.Team.Acronym ?? o.Team.Name));
                p.SettledAt = now;

                if (m.Status == MatchStatus.Canceled || m.WinnerTeamId == null)
                {
                    p.Status = PredictionStatus.Void;
                    continue;
                }

                if (p.PredictedWinnerTeamId == m.WinnerTeamId)
                {
                    p.Status = PredictionStatus.Correct;
                    var points = Award(user, _options.CorrectWinnerPoints, PointReason.CorrectWinner, $"prediction:{p.Id}", vs);
                    var exact = p.PredictedScoreA != null && sides.Count == 2
                                && p.PredictedScoreA == sides[0].Score && p.PredictedScoreB == sides[1].Score;
                    if (exact) points += Award(user, _options.ExactScorePoints, PointReason.ExactScore, $"prediction:{p.Id}", vs);

                    user.PredictionStreak++;
                    user.BestPredictionStreak = Math.Max(user.BestPredictionStreak, user.PredictionStreak);
                    if (user.PredictionStreak % 3 == 0)
                    {
                        var bonus = Math.Min(_options.StreakBonusStep * (user.PredictionStreak / 3), _options.StreakBonusMax);
                        points += Award(user, bonus, PointReason.StreakBonus, $"prediction:{p.Id}", L.For(user.PreferredLanguage, "{0}'li seri", user.PredictionStreak));
                    }
                    p.PointsAwarded = points;
                    var lang = user.PreferredLanguage;
                    notifications.Add(Note(p, L.For(lang, "Tahminin tuttu: {0} (+{1} puan)", vs, points),
                        exact ? L.For(lang, "Skoru da tam bildin!") : user.PredictionStreak >= 3 ? L.For(lang, "{0} maçlık seri", user.PredictionStreak) : null));
                }
                else
                {
                    p.Status = PredictionStatus.Wrong;
                    user.PredictionStreak = 0;
                    notifications.Add(Note(p, L.For(user.PreferredLanguage, "Tahminin tutmadı: {0}", vs), L.For(user.PreferredLanguage, "Seri sıfırlandı. Bir sonraki maçta şansını dene.")));
                }
            }

            _db.Notifications.AddRange(notifications);
            await _db.SaveChangesAsync(ct);

            foreach (var n in notifications)
            {
                var unread = await _db.Notifications.CountAsync(x => x.UserId == n.UserId && x.ReadAt == null, ct);
                await _notifier.NotifyUserAsync(n.UserId, new { n.Id, n.Title, n.Body, n.Url, type = n.Type.ToString(), unread }, ct);
            }
            _logger.LogInformation("Pick'em: {Count} tahmin sonuçlandırıldı.", pending.Count);
            return pending.Count;
        }

        /// <summary>
        /// Maç başlamadan ~45 dk önce, favori takımı oynayan ve henüz tahmin yapmamış üyelere "tahmin kapanıyor" hatırlatması (Faz 9).
        /// Her maç için bir kez (Match.PickemRemindedAt).
        /// </summary>
        public async Task<int> RemindAsync(CancellationToken ct)
        {
            if (!_options.Enabled) return 0;
            var now = DateTime.UtcNow;
            var soon = now.AddMinutes(45);
            var matches = await _db.Matches
                .Include(m => m.Opponents).ThenInclude(o => o.Team)
                .Where(m => m.Status == MatchStatus.Upcoming && m.PickemRemindedAt == null
                            && m.ScheduledAt > now.AddMinutes(5) && m.ScheduledAt <= soon && m.Opponents.Count == 2)
                .ToListAsync(ct);
            if (matches.Count == 0) return 0;

            var created = new List<Notification>();
            foreach (var m in matches)
            {
                m.PickemRemindedAt = now;
                var teamIds = m.Opponents.Select(o => o.TeamId).ToList();
                var users = await _db.FavoriteTeams.Where(f => teamIds.Contains(f.TeamId))
                    .Select(f => f.UserId).Distinct()
                    .Where(u => !_db.Predictions.Any(p => p.UserId == u && p.MatchId == m.Id)
                                && !_db.Users.Any(x => x.Id == u && x.PickemBanned))
                    .ToListAsync(ct);
                var langs = await _db.Users.Where(x => users.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.PreferredLanguage, ct);
                var sides = m.Opponents.OrderBy(o => o.Position).ToList();
                var vs = string.Join(" vs ", sides.Select(o => o.Team.Acronym ?? o.Team.Name));
                var minutes = (int)Math.Round((m.ScheduledAt!.Value - now).TotalMinutes);
                foreach (var u in users)
                {
                    var n = new Notification
                    {
                        UserId = u, Type = NotificationType.PickemReminder, MatchId = m.Id,
                        Title = L.For(langs.GetValueOrDefault(u), "Tahmin kapanıyor: {0}", vs),
                        Body = L.For(langs.GetValueOrDefault(u), "Maç yaklaşık {0} dakika sonra başlıyor. Kazananı seç, puan kazan.", minutes),
                        Url = $"/Tahmin#mac-{m.Id}"
                    };
                    _db.Notifications.Add(n);
                    created.Add(n);
                }
            }
            await _db.SaveChangesAsync(ct);
            foreach (var n in created)
            {
                var unread = await _db.Notifications.CountAsync(x => x.UserId == n.UserId && x.ReadAt == null, ct);
                await _notifier.NotifyUserAsync(n.UserId, new { n.Id, n.Title, n.Body, n.Url, type = n.Type.ToString(), unread }, ct);
            }
            return created.Count;
        }

        private static Notification Note(Prediction p, string title, string? body) => new()
        {
            UserId = p.UserId, Type = NotificationType.PickemResult, MatchId = p.MatchId,
            Title = title.Length > 200 ? title[..200] : title, Body = body, Url = "/Tahmin/Tahminlerim"
        };

        /// <summary>Deftere puan yazar ve önbellek toplamı günceller (SaveChanges çağıran yapar).</summary>
        private int Award(User user, int amount, PointReason reason, string refId, string? note)
        {
            if (amount == 0) return 0;
            _db.PointTransactions.Add(new PointTransaction { UserId = user.Id, Amount = amount, Reason = reason, RefId = refId, Note = note });
            user.LoyaltyPoints += amount;
            return amount;
        }

        /// <summary>Toplulukta yazılan yorum için puan (günlük üst sınırlı). Hata olursa yorumu engellemez.</summary>
        public async Task AwardCommentAsync(int userId, int commentId, CancellationToken ct)
        {
            if (!_options.Enabled || _options.CommentPoints <= 0) return;
            try
            {
                var since = DateTime.UtcNow.AddHours(-24);
                var today = await _db.PointTransactions
                    .Where(t => t.UserId == userId && t.Reason == PointReason.CommunityComment && t.CreatedAt >= since)
                    .SumAsync(t => (int?)t.Amount, ct) ?? 0;
                var amount = Math.Min(_options.CommentPoints, _options.CommentDailyCap - today);
                if (amount <= 0) return;
                var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
                if (user == null || user.PickemBanned) return;
                Award(user, amount, PointReason.CommunityComment, $"comment:{commentId}", null);
                await _db.SaveChangesAsync(ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Yorum puanı yazılamadı (kullanıcı {UserId}, yorum {CommentId}).", userId, commentId);
            }
        }

        /// <summary>Yönetici düzeltmesi (artı ya da eksi). Not zorunludur, denetim için saklanır.</summary>
        public async Task<string?> AdjustAsync(int userId, int amount, string note, int adminId, CancellationToken ct)
        {
            if (amount == 0 || Math.Abs(amount) > 10000) return "Geçersiz miktar.";
            if (string.IsNullOrWhiteSpace(note)) return "Açıklama yazmalısın.";
            var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (user == null) return "Kullanıcı bulunamadı.";
            _db.PointTransactions.Add(new PointTransaction
            {
                UserId = userId, Amount = amount, Reason = PointReason.AdminAdjustment,
                RefId = $"admin:{Guid.NewGuid():N}"[..32], Note = note.Trim()[..Math.Min(note.Trim().Length, 200)], CreatedById = adminId
            });
            user.LoyaltyPoints += amount;
            await _db.SaveChangesAsync(ct);
            return null;
        }

        public static DateTime PeriodStartUtc(LeaderboardPeriod period, DateTime utcNow)
        {
            var local = TimeZoneInfo.ConvertTimeFromUtc(utcNow, Istanbul).Date;
            DateTime start = period switch
            {
                LeaderboardPeriod.Week => local.AddDays(-(((int)local.DayOfWeek + 6) % 7)),
                LeaderboardPeriod.Month => new DateTime(local.Year, local.Month, 1),
                _ => DateTime.MinValue
            };
            return start == DateTime.MinValue ? DateTime.MinValue
                : TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(start, DateTimeKind.Unspecified), Istanbul);
        }

        public async Task<List<LeaderboardRow>> LeaderboardAsync(LeaderboardPeriod period, int take, CancellationToken ct)
        {
            var since = PeriodStartUtc(period, DateTime.UtcNow);
            var rows = await _db.PointTransactions.AsNoTracking()
                .Where(t => t.CreatedAt >= since && !t.User.PickemBanned)
                .GroupBy(t => new { t.UserId, t.User.Username })
                .Select(g => new { g.Key.UserId, g.Key.Username, Points = g.Sum(t => t.Amount) })
                .Where(x => x.Points > 0)
                .OrderByDescending(x => x.Points).ThenBy(x => x.Username)
                .Take(take)
                .ToListAsync(ct);
            var totals = period == LeaderboardPeriod.All ? null
                : await _db.Users.AsNoTracking().Where(u => rows.Select(r => r.UserId).Contains(u.Id))
                    .ToDictionaryAsync(u => u.Id, u => u.LoyaltyPoints, ct);

            var list = new List<LeaderboardRow>();
            int rank = 0, prevPoints = int.MinValue;
            for (var i = 0; i < rows.Count; i++)
            {
                if (rows[i].Points != prevPoints) { rank = i + 1; prevPoints = rows[i].Points; }
                var levelPoints = totals?.GetValueOrDefault(rows[i].UserId) ?? rows[i].Points;
                list.Add(new LeaderboardRow(rank, rows[i].UserId, rows[i].Username, rows[i].Points, LevelFor(levelPoints).Name));
            }
            return list;
        }

        public async Task<PickemProfile?> ProfileAsync(int userId, CancellationToken ct)
        {
            var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (user == null) return null;
            var stats = await _db.Predictions.Where(p => p.UserId == userId)
                .GroupBy(p => p.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
            int Count(PredictionStatus s) => stats.FirstOrDefault(x => x.Key == s)?.Count ?? 0;

            var profile = new PickemProfile
            {
                User = user,
                Level = LevelFor(user.LoyaltyPoints),
                Total = stats.Sum(x => x.Count),
                Correct = Count(PredictionStatus.Correct),
                Wrong = Count(PredictionStatus.Wrong),
                Pending = Count(PredictionStatus.Pending),
                ExactScores = await _db.PointTransactions.CountAsync(t => t.UserId == userId && t.Reason == PointReason.ExactScore, ct),
                RewardedComments = await _db.PointTransactions.CountAsync(t => t.UserId == userId && t.Reason == PointReason.CommunityComment, ct),
                Recent = await _db.Predictions.AsNoTracking().Where(p => p.UserId == userId)
                    .Include(p => p.Match).ThenInclude(m => m.Tournament)
                    .Include(p => p.Match).ThenInclude(m => m.Opponents).ThenInclude(o => o.Team)
                    .OrderByDescending(p => p.Match.ScheduledAt).Take(30).AsSplitQuery().ToListAsync(ct),
                Transactions = await _db.PointTransactions.AsNoTracking().Where(t => t.UserId == userId)
                    .OrderByDescending(t => t.CreatedAt).Take(20).ToListAsync(ct)
            };
            var week = await LeaderboardAsync(LeaderboardPeriod.Week, 500, ct);
            profile.WeekRank = week.FirstOrDefault(r => r.UserId == userId)?.Rank;
            profile.Badges = new List<PickemBadge>
            {
                new("🎯", L.T("İlk tahmin"), L.T("İlk tahminini yaptın."), profile.Total >= 1),
                new("🔥", L.T("Isındı"), L.T("10 tahmin sonuçlandı."), profile.Correct + profile.Wrong >= 10),
                new("🔮", L.T("Kahin"), L.T("5 maçın skorunu tam bildin."), profile.ExactScores >= 5),
                new("⚡", L.T("Seri ustası"), L.T("Art arda 5 doğru tahmin."), user.BestPredictionStreak >= 5),
                new("🏟", L.T("Sadık taraftar"), L.T("50 tahmin yaptın."), profile.Total >= 50),
                new("💬", L.T("Topluluğun sesi"), L.T("Topluluğa 20 yorumla katkı."), profile.RewardedComments >= 20),
                new("👑", L.T("Efsane"), L.T("3000 sadakat puanı."), user.LoyaltyPoints >= 3000)
            };

            // Arena (topluluk turnuvaları) rozetleri: puanlı ya da puansız fark etmez, sonuçlardan hesaplanır.
            var myEntries = _db.ArenaEntryPlayers.Where(p => p.UserId == userId).Select(p => p.EntryId);
            var played = await _db.ArenaMatches.CountAsync(m => m.Status == ArenaMatchStatus.Completed && !m.IsBye
                && ((m.Entry1Id != null && myEntries.Contains(m.Entry1Id.Value)) || (m.Entry2Id != null && myEntries.Contains(m.Entry2Id.Value))), ct);
            var wins = await _db.ArenaMatches.CountAsync(m => m.Status == ArenaMatchStatus.Completed && !m.IsBye
                && m.WinnerEntryId != null && myEntries.Contains(m.WinnerEntryId.Value), ct);
            var titles = await _db.ArenaTournaments.CountAsync(t => t.Status == ArenaTournamentStatus.Finished
                && t.ChampionEntryId != null && myEntries.Contains(t.ChampionEntryId.Value), ct);
            var arenaCorrect = await _db.ArenaPredictions.CountAsync(p => p.UserId == userId && p.IsCorrect == true, ct);
            var clipWins = await _db.Clips.CountAsync(c => c.UserId == userId && c.Rank == 1 && c.HiddenAt == null, ct);
            var quizWins = await _db.QuizResults.CountAsync(r => r.UserId == userId && r.Rank == 1, ct);
            var quizNights = await _db.QuizResults.CountAsync(r => r.UserId == userId, ct);
            var watchParties = await _db.WatchPresences.CountAsync(r => r.UserId == userId && r.Qualified, ct);
            // Faz 11a-2: sezon finali oynayan ve kazanan oyuncular (kadroda yer alan, yedekler dahil).
            var finalIds = _db.ArenaSeasons.Where(x => x.FinalTournamentId != null).Select(x => x.FinalTournamentId!.Value);
            var seasonFinals = await _db.ArenaEntryPlayers.CountAsync(p => p.UserId == userId && finalIds.Contains(p.TournamentId)
                && p.Entry.Status == ArenaEntryStatus.Registered && p.Entry.Tournament.Status >= ArenaTournamentStatus.Running
                && p.Entry.Tournament.Status != ArenaTournamentStatus.Cancelled, ct);
            var seasonTitles = await _db.ArenaTournaments.CountAsync(t => finalIds.Contains(t.Id) && t.Status == ArenaTournamentStatus.Finished
                && t.ChampionEntryId != null && t.Entries.Any(e => e.Id == t.ChampionEntryId && e.Players.Any(p => p.UserId == userId)), ct);
            profile.ArenaWins = wins;
            profile.ArenaTitles = titles;
            profile.Badges.AddRange(new[]
            {
                new PickemBadge("🎮", L.T("Arenaya çıktı"), L.T("Bir topluluk turnuvasında maç oynadın."), played >= 1),
                new PickemBadge("⚔", L.T("İlk galibiyet"), L.T("Topluluk turnuvasında ilk maçını kazandın."), wins >= 1),
                new PickemBadge("🛡", L.T("Arena savaşçısı"), L.T("Topluluk turnuvalarında 10 maç kazandın."), wins >= 10),
                new PickemBadge("🏆", L.T("Şampiyon"), L.T("Bir topluluk turnuvasını kazandın."), titles >= 1),
                new PickemBadge("💎", L.T("Hanedan"), L.T("3 topluluk turnuvası kazandın."), titles >= 3),
                new PickemBadge("🔭", L.T("Arena kahini"), L.T("Topluluk turnuvalarında 10 doğru tahmin."), arenaCorrect >= 10),
                new PickemBadge("🏅", L.T("Sezon finalisti"), L.T("Bir sezon finalinde oynadın."), seasonFinals >= 1),
                new PickemBadge("👑", L.T("Sezon şampiyonu"), L.T("Bir sezon finalini kazandın."), seasonTitles >= 1),
                new PickemBadge("🎬", L.T("Haftanın klibi"), L.T("Klibin haftanın klibi seçildi."), clipWins >= 1),
                new PickemBadge("🧠", L.T("Quiz şampiyonu"), L.T("Bir quiz gecesini birinci bitirdin."), quizWins >= 1),
                new PickemBadge("❓", L.T("Quiz müdavimi"), L.T("5 quiz gecesine katıldın."), quizNights >= 5),
                new PickemBadge("📺", L.T("Ortak yayın izleyicisi"), L.T("Bir ortak yayına katıldın."), watchParties >= 1),
                new PickemBadge("🍿", L.T("Müdavim izleyici"), L.T("5 ortak yayına katıldın."), watchParties >= 5)
            });

            // Turnuva ağacı tahmini rozetleri (Faz 11a-1).
            var brackets = await _db.BracketEntries.Where(e => e.UserId == userId)
                .Select(e => new { e.Rank, e.ChampionCorrect, e.Correct, e.Total }).ToListAsync(ct);
            profile.Badges.AddRange(new[]
            {
                new PickemBadge("🌳", L.T("Ağaç ustası"), L.T("Bir turnuva ağacı tahmininde ilk 3'e girdin."), brackets.Any(e => e.Rank <= 3 && e.Correct > 0)),
                new PickemBadge("👁", L.T("Şampiyonu bildi"), L.T("Ağaç tahmininde turnuvanın şampiyonunu baştan bildin."), brackets.Any(e => e.ChampionCorrect))
            });
            return profile;
        }

        /// <summary>Hesap henüz yeniyse tahmin açılana kadar kalan süre; değilse null.</summary>
        public static TimeSpan? NewAccountWait(User user, int hours, DateTime nowUtc)
        {
            if (hours <= 0) return null;
            var until = user.EnrollmentDate.AddHours(hours);
            return until > nowUtc ? until - nowUtc : null;
        }

        /// <summary>Yeni hesap kısıtı mesajı (kullanıcının dilinde).</summary>
        public static string NewAccountMessage(TimeSpan left, int hours)
        {
            var h = (int)left.TotalHours;
            var m = (int)Math.Ceiling(left.TotalMinutes - h * 60);
            if (m >= 60) { h++; m = 0; }
            var dur = h > 0 ? L.T("{0} sa {1} dk", h, m) : L.T("{0} dk", Math.Max(1, m));
            return L.T("Yeni hesaplar kayıttan sonraki ilk {0} saat tahmin yapamaz. Kalan süre: {1}.", hours, dur);
        }

        /// <summary>Kullanıcı için yeni hesap kısıtı mesajı ya da null.</summary>
        public string? NewAccountBlock(User user)
        {
            var left = NewAccountWait(user, _options.NewAccountWaitHours, DateTime.UtcNow);
            return left == null ? null : NewAccountMessage(left.Value, _options.NewAccountWaitHours);
        }

        public static string ReasonName(PointReason r) => r switch
        {
            PointReason.CorrectWinner => L.T("Doğru tahmin"),
            PointReason.ExactScore => L.T("Skor tam isabet"),
            PointReason.StreakBonus => L.T("Seri bonusu"),
            PointReason.CommunityComment => L.T("Topluluk yorumu"),
            PointReason.AdminAdjustment => L.T("Yönetici düzeltmesi"),
            PointReason.ClipOfWeek => L.T("Haftanın klibi"),
            PointReason.QuizNight => L.T("Quiz gecesi"),
            PointReason.WatchParty => L.T("Ortak yayın"),
            PointReason.WatchPrediction => L.T("Ortak yayın tahmini"),
            PointReason.ArenaWin => L.T("Arena galibiyeti"),
            PointReason.ArenaChampion => L.T("Arena şampiyonluğu"),
            PointReason.ArenaPrediction => L.T("Arena tahmin kazancı"),
            PointReason.ArenaPredictionStake => L.T("Arena tahmin ücreti"),
            PointReason.ArenaPredictionRefund => L.T("Arena tahmin iadesi"),
            PointReason.BracketChallenge => L.T("Ağaç tahmini"),
            _ => r.ToString()
        };
    }
}
