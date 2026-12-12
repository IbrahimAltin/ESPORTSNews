using ESPORTSNews.Models.Arena;
using ESPORTSNews.Services.I18n;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Arena
{
    /// <summary>Grup puan tablosu satırı.</summary>
    public class ArenaGroupRow
    {
        public ArenaEntry Entry { get; init; } = null!;
        public int Played { get; set; }
        public int Wins { get; set; }
        public int Losses { get; set; }
        public int MapsWon { get; set; }
        public int MapsLost { get; set; }
        public int MapDiff => MapsWon - MapsLost;
        public int Rank { get; set; }
        /// <summary>Playoff'a çıktı (ya da çıkacak sırada).</summary>
        public bool Advances { get; set; }
    }

    // Faz 10e-2: grup aşaması + playoff. Gruplarda herkes herkesle bir kez oynar (tur tur açılır); bütün grup maçları
    // bitince her gruptan ilk N takım playoff ağacına (tek ya da çift eleme) çıkar.
    public partial class TournamentService
    {
        public static readonly int[] AllowedGroupCounts = { 1, 2, 3, 4, 6, 8 };

        public static string GroupLetter(int groupNo) => ((char)('A' + groupNo - 1)).ToString();

        public static string GroupName(int groupNo) => L.T("{0} Grubu", GroupLetter(groupNo));

        /// <summary>
        /// Puan tablosu: galibiyet, sonra harita farkı, sonra alınan harita, sonra ikili averaj (aralarındaki maç),
        /// en son tohum sırası. Hükmen sonuçlar skoruyla sayılır; boş geçişler sayılmaz.
        /// </summary>
        public static List<ArenaGroupRow> Standings(IEnumerable<ArenaEntry> entries, IEnumerable<ArenaMatch> groupMatches, int advance)
        {
            var rows = entries.ToDictionary(e => e.Id, e => new ArenaGroupRow { Entry = e });
            var done = groupMatches.Where(m => m.Status == ArenaMatchStatus.Completed && !m.IsBye && m.Entry1Id != null && m.Entry2Id != null).ToList();
            foreach (var m in done)
            {
                if (!rows.TryGetValue(m.Entry1Id!.Value, out var a) || !rows.TryGetValue(m.Entry2Id!.Value, out var b)) continue;
                a.Played++; b.Played++;
                a.MapsWon += m.Score1 ?? 0; a.MapsLost += m.Score2 ?? 0;
                b.MapsWon += m.Score2 ?? 0; b.MapsLost += m.Score1 ?? 0;
                if (m.WinnerEntryId == a.Entry.Id) { a.Wins++; b.Losses++; }
                else if (m.WinnerEntryId == b.Entry.Id) { b.Wins++; a.Losses++; }
            }
            int HeadToHead(ArenaGroupRow x, ArenaGroupRow y)
            {
                var h = done.FirstOrDefault(m => (m.Entry1Id == x.Entry.Id && m.Entry2Id == y.Entry.Id) || (m.Entry1Id == y.Entry.Id && m.Entry2Id == x.Entry.Id));
                if (h?.WinnerEntryId == x.Entry.Id) return -1;
                if (h?.WinnerEntryId == y.Entry.Id) return 1;
                return 0;
            }
            var list = rows.Values.ToList();
            list.Sort((x, y) =>
            {
                var out1 = Eliminated(x.Entry).CompareTo(Eliminated(y.Entry));
                if (out1 != 0) return out1;
                var c = y.Wins.CompareTo(x.Wins);
                if (c != 0) return c;
                c = y.MapDiff.CompareTo(x.MapDiff);
                if (c != 0) return c;
                c = y.MapsWon.CompareTo(x.MapsWon);
                if (c != 0) return c;
                c = HeadToHead(x, y);
                if (c != 0) return c;
                return (x.Entry.Seed ?? int.MaxValue).CompareTo(y.Entry.Seed ?? int.MaxValue);
            });
            for (var i = 0; i < list.Count; i++)
            {
                list[i].Rank = i + 1;
                list[i].Advances = i < advance && !Eliminated(list[i].Entry);
            }
            return list;
        }

        private static bool Eliminated(ArenaEntry e) => e.Status is ArenaEntryStatus.Disqualified or ArenaEntryStatus.Withdrawn;

        /// <summary>Grupları yılan sırasıyla dağıtır (1→A, 2→B, ... sonra ters) ve herkes herkesle fikstürü kurar.</summary>
        private async Task<string?> BuildGroupsAsync(ArenaTournament t, List<ArenaEntry> seeded, CancellationToken ct)
        {
            var g = t.GroupCount;
            if (seeded.Count < g * 2) return $"{g} grup için en az {g * 2} kayıtlı takım gerekir.";
            for (var i = 0; i < seeded.Count; i++)
            {
                var row = i / g;
                var col = i % g;
                seeded[i].GroupNo = (row % 2 == 0 ? col : g - 1 - col) + 1;
            }
            var minSize = Enumerable.Range(1, g).Min(n => seeded.Count(e => e.GroupNo == n));
            if (t.AdvancePerGroup >= minSize) return $"Gruptan çıkan takım sayısı en küçük grubun takım sayısından ({minSize}) az olmalı.";
            var total = t.AdvancePerGroup * g;
            if (total < 2 || (t.PlayoffFormat == ArenaFormat.DoubleElimination && total < 3))
                return "Playoff için yeterli takım çıkmıyor; gruptan çıkan takım sayısını artır.";

            var matches = new List<ArenaMatch>();
            for (var n = 1; n <= g; n++)
            {
                var teams = seeded.Where(e => e.GroupNo == n).OrderBy(e => e.Seed).Select(e => (ArenaEntry?)e).ToList();
                if (teams.Count % 2 == 1) teams.Add(null);
                var size = teams.Count;
                for (var r = 1; r < size; r++)
                {
                    for (var i = 0; i < size / 2; i++)
                    {
                        var a = teams[i];
                        var b = teams[size - 1 - i];
                        if (a == null || b == null) continue;
                        // Ev sahipliği sırayla değişsin.
                        if ((r + i) % 2 == 0) (a, b) = (b, a);
                        matches.Add(new ArenaMatch
                        {
                            TournamentId = t.Id, Bracket = ArenaBracket.Group, GroupNo = n, Round = r, Position = n * 100 + i,
                            BestOf = t.BestOf, Status = ArenaMatchStatus.Waiting, Entry1Id = a.Id, Entry2Id = b.Id
                        });
                    }
                    // Daire yöntemi: ilk takım sabit, diğerleri döner.
                    var last = teams[size - 1];
                    teams.RemoveAt(size - 1);
                    teams.Insert(1, last);
                }
            }
            _db.ArenaMatches.AddRange(matches);
            await _db.SaveChangesAsync(ct);
            foreach (var m in matches.Where(m => m.Round == 1).OrderBy(m => m.Position)) await MarkReadyAsync(m, ct);
            return null;
        }

        /// <summary>Grup maçı bitince: grubun o turu tamamsa sonraki turu açar; bütün grup maçları bittiyse playoff'u kurar.</summary>
        private async Task AfterGroupMatchAsync(ArenaMatch m, ArenaTournament t, CancellationToken ct)
        {
            var group = await _db.ArenaMatches.Where(x => x.TournamentId == t.Id && x.Bracket == ArenaBracket.Group && x.GroupNo == m.GroupNo).ToListAsync(ct);
            if (group.Where(x => x.Round == m.Round).All(x => x.Status == ArenaMatchStatus.Completed))
            {
                foreach (var next in group.Where(x => x.Round == m.Round + 1 && x.Status == ArenaMatchStatus.Waiting).OrderBy(x => x.Position))
                    await MarkReadyAsync(next, ct);
            }
            if (await _db.ArenaMatches.AnyAsync(x => x.TournamentId == t.Id && x.Bracket == ArenaBracket.Group && x.Status != ArenaMatchStatus.Completed, ct)) return;
            if (await _db.ArenaMatches.AnyAsync(x => x.TournamentId == t.Id && x.Bracket != ArenaBracket.Group, ct)) return;
            await StartPlayoffAsync(t, ct);
        }

        private async Task StartPlayoffAsync(ArenaTournament t, CancellationToken ct)
        {
            var entries = await _db.ArenaEntries.Where(e => e.TournamentId == t.Id && e.GroupNo != null).ToListAsync(ct);
            var matches = await _db.ArenaMatches.Where(x => x.TournamentId == t.Id && x.Bracket == ArenaBracket.Group).ToListAsync(ct);
            var tables = Enumerable.Range(1, t.GroupCount)
                .Select(n => Standings(entries.Where(e => e.GroupNo == n), matches.Where(x => x.GroupNo == n), t.AdvancePerGroup))
                .ToList();
            // Önce grup birincileri (grup sırasıyla), sonra ikinciler...: 1. tohum son tohumla eşleşir, aynı grup erken karşılaşmaz.
            var seeded = new List<ArenaEntry>();
            for (var place = 0; place < t.AdvancePerGroup; place++)
                foreach (var table in tables)
                    if (place < table.Count && table[place].Advances) seeded.Add(table[place].Entry);
            if (seeded.Count < 2)
            {
                // Playoff kurulamıyor (takımlar çıkarıldı): tek kalan şampiyon olur.
                t.Status = ArenaTournamentStatus.Finished;
                t.FinishedAt = DateTime.UtcNow;
                t.ChampionEntryId = seeded.FirstOrDefault()?.Id;
                await _db.SaveChangesAsync(ct);
                if (t.ChampionEntryId != null) await AwardChampionAsync(t, t.ChampionEntryId.Value, ct);
                return;
            }
            var size = 2;
            while (size < seeded.Count) size *= 2;
            var dbl = t.PlayoffFormat == ArenaFormat.DoubleElimination && seeded.Count >= 3;
            if (dbl) size = Math.Max(size, 4);
            var bySeed = seeded.Select((e, i) => (e, i)).ToDictionary(x => x.i + 1, x => x.e);
            var built = await BuildBracketAsync(t, size, bySeed, dbl, ct);
            await StartFirstRoundAsync(built, ct);
            await NotifyPlayersAsync(t.Id, null, ArenaTournamentKindKey.Started, t, ct);
        }

        /// <summary>Ağacın ilk turu: iki takımı da belli maçları hazırlar, eksik olanları boş geçirir.</summary>
        private async Task StartFirstRoundAsync(List<ArenaMatch> matches, CancellationToken ct)
        {
            foreach (var m in matches.Where(m => m.Bracket == ArenaBracket.Upper && m.Round == 1).OrderBy(m => m.Position))
            {
                if (m.Status != ArenaMatchStatus.Waiting) continue;
                if (m.Entry1Id != null && m.Entry2Id != null) await MarkReadyAsync(m, ct);
                else
                {
                    m.IsBye = true;
                    await CompleteAsync(m, m.Entry1Id ?? m.Entry2Id, null, null, forfeit: false, ct);
                }
            }
            await _db.SaveChangesAsync(ct);
        }
    }
}
