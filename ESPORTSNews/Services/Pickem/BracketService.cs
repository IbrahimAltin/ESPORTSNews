using ESPORTSNews.Data;
using ESPORTSNews.Models;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Models.Pickem;
using ESPORTSNews.Services.Live;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ESPORTSNews.Services.Pickem
{
    /// <summary>Ağaçtaki bir maç ve konumu (görünüm ve puanlama için).</summary>
    public class BracketNode
    {
        public Match Match { get; set; } = null!;
        /// <summary>Ağacın başından uzaklık (ilk maçlar 1).</summary>
        public int Depth { get; set; }
        /// <summary>Alt ağaç (çift elemede kaybedenlerin yolu).</summary>
        public bool Lower { get; set; }
        /// <summary>Kendi ağacındaki tur sırası (1'den).</summary>
        public int Column { get; set; }
        /// <summary>Doğru tahminin puanı.</summary>
        public int Points { get; set; }
        /// <summary>Takımı baştan belli olan yerler (önceki maçtan gelmeyenler).</summary>
        public List<Team> Fixed { get; set; } = new();
        public bool IsFinal { get; set; }
    }

    public class BracketModel
    {
        public Tournament Tournament { get; set; } = null!;
        public List<BracketNode> Nodes { get; set; } = new();
        public DateTime? LocksAt { get; set; }
        public bool Locked { get; set; }
        /// <summary>Tahmine açılabilmesi için ilk maçların takımları belli olmalı.</summary>
        public bool Ready { get; set; }
        public bool Finished { get; set; }
        public int MaxPoints => Nodes.Sum(n => n.Points);
        public BracketNode? Final => Nodes.FirstOrDefault(n => n.IsFinal);
    }

    public record BracketRow(int UserId, string Username, int Points, int Correct, int Picks, bool ChampionCorrect, int Rank);

    /// <summary>
    /// Turnuva ağacı tahmini (Faz 11a-1). Ağaç PandaScore'dan gelir (EsportsSyncService.SyncBracketsAsync).
    /// Üye ağacın ilk maçı başlamadan bütün eleme maçlarının kazananını seçer; sonraki turların takımları kendi
    /// seçimlerinden türetilir. Doğru tahmin edilen her maç, turu ilerledikçe artan puan getirir (10, 20, 40, 80).
    /// Bütün maçlar bitince puanlar sadakat puanı olarak yazılır. Para, bahis ya da puan satın alma yoktur.
    /// </summary>
    public class BracketService
    {
        public const int BasePoints = 10;
        public const int MaxMatchPoints = 80;

        private readonly AppDbContext _db;
        private readonly PickemOptions _options;
        private readonly PickemService _pickem;
        private readonly LiveNotifier _notifier;
        private readonly ILogger<BracketService> _logger;

        public BracketService(AppDbContext db, IOptions<PickemOptions> options, PickemService pickem, LiveNotifier notifier, ILogger<BracketService> logger)
        {
            _db = db;
            _options = options.Value;
            _pickem = pickem;
            _notifier = notifier;
            _logger = logger;
        }

        public static int PointsFor(int depth) => Math.Min(MaxMatchPoints, BasePoints * (1 << Math.Clamp(depth - 1, 0, 10)));

        /// <summary>Ağacı kurar: derinlik, alt/üst ağaç, sütun, puan, baştan belli takımlar, kilit zamanı.</summary>
        public static BracketModel Build(Tournament t, List<Match> matches, DateTime now)
        {
            var byId = matches.ToDictionary(m => m.Id);
            var nodes = new Dictionary<int, BracketNode>();
            BracketNode Node(Match m, int guard = 0)
            {
                if (nodes.TryGetValue(m.Id, out var n)) return n;
                var prevs = Prevs(m).Where(p => byId.ContainsKey(p.Id)).ToList();
                var ps = guard > 64 ? new List<BracketNode>() : prevs.Select(p => Node(byId[p.Id], guard + 1)).ToList();
                n = new BracketNode
                {
                    Match = m,
                    Depth = ps.Count == 0 ? 1 : ps.Max(x => x.Depth) + 1,
                    Lower = prevs.Any(p => p.Loser) || (ps.Count > 0 && ps.All(x => x.Lower))
                };
                nodes[m.Id] = n;
                return n;
            }
            foreach (var m in matches) Node(m);

            // Sütunlar: her ağaçta derinliğe göre sırayla.
            foreach (var side in new[] { false, true })
            {
                var depths = nodes.Values.Where(n => n.Lower == side).Select(n => n.Depth).Distinct().OrderBy(d => d).ToList();
                foreach (var n in nodes.Values.Where(n => n.Lower == side)) n.Column = depths.IndexOf(n.Depth) + 1;
            }
            // Final: hiçbir maça kazanan göndermeyen üst ağaç maçı (en derin olan).
            var feeds = matches.SelectMany(m => Prevs(m)).Where(p => !p.Loser).Select(p => p.Id).ToHashSet();
            var final = nodes.Values.Where(n => !n.Lower && !feeds.Contains(n.Match.Id)).OrderByDescending(n => n.Depth).FirstOrDefault();
            if (final != null) final.IsFinal = true;

            foreach (var n in nodes.Values)
            {
                // Alt ağaçta tur sayısı iki katına yakındır; puanı üst ağaçla dengelemek için sütun yarıya iner.
                var level = n.Lower ? (n.Column + 1) / 2 + 1 : n.Column;
                n.Points = PointsFor(n.IsFinal ? Math.Max(level, nodes.Values.Where(x => !x.Lower).Max(x => x.Column)) : level);
                var prevCount = Prevs(n.Match).Count(p => byId.ContainsKey(p.Id));
                var fromPrev = Prevs(n.Match).Where(p => byId.TryGetValue(p.Id, out _))
                    .Select(p => ActualOut(byId[p.Id], p.Loser)).Where(x => x != null).ToHashSet();
                n.Fixed = n.Match.Opponents.OrderBy(o => o.Position).Where(o => !fromPrev.Contains(o.TeamId))
                    .Select(o => o.Team).Take(2 - prevCount).ToList();
            }

            var list = nodes.Values.OrderBy(n => n.Lower).ThenBy(n => n.Column).ThenBy(n => n.Match.ScheduledAt ?? n.Match.BeginAt).ThenBy(n => n.Match.Id).ToList();
            var starts = matches.Select(m => m.BeginAt ?? m.ScheduledAt).Where(x => x != null).Select(x => x!.Value).ToList();
            var model = new BracketModel
            {
                Tournament = t,
                Nodes = list,
                LocksAt = starts.Count == 0 ? null : starts.Min(),
                Finished = matches.Count > 0 && matches.All(m => m.Status is MatchStatus.Finished or MatchStatus.Canceled)
            };
            model.Locked = matches.Any(m => m.Status != MatchStatus.Upcoming && m.Status != MatchStatus.Postponed)
                           || (model.LocksAt != null && model.LocksAt <= now);
            model.Ready = list.Count >= 3 && list.All(n => n.Fixed.Count + Prevs(n.Match).Count(p => byId.ContainsKey(p.Id)) == 2);
            return model;
        }

        public static IEnumerable<(int Id, bool Loser)> Prevs(Match m)
        {
            if (m.BracketPrev1Id != null) yield return (m.BracketPrev1Id.Value, m.BracketPrev1Loser);
            if (m.BracketPrev2Id != null) yield return (m.BracketPrev2Id.Value, m.BracketPrev2Loser);
        }

        /// <summary>Biten maçtan çıkan takım (kazanan ya da kaybeden).</summary>
        private static int? ActualOut(Match m, bool loser)
        {
            if (m.Status != MatchStatus.Finished || m.WinnerTeamId == null) return null;
            if (!loser) return m.WinnerTeamId;
            return m.Opponents.Select(o => (int?)o.TeamId).FirstOrDefault(id => id != m.WinnerTeamId);
        }

        /// <summary>
        /// Üyenin seçimlerine göre her maçın iki adayı. Seçim aday değilse ya da önceki maç seçilmemişse yer boş kalır.
        /// Geçersiz seçimler <paramref name="picks"/> içinden silinir.
        /// </summary>
        public static Dictionary<int, List<int>> Candidates(BracketModel b, Dictionary<int, int> picks)
        {
            var result = new Dictionary<int, List<int>>();
            var ids = b.Nodes.ToDictionary(n => n.Match.Id);
            foreach (var n in b.Nodes.OrderBy(n => n.Depth))
            {
                var c = n.Fixed.Select(t => t.Id).ToList();
                foreach (var (pid, loser) in Prevs(n.Match).Where(p => ids.ContainsKey(p.Id)))
                {
                    if (!picks.TryGetValue(pid, out var w) || !result.TryGetValue(pid, out var pc) || !pc.Contains(w)) continue;
                    var team = loser ? pc.Where(x => x != w).Cast<int?>().FirstOrDefault() : w;
                    if (team != null) c.Add(team.Value);
                }
                result[n.Match.Id] = c;
                if (picks.TryGetValue(n.Match.Id, out var p) && !c.Contains(p)) picks.Remove(n.Match.Id);
            }
            return result;
        }

        public static (int Points, int Correct, bool Champion) Score(BracketModel b, IReadOnlyDictionary<int, int> picks)
        {
            int pts = 0, ok = 0; var champ = false;
            foreach (var n in b.Nodes)
            {
                if (n.Match.Status != MatchStatus.Finished || n.Match.WinnerTeamId == null) continue;
                if (!picks.TryGetValue(n.Match.Id, out var p) || p != n.Match.WinnerTeamId) continue;
                pts += n.Points; ok++;
                if (n.IsFinal) champ = true;
            }
            return (pts, ok, champ);
        }

        private IQueryable<Match> BracketMatches(int tournamentId) =>
            _db.Matches.AsNoTracking().Where(m => m.TournamentId == tournamentId && m.InBracket)
                .Include(m => m.Opponents).ThenInclude(o => o.Team);

        public async Task<BracketModel?> LoadAsync(int tournamentId, CancellationToken ct)
        {
            var t = await _db.Tournaments.AsNoTracking().Include(x => x.Game).FirstOrDefaultAsync(x => x.Id == tournamentId, ct);
            if (t == null) return null;
            var matches = await BracketMatches(tournamentId).AsSplitQuery().ToListAsync(ct);
            if (matches.Count < 3) return null;
            return Build(t, matches, DateTime.UtcNow);
        }

        /// <summary>Ağaç tahminine açık, kilitli (devam eden) ve biten turnuvalar.</summary>
        public async Task<List<BracketModel>> ListAsync(CancellationToken ct)
        {
            var since = DateTime.UtcNow.AddDays(-30);
            var ids = await _db.Matches.Where(m => m.InBracket && (m.Tournament.BracketSettledAt == null || m.Tournament.BracketSettledAt > since))
                .GroupBy(m => m.TournamentId).Where(g => g.Count() >= 3).Select(g => g.Key).ToListAsync(ct);
            var list = new List<BracketModel>();
            foreach (var id in ids)
            {
                var b = await LoadAsync(id, ct);
                if (b != null && (b.Ready || b.Locked)) list.Add(b);
            }
            return list.OrderBy(b => b.Finished).ThenBy(b => b.Locked).ThenBy(b => b.LocksAt).ToList();
        }

        public async Task<Dictionary<int, int>> PicksAsync(int userId, int tournamentId, CancellationToken ct) =>
            await _db.BracketPicks.AsNoTracking().Where(p => p.UserId == userId && p.TournamentId == tournamentId)
                .ToDictionaryAsync(p => p.MatchId, p => p.TeamId, ct);

        /// <summary>Üyenin bütün ağacını kaydeder (önceki seçimlerin yerine). Hata mesajı ya da null.</summary>
        public async Task<string?> SaveAsync(int userId, int tournamentId, Dictionary<int, int> picks, CancellationToken ct)
        {
            if (!_options.Enabled) return L.T("Tahmin ligi şu an kapalı.");
            var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (user == null) return L.T("Giriş yapmalısın.");
            if (user.PickemBanned) return L.T("Hesabın tahmin liginden çıkarıldı. Bir hata olduğunu düşünüyorsan İletişim sayfasından yaz.");
            var wait = _pickem.NewAccountBlock(user);
            if (wait != null) return wait;
            var b = await LoadAsync(tournamentId, ct);
            if (b == null || !b.Ready) return L.T("Bu turnuvanın ağacı tahmine açık değil.");
            if (b.Locked) return L.T("Ağaç kilitlendi: ilk maç başladı, tahminler artık değiştirilemez.");
            var clean = picks.Where(kv => b.Nodes.Any(n => n.Match.Id == kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value);
            var before = clean.Count;
            Candidates(b, clean);
            if (clean.Count == 0) return L.T("En az bir maçın kazananını seç.");

            var now = DateTime.UtcNow;
            var old = await _db.BracketPicks.Where(p => p.UserId == userId && p.TournamentId == tournamentId).ToListAsync(ct);
            foreach (var p in old.Where(p => !clean.ContainsKey(p.MatchId))) _db.BracketPicks.Remove(p);
            foreach (var (mid, team) in clean)
            {
                var p = old.FirstOrDefault(x => x.MatchId == mid);
                if (p == null) _db.BracketPicks.Add(new BracketPick { UserId = userId, TournamentId = tournamentId, MatchId = mid, TeamId = team, CreatedAt = now, UpdatedAt = now });
                else if (p.TeamId != team) { p.TeamId = team; p.UpdatedAt = now; }
            }
            await _db.SaveChangesAsync(ct);
            return before != clean.Count ? L.T("Ağacın kaydedildi; önceki turlarla uyuşmayan seçimler çıkarıldı.") : null;
        }

        /// <summary>Canlı liderlik tablosu (sonuçlanmışsa kayıtlı sıralama).</summary>
        public async Task<List<BracketRow>> LeaderboardAsync(BracketModel b, int take, CancellationToken ct)
        {
            if (b.Tournament.BracketSettledAt != null)
                return await _db.BracketEntries.AsNoTracking().Where(e => e.TournamentId == b.Tournament.Id).OrderBy(e => e.Rank).Take(take)
                    .Select(e => new BracketRow(e.UserId, e.User.Username, e.Points, e.Correct, e.Total, e.ChampionCorrect, e.Rank)).ToListAsync(ct);
            var picks = await _db.BracketPicks.AsNoTracking().Where(p => p.TournamentId == b.Tournament.Id)
                .Select(p => new { p.UserId, p.User.Username, p.MatchId, p.TeamId, p.UpdatedAt }).ToListAsync(ct);
            return Rank(b, picks.GroupBy(p => (p.UserId, p.Username)).Select(g =>
                (g.Key.UserId, g.Key.Username, g.ToDictionary(x => x.MatchId, x => x.TeamId), g.Max(x => x.UpdatedAt)))).Take(take).ToList();
        }

        private static List<BracketRow> Rank(BracketModel b, IEnumerable<(int UserId, string Username, Dictionary<int, int> Picks, DateTime Last)> users)
        {
            var rows = users.Select(u => { var s = Score(b, u.Picks); return (u, s); })
                .OrderByDescending(x => x.s.Points).ThenByDescending(x => x.s.Correct).ThenBy(x => x.u.Last).ToList();
            var result = new List<BracketRow>();
            for (var i = 0; i < rows.Count; i++)
            {
                var (u, s) = rows[i];
                var rank = i > 0 && result[i - 1].Points == s.Points && result[i - 1].Correct == s.Correct ? result[i - 1].Rank : i + 1;
                result.Add(new BracketRow(u.UserId, u.Username, s.Points, s.Correct, u.Picks.Count, s.Champion, rank));
            }
            return result;
        }

        /// <summary>Bütün maçları biten ağaçları sonuçlandırır: sıralama, sadakat puanı, bildirim. Senkron turundan sonra çağrılır.</summary>
        public async Task<int> SettleAsync(CancellationToken ct)
        {
            var ids = await _db.BracketPicks.Where(p => p.Tournament.BracketSettledAt == null).Select(p => p.TournamentId).Distinct().Take(10).ToListAsync(ct);
            var settled = 0;
            foreach (var id in ids)
            {
                var b = await LoadAsync(id, ct);
                if (b == null || !b.Finished) continue;
                var picks = await _db.BracketPicks.AsNoTracking().Where(p => p.TournamentId == id)
                    .Select(p => new { p.UserId, p.User.Username, p.MatchId, p.TeamId, p.UpdatedAt }).ToListAsync(ct);
                var rows = Rank(b, picks.GroupBy(p => (p.UserId, p.Username)).Select(g =>
                    (g.Key.UserId, g.Key.Username, g.ToDictionary(x => x.MatchId, x => x.TeamId), g.Max(x => x.UpdatedAt))));
                await using var tx = await _db.Database.BeginTransactionAsync(ct);
                var t = await _db.Tournaments.FirstAsync(x => x.Id == id, ct);
                if (t.BracketSettledAt != null) continue;
                var users = await _db.Users.Where(u => rows.Select(r => r.UserId).Contains(u.Id)).ToDictionaryAsync(u => u.Id, ct);
                var name = t.DisplayName;
                foreach (var r in rows)
                {
                    _db.BracketEntries.Add(new BracketEntry
                    {
                        UserId = r.UserId, TournamentId = id, Points = r.Points, Correct = r.Correct, Total = r.Picks,
                        ChampionCorrect = r.ChampionCorrect, Rank = r.Rank, SettledAt = DateTime.UtcNow
                    });
                    if (r.Points > 0 && users.TryGetValue(r.UserId, out var u) && !u.PickemBanned)
                    {
                        var note = $"{name}: {r.Correct} doğru";
                        _db.PointTransactions.Add(new PointTransaction
                        {
                            UserId = r.UserId, Amount = r.Points, Reason = PointReason.BracketChallenge, RefId = $"bracket:{id}",
                            Note = note.Length > 200 ? note[..200] : note
                        });
                        u.LoyaltyPoints += r.Points;
                    }
                }
                t.BracketSettledAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                settled++;
                foreach (var r in rows)
                {
                    if (!users.TryGetValue(r.UserId, out var u)) continue;
                    var title = L.For(u.PreferredLanguage, "Ağaç tahmini sonuçlandı: {0}. sıradasın, {1} puan ({2})", r.Rank, r.Points, name);
                    var n = new Notification { UserId = u.Id, Type = NotificationType.PickemResult, Title = title.Length > 200 ? title[..200] : title, Url = $"/Tahmin/Agac/{id}" };
                    _db.Notifications.Add(n);
                    await _db.SaveChangesAsync(ct);
                    try
                    {
                        var unread = await _db.Notifications.CountAsync(x => x.UserId == n.UserId && x.ReadAt == null, ct);
                        await _notifier.NotifyUserAsync(n.UserId, new { n.Id, n.Title, n.Body, n.Url, type = n.Type.ToString(), unread }, ct);
                    }
                    catch (Exception ex) { _logger.LogDebug(ex, "Ağaç tahmini bildirimi gönderilemedi."); }
                }
                _logger.LogInformation("Ağaç tahmini sonuçlandı: {Tournament}, {Count} katılımcı.", name, rows.Count);
            }
            return settled;
        }
    }
}
