using ESPORTSNews.Models;
using ESPORTSNews.Models.Arena;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Models.Pickem;
using ESPORTSNews.Services.I18n;
using ESPORTSNews.Services.Pickem;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Arena
{
    /// <summary>Maç sayfasındaki seyirci tahmini kutusu için özet.</summary>
    public class ArenaPredictionSummary
    {
        public bool Enabled { get; set; }
        public bool Open { get; set; }
        public int Count1 { get; set; }
        public int Count2 { get; set; }
        public int Total => Count1 + Count2;
        public int Percent1 => Total == 0 ? 50 : (int)Math.Round(100.0 * Count1 / Total);
        public ArenaPrediction? Mine { get; set; }
        /// <summary>Üye bu maçta tahmin yapabilir mi (oynamıyor, yasaklı değil).</summary>
        public bool CanPredict { get; set; }
        /// <summary>Tahmin ücreti (0 = puansız) ve tutarsa geri verilecek puan.</summary>
        public int Stake { get; set; }
        public int Payout { get; set; }
        /// <summary>Üyenin şu anki sadakat puanı; ücreti karşılamıyorsa yeni tahmin yapamaz.</summary>
        public int Balance { get; set; }
        /// <summary>Yeni hesap kısıtı mesajı (kayıttan sonraki ilk saatler); null ise kısıt yok.</summary>
        public string? WaitMessage { get; set; }
        public bool CanAfford => Mine != null || Stake == 0 || Balance >= Stake;
    }

    /// <summary>
    /// Faz 10d: turnuva sadakat puanı ve seyirci tahminleri. Puanlar Tahmin Ligi'nin defterine (PointTransactions)
    /// yazılır; liderlik tablosu ve seviyeler ortaktır. Tahmin yaparken ücret (sadakat puanı) ödenir, tutarsa katsayı kadar
    /// geri verilir, tutmazsa ücret gider; hükmen biten maçta iade edilir. Puanlar parayla alınmaz ve paraya çevrilmez.
    /// </summary>
    public partial class TournamentService
    {
        /// <summary>Tahminler maç başlayana kadar (check-in ve harita seçimi bitene kadar) açıktır.</summary>
        public static bool PredictionsOpen(ArenaMatch m) =>
            m.Tournament.PredictionsEnabled && m.Status == ArenaMatchStatus.Ready
            && Phase(m) is ArenaMatchPhase.CheckIn or ArenaMatchPhase.Veto;

        private static bool PlaysIn(ArenaMatch m, int userId) =>
            m.Entry1?.Players.Any(p => p.UserId == userId) == true || m.Entry2?.Players.Any(p => p.UserId == userId) == true
            || IsCaptainOf(m.Entry1, userId) || IsCaptainOf(m.Entry2, userId);

        private string? NewAccountBlock(User u)
        {
            var left = PickemService.NewAccountWait(u, _pickemOptions.NewAccountWaitHours, DateTime.UtcNow);
            return left == null ? null : PickemService.NewAccountMessage(left.Value, _pickemOptions.NewAccountWaitHours);
        }

        public async Task<ArenaPredictionSummary> PredictionSummaryAsync(ArenaMatch m, int? meId, CancellationToken ct)
        {
            var t = m.Tournament;
            var s = new ArenaPredictionSummary
            {
                Enabled = t.PredictionsEnabled && m.Entry1Id != null && m.Entry2Id != null && !m.IsBye,
                Open = PredictionsOpen(m),
                Stake = t.PointsEnabled ? t.PredictionPoints : 0
            };
            s.Payout = s.Stake * t.PredictionMultiplier;
            if (!s.Enabled) return s;
            var counts = await _db.ArenaPredictions.Where(p => p.MatchId == m.Id).GroupBy(p => p.EntryId)
                .Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
            s.Count1 = counts.FirstOrDefault(c => c.Key == m.Entry1Id)?.N ?? 0;
            s.Count2 = counts.FirstOrDefault(c => c.Key == m.Entry2Id)?.N ?? 0;
            if (meId != null)
            {
                s.Mine = await _db.ArenaPredictions.FirstOrDefaultAsync(p => p.MatchId == m.Id && p.UserId == meId, ct);
                var me = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == meId, ct);
                s.Balance = me?.LoyaltyPoints ?? 0;
                s.CanPredict = me != null && !me.PickemBanned && !PlaysIn(m, meId.Value);
                if (s.CanPredict && me != null) s.WaitMessage = NewAccountBlock(me);
            }
            return s;
        }

        public async Task<string?> PredictAsync(int matchId, int userId, int entryId, CancellationToken ct)
        {
            var m = await LoadMatchAsync(matchId, ct);
            if (m == null) return L.T("Maç bulunamadı.");
            if (!m.Tournament.PredictionsEnabled) return L.T("Bu turnuvada tahmin yok.");
            if (!PredictionsOpen(m)) return L.T("Bu maç için tahminler kapandı.");
            if (PlaysIn(m, userId)) return L.T("Oynadığın maça tahmin yapamazsın.");
            var user = await _db.Users.FirstAsync(u => u.Id == userId, ct);
            if (user.PickemBanned) return L.T("Tahmin yapman engellendi.");
            var wait = NewAccountBlock(user);
            if (wait != null) return wait;
            if (entryId != m.Entry1Id && entryId != m.Entry2Id) return L.T("Bir takım seç.");
            var p = await _db.ArenaPredictions.FirstOrDefaultAsync(x => x.MatchId == matchId && x.UserId == userId, ct);
            if (p != null)
            {
                // Seçimi değiştirmek ücretsiz.
                p.EntryId = entryId;
                p.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(ct);
            }
            else
            {
                var t = m.Tournament;
                var stake = t.PointsEnabled ? t.PredictionPoints : 0;
                if (stake > 0 && user.LoyaltyPoints < stake)
                    return L.T("Bu tahmin için en az {0} sadakat puanın olmalı (şu an {1}).", stake, user.LoyaltyPoints);
                p = new ArenaPrediction { MatchId = matchId, UserId = userId, EntryId = entryId, Stake = stake, Payout = stake * t.PredictionMultiplier };
                _db.ArenaPredictions.Add(p);
                await using var tx = await _db.Database.BeginTransactionAsync(ct);
                try
                {
                    await _db.SaveChangesAsync(ct);
                    if (stake > 0)
                    {
                        _db.PointTransactions.Add(new PointTransaction
                        {
                            UserId = userId, Amount = -stake, Reason = PointReason.ArenaPredictionStake, RefId = $"arena-pred:{p.Id}",
                            Note = Trim($"{t.Title}: {m.Entry1!.Name} – {m.Entry2!.Name}")
                        });
                        user.LoyaltyPoints -= stake;
                        await _db.SaveChangesAsync(ct);
                    }
                    await tx.CommitAsync(ct);
                }
                catch (DbUpdateException)
                {
                    return L.T("Tahmin kaydedilemedi; sayfayı yenileyip tekrar dene.");
                }
            }
            await ChangedAsync(m.TournamentId, m.Id);
            return null;
        }

        /// <summary>Deftere puan yazar ve kullanıcının toplamını günceller (SaveChanges çağıran yapar).</summary>
        private static string Trim(string note) => note.Length > 200 ? note[..200] : note;

        private void AwardPoints(User user, int amount, PointReason reason, string refId, string note)
        {
            if (amount <= 0) return;
            _db.PointTransactions.Add(new PointTransaction { UserId = user.Id, Amount = amount, Reason = reason, RefId = refId, Note = Trim(note) });
            user.LoyaltyPoints += amount;
        }

        /// <summary>Maç bitince: galibiyet puanı (hükmen ve bay hariç) ve seyirci tahminlerinin sonucu.</summary>
        private async Task SettlePointsAsync(ArenaMatch m, CancellationToken ct)
        {
            var t = await _db.ArenaTournaments.FirstAsync(x => x.Id == m.TournamentId, ct);
            var winner = m.WinnerEntryId;
            var valid = winner != null && !m.IsForfeit && !m.IsBye;
            var names = await _db.ArenaEntries.Where(e => e.Id == m.Entry1Id || e.Id == m.Entry2Id).ToDictionaryAsync(e => e.Id, e => e.Name, ct);
            string Vs() => $"{(m.Entry1Id != null && names.TryGetValue(m.Entry1Id.Value, out var a) ? a : "?")} – {(m.Entry2Id != null && names.TryGetValue(m.Entry2Id.Value, out var b) ? b : "?")}";

            if (valid && t.PointsEnabled && t.PointsPerWin > 0)
            {
                var players = await _db.ArenaEntryPlayers.Include(p => p.User).Where(p => p.EntryId == winner).ToListAsync(ct);
                var refId = $"arena-match:{m.Id}";
                var ids = players.Select(p => p.UserId).ToList();
                var already = await _db.PointTransactions.Where(x => x.Reason == PointReason.ArenaWin && x.RefId == refId && ids.Contains(x.UserId)).Select(x => x.UserId).ToListAsync(ct);
                foreach (var p in players.Where(p => !already.Contains(p.UserId)))
                    AwardPoints(p.User, t.PointsPerWin, PointReason.ArenaWin, refId, $"{t.Title}: {Vs()}");
            }

            var preds = await _db.ArenaPredictions.Include(p => p.User).Where(p => p.MatchId == m.Id && !p.Settled).ToListAsync(ct);
            var winners = new List<(User U, int Pts)>();
            foreach (var p in preds)
            {
                p.Settled = true;
                p.IsCorrect = valid ? p.EntryId == winner : null;
                p.PointsAwarded = 0;
                if (p.IsCorrect == null && p.Stake > 0)
                {
                    // Geçersiz maç: ücret iade.
                    AwardPoints(p.User, p.Stake, PointReason.ArenaPredictionRefund, $"arena-pred:{p.Id}", $"{t.Title}: {Vs()}");
                    p.PointsAwarded = p.Stake;
                }
                else if (p.IsCorrect == true && p.Payout > 0)
                {
                    AwardPoints(p.User, p.Payout, PointReason.ArenaPrediction, $"arena-pred:{p.Id}", $"{t.Title}: {Vs()}");
                    p.PointsAwarded = p.Payout;
                    winners.Add((p.User, p.Payout));
                }
            }
            await _db.SaveChangesAsync(ct);
            foreach (var (u, pts) in winners)
                await NotifyAsync(u, NotificationType.ArenaMatch, L.Key("Tahminin tuttu: {0} (+{1} puan)"), $"/Arena/Mac/{m.Id}", ct, Vs(), pts);
        }

        private async Task AwardChampionAsync(ArenaTournament t, int entryId, CancellationToken ct)
        {
            if (!t.PointsEnabled || t.ChampionPoints <= 0) return;
            var refId = $"arena-t:{t.Id}";
            var players = await _db.ArenaEntryPlayers.Include(p => p.User).Where(p => p.EntryId == entryId).ToListAsync(ct);
            var ids = players.Select(p => p.UserId).ToList();
            var already = await _db.PointTransactions.Where(x => x.Reason == PointReason.ArenaChampion && x.RefId == refId && ids.Contains(x.UserId)).Select(x => x.UserId).ToListAsync(ct);
            foreach (var p in players.Where(p => !already.Contains(p.UserId)))
                AwardPoints(p.User, t.ChampionPoints, PointReason.ArenaChampion, refId, t.Title);
            await _db.SaveChangesAsync(ct);
        }

        /// <summary>Turnuva iptal edilince sonuçlanmamış tahminlerin ücretini iade eder.</summary>
        private async Task RefundOpenPredictionsAsync(ArenaTournament t, CancellationToken ct)
        {
            var preds = await _db.ArenaPredictions.Include(p => p.User).Include(p => p.Match)
                .Where(p => p.Match.TournamentId == t.Id && !p.Settled).ToListAsync(ct);
            foreach (var p in preds)
            {
                p.Settled = true;
                p.IsCorrect = null;
                if (p.Stake > 0)
                {
                    AwardPoints(p.User, p.Stake, PointReason.ArenaPredictionRefund, $"arena-pred:{p.Id}", t.Title);
                    p.PointsAwarded = p.Stake;
                }
            }
            await _db.SaveChangesAsync(ct);
        }

        /// <summary>Yönetici bitmiş bir maçın kazananını değiştirince verilen puanları geri alır (sonra yeniden hesaplanır).</summary>
        private async Task RevertPointsAsync(ArenaMatch m, CancellationToken ct)
        {
            var predIds = await _db.ArenaPredictions.Where(p => p.MatchId == m.Id).Select(p => p.Id).ToListAsync(ct);
            var predRefs = predIds.Select(id => $"arena-pred:{id}").ToList();
            var matchRef = $"arena-match:{m.Id}";
            var isFinal = !await _db.ArenaMatches.AnyAsync(x => x.TournamentId == m.TournamentId && x.Round > m.Round, ct);
            var champRef = $"arena-t:{m.TournamentId}";
            var txs = await _db.PointTransactions.Include(x => x.User)
                .Where(x => (x.Reason == PointReason.ArenaWin && x.RefId == matchRef)
                            || ((x.Reason == PointReason.ArenaPrediction || x.Reason == PointReason.ArenaPredictionRefund) && predRefs.Contains(x.RefId))
                            || (isFinal && x.Reason == PointReason.ArenaChampion && x.RefId == champRef))
                .ToListAsync(ct);
            foreach (var x in txs) x.User.LoyaltyPoints -= x.Amount;
            _db.PointTransactions.RemoveRange(txs);
            var preds = await _db.ArenaPredictions.Where(p => p.MatchId == m.Id).ToListAsync(ct);
            foreach (var p in preds) { p.Settled = false; p.IsCorrect = null; p.PointsAwarded = 0; }
        }
    }
}
