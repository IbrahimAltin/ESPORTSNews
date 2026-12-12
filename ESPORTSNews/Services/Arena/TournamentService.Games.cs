using ESPORTSNews.Models;
using ESPORTSNews.Models.Arena;
using ESPORTSNews.Services.I18n;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Arena
{
    /// <summary>Kaptanın ya da yöneticinin girdiği skor. Rövanşlı gol biçiminde S1/S2 ilk maç, Leg2 rövanştır.</summary>
    public class ArenaScoreInput
    {
        public int S1 { get; set; }
        public int S2 { get; set; }
        public int? Leg2S1 { get; set; }
        public int? Leg2S2 { get; set; }
        public int? Pen1 { get; set; }
        public int? Pen2 { get; set; }
    }

    /// <summary>Doğrulanmış skor: S1/S2 toplamdır (seride harita sayısı, gol biçiminde toplam gol).</summary>
    public record ArenaScore(int S1, int S2, int? Leg1S1, int? Leg1S2, int? Pen1, int? Pen2)
    {
        /// <summary>1 = üstteki takım, 2 = alttaki takım kazandı.</summary>
        public int WinnerSlot => S1 != S2 ? (S1 > S2 ? 1 : 2) : (Pen1 ?? 0) > (Pen2 ?? 0) ? 1 : 2;

        public bool Same(ArenaScoreReport r) =>
            r.Score1 == S1 && r.Score2 == S2 && r.Leg1Score1 == Leg1S1 && r.Leg1Score2 == Leg1S2 && r.Pen1 == Pen1 && r.Pen2 == Pen2;
    }

    // Faz 10e-3: oyuna özel sistemler. 10e-3a: tek kişilik kayıt (EA FC 1v1 gibi) ve gol skoru (tek maç ya da rövanşlı, penaltılar).
    public partial class TournamentService
    {
        public const int MaxGoals = 30;
        /// <summary>Gol biçiminde hükmen skor (futbol geleneği: 3-0).</summary>
        public const int ForfeitGoals = 3;

        public static bool IsGoals(ArenaTournament t) => t.ScoreMode == ArenaScoreMode.Goals;

        /// <summary>Hükmen galibiyette kazanana yazılan skor.</summary>
        public static int ForfeitScore(ArenaTournament t, ArenaMatch m) => IsGoals(t) ? ForfeitGoals : WinsNeeded(m.BestOf);

        public static bool IsSoloTournament(ArenaTournament t) => t.TeamSize == 1;

        /// <summary>Eşleşme uzunluğu etiketi: "Bo3" ya da gol biçiminde "Tek maç" / "Rövanşlı".</summary>
        public static string SeriesLabel(ArenaTournament t, int bestOf) =>
            IsGoals(t) ? (t.TwoLegs ? L.T("Rövanşlı") : L.T("Tek maç")) : $"Bo{bestOf}";

        /// <summary>Skoru turnuvanın biçimine göre doğrular. Hata metni çevrilmiştir (admin: Türkçe).</summary>
        public static (string? Error, ArenaScore? Score) ParseScore(ArenaTournament t, ArenaMatch m, ArenaScoreInput i)
        {
            if (!IsGoals(t))
            {
                var need = WinsNeeded(m.BestOf);
                if (i.S1 < 0 || i.S2 < 0 || Math.Max(i.S1, i.S2) != need || Math.Min(i.S1, i.S2) >= need)
                    return (L.T("Geçersiz skor: Bo{0} seride kazanan {1} harita almalı.", m.BestOf, need), null);
                return (null, new ArenaScore(i.S1, i.S2, null, null, null, null));
            }
            static bool Ok(int? g) => g is >= 0 and <= MaxGoals;
            if (!Ok(i.S1) || !Ok(i.S2)) return (L.T("Gol sayısı 0-{0} arasında olmalı.", MaxGoals), null);
            int s1 = i.S1, s2 = i.S2;
            int? l1 = null, l2 = null;
            if (t.TwoLegs)
            {
                if (!Ok(i.Leg2S1) || !Ok(i.Leg2S2)) return (L.T("Rövanş maçının skorunu da gir."), null);
                l1 = i.S1; l2 = i.S2;
                s1 = i.S1 + i.Leg2S1!.Value;
                s2 = i.S2 + i.Leg2S2!.Value;
            }
            int? p1 = null, p2 = null;
            if (s1 == s2)
            {
                if (i.Pen1 is not (>= 0 and <= 50) || i.Pen2 is not (>= 0 and <= 50) || i.Pen1 == i.Pen2)
                    return (t.TwoLegs ? L.T("Toplam skor berabere: penaltı sonucunu gir (berabere olamaz).") : L.T("Skor berabere: penaltı sonucunu gir (berabere olamaz)."), null);
                p1 = i.Pen1; p2 = i.Pen2;
            }
            return (null, new ArenaScore(s1, s2, l1, l2, p1, p2));
        }

        /// <summary>Skor metni: "2 : 1", "3 : 3 (pen. 4-2)", rövanşlıda "toplam 3 : 2 (1-1, 2-1)".</summary>
        public static string ScoreDetail(int? s1, int? s2, int? leg1a, int? leg1b, int? pen1, int? pen2)
        {
            var parts = new List<string>();
            if (leg1a != null && leg1b != null && s1 != null && s2 != null)
                parts.Add(L.T("{0}-{1} ve {2}-{3}", leg1a, leg1b, s1 - leg1a, s2 - leg1b));
            if (pen1 != null && pen2 != null) parts.Add(L.T("pen. {0}-{1}", pen1, pen2));
            return parts.Count == 0 ? "" : "(" + string.Join(", ", parts) + ")";
        }

        public static string ScoreDetail(ArenaMatch m) => ScoreDetail(m.Score1, m.Score2, m.Leg1Score1, m.Leg1Score2, m.Pen1, m.Pen2);
        public static string ScoreDetail(ArenaScoreReport r) => ScoreDetail(r.Score1, r.Score2, r.Leg1Score1, r.Leg1Score2, r.Pen1, r.Pen2);

        /// <summary>Bildirimdeki kısa skor: "2-1" ya da "3-3 (pen. 4-2)".</summary>
        public static string ScoreShort(ArenaScoreReport r) => $"{r.Score1}-{r.Score2} {ScoreDetail(r)}".Trim();

        private static void ApplyScore(ArenaMatch m, ArenaScore? s)
        {
            m.Leg1Score1 = s?.Leg1S1; m.Leg1Score2 = s?.Leg1S2;
            m.Pen1 = s?.Pen1; m.Pen2 = s?.Pen2;
        }

        // ---------- Tek kişilik kayıt ----------

        private static string SoloTag(string username)
        {
            // Uzun adlarda baştan 3 + sondan 3 karakter: "yeniuye" ve "yeniuye2" ayrı etiket alır (YENUYE, YENYE2).
            var all = new string(username.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
            var tag = all.Length <= 6 ? all : all[..3] + all[^3..];
            return tag.Length >= 2 ? tag : (tag + "XX")[..2];
        }

        /// <summary>Kullanıcının bu oyundaki gizli tek kişilik takımı (yoksa açılır). Ad = kullanıcı adı.</summary>
        private async Task<Squad> SoloSquadAsync(User user, int gameId, string inGameName, CancellationToken ct)
        {
            var squad = await _db.Squads.Include(s => s.Members)
                .FirstOrDefaultAsync(s => s.IsSolo && s.GameId == gameId && s.CaptainId == user.Id && s.DisbandedAt == null, ct);
            var name = user.Username.Length > 32 ? user.Username[..32] : user.Username;
            if (squad == null)
            {
                squad = new Squad { GameId = gameId, Name = name, Tag = SoloTag(user.Username), CaptainId = user.Id, IsSolo = true };
                squad.Members.Add(new SquadMember { UserId = user.Id, Role = SquadRole.Captain, InGameName = inGameName });
                _db.Squads.Add(squad);
            }
            else
            {
                squad.Name = name;
                squad.Tag = SoloTag(user.Username);
                var me = squad.Members.FirstOrDefault(m => m.UserId == user.Id);
                if (me == null) squad.Members.Add(new SquadMember { UserId = user.Id, Role = SquadRole.Captain, InGameName = inGameName });
                else me.InGameName = inGameName;
            }
            var acc = await _db.GameAccounts.FirstOrDefaultAsync(a => a.UserId == user.Id && a.GameId == gameId, ct);
            if (acc == null) _db.GameAccounts.Add(new GameAccount { UserId = user.Id, GameId = gameId, InGameName = inGameName });
            else if (acc.InGameName != inGameName) { acc.InGameName = inGameName; acc.UpdatedAt = DateTime.UtcNow; }
            await _db.SaveChangesAsync(ct);
            return squad;
        }

        /// <summary>Tek kişilik turnuvaya takım kurmadan katılır (oyun içi adla). Kayıtlıysa yalnızca oyun içi adı günceller.</summary>
        public async Task<(string? Error, ArenaEntry? Entry)> SoloRegisterAsync(int tournamentId, int userId, string? inGameName, CancellationToken ct)
        {
            var t = await _db.ArenaTournaments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == tournamentId, ct);
            if (t == null || t.Status == ArenaTournamentStatus.Draft) return (L.T("Turnuva bulunamadı."), null);
            if (!IsSoloTournament(t)) return (L.T("Bu turnuvaya takımla kaydolunur."), null);
            var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (user == null) return (L.T("Turnuva bulunamadı."), null);
            var ign = (inGameName ?? "").Trim();
            var err = SquadService.ValidateInGameName(ign);
            if (err != null) return (err, null);
            if (t.Kind == ArenaTournamentKind.InviteOnly
                && !await _db.ArenaEntries.AnyAsync(e => e.TournamentId == t.Id && e.Squad.IsSolo && e.Squad.CaptainId == userId
                                                         && e.Status != ArenaEntryStatus.Withdrawn, ct))
                return (L.T("Bu turnuvaya yalnızca davet edilen oyuncular katılabilir."), null);
            if (!RegistrationOpen(t) && t.Status != ArenaTournamentStatus.RegistrationClosed)
                return (L.T("Bu turnuvanın kaydı açık değil."), null);
            var squad = await SoloSquadAsync(user, t.GameId, ign, ct);
            return await RegisterAsync(t.Id, squad.Id, userId, new[] { userId }, Array.Empty<int>(), ct);
        }

        /// <summary>Davetli tek kişilik turnuvaya oyuncuyu kullanıcı adıyla davet eder (gizli takımı açılır).</summary>
        private async Task<Squad?> SoloSquadForInviteAsync(ArenaTournament t, string username, CancellationToken ct)
        {
            var user = await _db.Users.FirstOrDefaultAsync(u => u.Username == username, ct);
            if (user == null) return null;
            var ign = await _db.GameAccounts.Where(a => a.UserId == user.Id && a.GameId == t.GameId).Select(a => a.InGameName).FirstOrDefaultAsync(ct)
                      ?? user.Username;
            var squad = await SoloSquadAsync(user, t.GameId, ign, ct);
            await _db.Entry(squad).Reference(s => s.Captain).LoadAsync(ct);
            return squad;
        }
    }
}
