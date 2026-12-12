using ESPORTSNews.Models.Arena;
using ESPORTSNews.Models.Pickem;
using ESPORTSNews.Services.I18n;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Arena
{
    /// <summary>Ağacın biçimi: çift eleme mi, üst ve alt ağaçta kaç tur var (tur adları için).</summary>
    public record BracketShape(bool Double, int Upper, int Lower)
    {
        public static readonly BracketShape Empty = new(false, 0, 0);
    }

    // Faz 10e-1: ağaç kurma ve maçlar arası yönlendirme (tek ve çift eleme).
    // Her maç kazananını (ve çift elemede kaybedenini) gideceği maça ve yere (1/2) yönlendirir;
    // yönlendirmesi olmayan maç turnuvanın son maçıdır.
    public partial class TournamentService
    {
        public static BracketShape Shape(ArenaTournament t, IEnumerable<ArenaMatch> matches)
        {
            var list = matches as ICollection<ArenaMatch> ?? matches.ToList();
            int Max(ArenaBracket b) => list.Where(m => m.Bracket == b).Select(m => m.Round).DefaultIfEmpty(0).Max();
            var dbl = t.Format == ArenaFormat.DoubleElimination || (t.Format == ArenaFormat.GroupStage && t.PlayoffFormat == ArenaFormat.DoubleElimination);
            return new BracketShape(dbl, Max(ArenaBracket.Upper), Max(ArenaBracket.Lower));
        }

        /// <summary>Maçın tur adı (çevrilmiş): tek elemede Final, Yarı final...; çift elemede üst/alt ağaç turları ve büyük final.</summary>
        public static string RoundName(ArenaMatch m, BracketShape s)
        {
            if (m.Bracket == ArenaBracket.Group) return L.T("{0} Grubu · {1}. tur", GroupLetter(m.GroupNo ?? 1), m.Round);
            if (!s.Double) return RoundName(m.Round, s.Upper);
            return m.Bracket switch
            {
                ArenaBracket.GrandFinal => m.Round > 1 ? L.T("Büyük final (ağaç sıfırlandı)") : L.T("Büyük final"),
                ArenaBracket.Lower => m.Round == s.Lower ? L.T("Alt ağaç finali") : L.T("Alt ağaç {0}. tur", m.Round),
                _ => m.Round == s.Upper ? L.T("Üst ağaç finali") : m.Round == s.Upper - 1 ? L.T("Üst ağaç yarı finali") : L.T("Üst ağaç {0}. tur", m.Round)
            };
        }

        public static string FormatName(ArenaFormat f) => f switch
        {
            ArenaFormat.DoubleElimination => L.T("Çift eleme"),
            ArenaFormat.GroupStage => L.T("Grup aşaması + playoff"),
            ArenaFormat.BattleRoyale => L.T("Battle royale"),
            _ => L.T("Tek eleme")
        };

        private static void Place(ArenaMatch x, int? slot, int? entryId)
        {
            if (slot == 2) x.Entry2Id = entryId; else x.Entry1Id = entryId;
        }

        private static void Route(ArenaMatch from, ArenaMatch? winnerTo, int winnerSlot, ArenaMatch? loserTo = null, int loserSlot = 0)
        {
            if (winnerTo != null) { from.WinnerToMatchId = winnerTo.Id; from.WinnerToSlot = winnerSlot; }
            if (loserTo != null) { from.LoserToMatchId = loserTo.Id; from.LoserToSlot = loserSlot; }
        }

        /// <summary>
        /// Ağaç maçlarını oluşturur ve kaydeder (yönlendirmeler için kimlikler gerekir). size: 2'nin kuvveti.
        /// Çift eleme: üst ağaç k tur, alt ağaç 2k-2 tur, büyük final. Üst ağacın ilk turunu kaybedenler alt ağacın ilk
        /// turuna; sonraki üst turları kaybedenler alt ağacın çift turlarına (rövanşı geciktirmek için sırası ters) düşer.
        /// </summary>
        private async Task<List<ArenaMatch>> BuildBracketAsync(ArenaTournament t, int size, Dictionary<int, ArenaEntry> bySeed, bool doubleElim, CancellationToken ct)
        {
            var k = (int)Math.Log2(size);
            var dbl = doubleElim && size >= 4;
            var order = SeedOrder(size);
            var all = new List<ArenaMatch>();
            ArenaMatch New(ArenaBracket b, int r, int p, int bo)
            {
                var m = new ArenaMatch { TournamentId = t.Id, Bracket = b, Round = r, Position = p, BestOf = bo, Status = ArenaMatchStatus.Waiting };
                all.Add(m);
                return m;
            }

            var upper = new List<List<ArenaMatch>>();
            for (var r = 1; r <= k; r++)
            {
                var bo = dbl
                    ? (r == k ? t.SemiFinalBestOf : t.BestOf)
                    : (r == k ? t.FinalBestOf : r == k - 1 ? t.SemiFinalBestOf : t.BestOf);
                var round = new List<ArenaMatch>();
                for (var p = 0; p < size >> r; p++)
                {
                    var m = New(ArenaBracket.Upper, r, p, bo);
                    if (r == 1)
                    {
                        bySeed.TryGetValue(order[2 * p], out var a);
                        bySeed.TryGetValue(order[2 * p + 1], out var b);
                        m.Entry1Id = a?.Id;
                        m.Entry2Id = b?.Id;
                    }
                    round.Add(m);
                }
                upper.Add(round);
            }

            var lower = new List<List<ArenaMatch>>();
            ArenaMatch? grand = null;
            if (dbl)
            {
                var lr = 2 * k - 2;
                for (var i = 1; i <= lr; i++)
                {
                    var count = size >> ((i + 1) / 2 + 1);
                    var round = new List<ArenaMatch>();
                    for (var p = 0; p < count; p++) round.Add(New(ArenaBracket.Lower, i, p, i == lr ? t.SemiFinalBestOf : t.BestOf));
                    lower.Add(round);
                }
                grand = New(ArenaBracket.GrandFinal, 1, 0, t.FinalBestOf);
            }

            _db.ArenaMatches.AddRange(all);
            await _db.SaveChangesAsync(ct);

            for (var r = 1; r <= k; r++)
            {
                var round = upper[r - 1];
                for (var p = 0; p < round.Count; p++)
                {
                    var m = round[p];
                    var winnerTo = r < k ? upper[r][p / 2] : grand;
                    var winnerSlot = r < k ? p % 2 + 1 : 1;
                    if (!dbl) { Route(m, winnerTo, winnerSlot); continue; }
                    if (r == 1) Route(m, winnerTo, winnerSlot, lower[0][p / 2], p % 2 + 1);
                    else
                    {
                        var drop = lower[2 * (r - 1) - 1]; // alt ağaç tur 2(r-1)
                        var q = r % 2 == 0 ? drop.Count - 1 - p : p;
                        Route(m, winnerTo, winnerSlot, drop[q], 2);
                    }
                }
            }
            for (var i = 1; i <= lower.Count; i++)
            {
                var round = lower[i - 1];
                for (var p = 0; p < round.Count; p++)
                {
                    if (i == lower.Count) Route(round[p], grand, 2);
                    else if (i % 2 == 1) Route(round[p], lower[i][p], 1);
                    else Route(round[p], lower[i][p / 2], p % 2 + 1);
                }
            }
            await _db.SaveChangesAsync(ct);
            return all;
        }

        /// <summary>Maçın iki takımı da belliyse hazırlar; bir yeri boş kalmışsa ve besleyen bütün maçlar bittiyse boş geçirir.</summary>
        private async Task AdvanceAsync(ArenaMatch x, CancellationToken ct)
        {
            if (x.Status != ArenaMatchStatus.Waiting) return;
            if (x.Entry1Id != null && x.Entry2Id != null) { await MarkReadyAsync(x, ct); return; }
            var pending = await _db.ArenaMatches.AnyAsync(f => (f.WinnerToMatchId == x.Id || f.LoserToMatchId == x.Id)
                                                               && f.Status != ArenaMatchStatus.Completed, ct);
            if (pending) return;
            x.IsBye = true;
            await CompleteAsync(x, x.Entry1Id ?? x.Entry2Id, null, null, forfeit: false, ct);
        }

        /// <summary>Oynanmamış maçtaki tahminleri geçersiz sayar: ödenen ücreti iade eder ve tahminleri siler.</summary>
        private async Task VoidPredictionsAsync(ArenaMatch x, string note, CancellationToken ct)
        {
            var preds = await _db.ArenaPredictions.Include(p => p.User).Where(p => p.MatchId == x.Id && !p.Settled).ToListAsync(ct);
            foreach (var p in preds.Where(p => p.Stake > 0))
                AwardPoints(p.User, p.Stake, PointReason.ArenaPredictionRefund, $"arena-pred:{p.Id}", note);
            _db.ArenaPredictions.RemoveRange(preds);
        }

        /// <summary>Kazananı değişecek maçın sonraki maçlarını geri alır. Sonraki maç oynandıysa hata döner.</summary>
        private async Task<string?> UnwindAsync(ArenaMatch m, CancellationToken ct)
        {
            if (m.Bracket == ArenaBracket.Group)
            {
                // Grup maçı: puan tablosu sonuçlardan hesaplanır; playoff kurulduysa değiştirilemez.
                if (await _db.ArenaMatches.AnyAsync(x => x.TournamentId == m.TournamentId && x.Bracket != ArenaBracket.Group, ct))
                    return "Playoff başladığı için grup maçının kazananı değiştirilemez.";
                return null;
            }
            var ids = new[] { m.WinnerToMatchId, m.LoserToMatchId }.Where(x => x != null).Select(x => x!.Value).ToList();
            var isGrand1 = m.Bracket == ArenaBracket.GrandFinal && m.Round == 1;
            var nexts = await _db.ArenaMatches.Include(x => x.Reports).Include(x => x.Vetoes)
                .Where(x => ids.Contains(x.Id) || (isGrand1 && x.TournamentId == m.TournamentId && x.Bracket == ArenaBracket.GrandFinal && x.Round == 2))
                .ToListAsync(ct);
            if (nexts.Any(n => n.Status == ArenaMatchStatus.Completed || n.Reports.Count > 0))
                return "Sonraki maç oynandığı için kazanan değiştirilemez; önce sonraki maçı düzelt.";
            var title = await _db.ArenaTournaments.Where(x => x.Id == m.TournamentId).Select(x => x.Title).FirstAsync(ct);
            foreach (var n in nexts)
            {
                await VoidPredictionsAsync(n, title, ct);
                _db.ArenaVetoSteps.RemoveRange(n.Vetoes);
                if (isGrand1 && n.Bracket == ArenaBracket.GrandFinal && n.Round == 2)
                {
                    _db.ArenaMatches.Remove(n);
                    continue;
                }
                if (n.Id == m.WinnerToMatchId) Place(n, m.WinnerToSlot, null);
                if (n.Id == m.LoserToMatchId) Place(n, m.LoserToSlot, null);
                n.Status = ArenaMatchStatus.Waiting;
                n.ReadyAt = null;
                n.LobbyInfo = null;
                n.CheckInDeadline = n.CheckIn1At = n.CheckIn2At = n.VetoDeadline = null;
                n.VetoDone = false;
            }
            if (m.WinnerToMatchId == null)
            {
                var tt = await _db.ArenaTournaments.FirstAsync(x => x.Id == m.TournamentId, ct);
                tt.Status = ArenaTournamentStatus.Running;
                tt.FinishedAt = null;
                tt.ChampionEntryId = null;
            }
            return null;
        }
    }
}
