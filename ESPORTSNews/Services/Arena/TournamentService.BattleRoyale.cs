using ESPORTSNews.Models;
using ESPORTSNews.Models.Arena;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Models.Pickem;
using ESPORTSNews.Services.I18n;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Arena
{
    /// <summary>Battle royale liderlik tablosu satırı.</summary>
    public class ArenaBrRow
    {
        public ArenaEntry Entry { get; set; } = null!;
        public int Rank { get; set; }
        public int Points { get; set; }
        public int Kills { get; set; }
        public int Wins { get; set; }
        public int Played { get; set; }
        public int? Best { get; set; }
    }

    // Faz 10e-3c: battle royale (Warzone, PUBG MOBILE). Bütün takımlar aynı lobide BrGames kadar oyun oynar.
    // Kaptan her oyundan sonra sıralamasını ve öldürme sayısını ekran görüntüsüyle bildirir, yönetici onaylar.
    // Yönetici oyunu kapatınca sonraki oyun açılır; son oyun kapanınca liderlik tablosunun birincisi şampiyon olur.
    public partial class TournamentService
    {
        /// <summary>Varsayılan sıralama puanları (yaygın PUBG MOBILE tablosu): 1. 10, 2. 6, 3. 5, 4. 4, 5. 3, 6. 2, 7-8. 1.</summary>
        public const string DefaultPlacementPoints = "10,6,5,4,3,2,1,1";
        public const int MaxBrGames = 12;
        public const int MaxKills = 100;

        public static bool IsBattleRoyale(ArenaTournament t) => t.Format == ArenaFormat.BattleRoyale;

        public static string BrTeamLabel(int size) => size switch
        {
            1 => L.T("Solo"),
            2 => L.T("İkili"),
            3 => L.T("Üçlü"),
            _ => L.T("Dörtlü")
        };

        /// <summary>Kontenjan metni: 0 = sınırsız (yalnızca battle royale).</summary>
        public static string Cap(ArenaTournament t) => t.MaxTeams == 0 ? "∞" : t.MaxTeams.ToString();

        public static List<int> ParsePlacementPoints(string? text) =>
            (string.IsNullOrWhiteSpace(text) ? DefaultPlacementPoints : text)
                .Split(new[] { ',', ';', ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(x => int.TryParse(x, out var v) ? v : -1).ToList();

        public static int PlacementScore(ArenaTournament t, int placement)
        {
            var table = ParsePlacementPoints(t.PlacementPoints);
            return placement >= 1 && placement <= table.Count ? Math.Max(0, table[placement - 1]) : 0;
        }

        public static int ResultPoints(ArenaTournament t, int placement, int kills) => PlacementScore(t, placement) + kills * t.KillPoints;

        /// <summary>Onaylı sonuçlardan liderlik tablosu: puan, galibiyet, öldürme, en iyi sıra, tohum.</summary>
        public static List<ArenaBrRow> BrStandings(IEnumerable<ArenaEntry> entries, IEnumerable<ArenaBrGame> games)
        {
            var approved = games.SelectMany(g => g.Results).Where(r => r.Status == ArenaBrResultStatus.Approved).ToList();
            var rows = entries.Select(e =>
            {
                var mine = approved.Where(r => r.EntryId == e.Id).ToList();
                return new ArenaBrRow
                {
                    Entry = e, Points = mine.Sum(r => r.Points), Kills = mine.Sum(r => r.Kills),
                    Wins = mine.Count(r => r.Placement == 1), Played = mine.Count,
                    Best = mine.Count == 0 ? null : mine.Min(r => r.Placement)
                };
            })
            .OrderBy(r => r.Entry.Status is ArenaEntryStatus.Disqualified or ArenaEntryStatus.Withdrawn ? 1 : 0)
            .ThenByDescending(r => r.Points).ThenByDescending(r => r.Wins).ThenByDescending(r => r.Kills)
            .ThenBy(r => r.Best ?? int.MaxValue).ThenBy(r => r.Entry.Seed ?? int.MaxValue).ToList();
            for (var i = 0; i < rows.Count; i++) rows[i].Rank = i + 1;
            return rows;
        }

        private async Task StartBattleRoyaleAsync(ArenaTournament t, CancellationToken ct)
        {
            for (var i = 1; i <= Math.Clamp(t.BrGames, 1, MaxBrGames); i++)
                _db.ArenaBrGames.Add(new ArenaBrGame
                {
                    TournamentId = t.Id, No = i,
                    Status = i == 1 ? ArenaBrGameStatus.Open : ArenaBrGameStatus.Waiting,
                    OpenedAt = i == 1 ? DateTime.UtcNow : null
                });
            t.Status = ArenaTournamentStatus.Running;
            t.StartedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }

        private Task<ArenaBrGame?> LoadBrGameAsync(int gameId, CancellationToken ct) =>
            _db.ArenaBrGames.Include(g => g.Tournament).ThenInclude(t => t.Game)
                .Include(g => g.Results).ThenInclude(r => r.Entry)
                .FirstOrDefaultAsync(g => g.Id == gameId, ct);

        /// <summary>Kaptan lobi oyunundaki sonucunu bildirir (ekran görüntüsü zorunlu). Onaylanmış sonuç değiştirilemez.</summary>
        public async Task<string?> BrReportAsync(int gameId, int userId, int placement, int kills, IFormFile? screenshot, string? note, CancellationToken ct)
        {
            var g = await LoadBrGameAsync(gameId, ct);
            if (g == null || g.Tournament.Status == ArenaTournamentStatus.Draft) return L.T("Oyun bulunamadı.");
            if (g.Status != ArenaBrGameStatus.Open || g.Tournament.Status != ArenaTournamentStatus.Running) return L.T("Bu oyun için şu an sonuç bildirilemez.");
            var entry = await _db.ArenaEntries.Include(e => e.Squad).Include(e => e.Players)
                .FirstOrDefaultAsync(e => e.TournamentId == g.TournamentId && e.Status == ArenaEntryStatus.Registered
                                          && (e.Squad.CaptainId == userId || e.Players.Any(p => p.UserId == userId && p.IsCaptain)), ct);
            if (entry == null) return L.T("Sonucu yalnızca turnuvadaki takımların kaptanları bildirebilir.");
            var teams = await _db.ArenaEntries.CountAsync(e => e.TournamentId == g.TournamentId && e.Status == ArenaEntryStatus.Registered, ct);
            var maxPlace = Math.Max(teams, 100);
            if (placement < 1 || placement > maxPlace) return L.T("Sıralama 1-{0} arasında olmalı.", maxPlace);
            if (kills < 0 || kills > MaxKills) return L.T("Öldürme sayısı 0-{0} arasında olmalı.", MaxKills);
            note = note?.Trim();
            if (note?.Length > 300) return L.T("Not en fazla 300 karakter olabilir.");
            var existing = g.Results.FirstOrDefault(r => r.EntryId == entry.Id);
            if (existing?.Status == ArenaBrResultStatus.Approved) return L.T("Bu oyundaki sonucun onaylandı; değişiklik için yöneticiye yaz.");
            if (screenshot == null || screenshot.Length == 0) return L.T("Sonuç ekranının görüntüsünü ekle.");
            var (upErr, shot) = await _uploads.SaveAsync(screenshot, false, ct);
            if (upErr != null) return upErr;
            if (existing == null)
            {
                existing = new ArenaBrResult { GameId = g.Id, EntryId = entry.Id };
                _db.ArenaBrResults.Add(existing);
            }
            else _uploads.Delete(existing.Screenshot, false);
            existing.Placement = placement;
            existing.Kills = kills;
            existing.Points = ResultPoints(g.Tournament, placement, kills);
            existing.Screenshot = shot;
            existing.Note = string.IsNullOrEmpty(note) ? null : note;
            existing.ReportedById = userId;
            existing.Status = ArenaBrResultStatus.Pending;
            existing.AdminNote = null;
            existing.CreatedAt = DateTime.UtcNow;
            existing.ReviewedAt = null;
            await _db.SaveChangesAsync(ct);
            await ChangedAsync(g.TournamentId, null);
            return null;
        }

        // ---------- Yönetici ----------

        public async Task<string?> BrSetLobbyAsync(int gameId, string? lobby, CancellationToken ct)
        {
            var g = await LoadBrGameAsync(gameId, ct);
            if (g == null) return "Oyun bulunamadı.";
            if (g.Status == ArenaBrGameStatus.Done) return "Bu oyun bitti.";
            lobby = lobby?.Trim();
            if (lobby?.Length > 200) return "Lobi bilgisi en fazla 200 karakter olabilir.";
            g.LobbyInfo = string.IsNullOrEmpty(lobby) ? null : lobby;
            await _db.SaveChangesAsync(ct);
            if (g.LobbyInfo != null && g.Status == ArenaBrGameStatus.Open)
                await NotifyBrPlayersAsync(g.Tournament, L.Key("{0}: {1}. oyunun lobi bilgisi paylaşıldı."), ct, g.No);
            await ChangedAsync(g.TournamentId, null);
            return null;
        }

        /// <summary>Sonucu onaylar (sıra ve öldürme düzeltilebilir) ya da reddeder. Aynı oyunda iki onaylı sonuç aynı sırada olamaz.</summary>
        public async Task<string?> BrReviewAsync(int resultId, bool approve, int? placement, int? kills, string? note, CancellationToken ct)
        {
            var r = await _db.ArenaBrResults.Include(x => x.Game).ThenInclude(g => g.Tournament)
                .Include(x => x.Game).ThenInclude(g => g.Results)
                .Include(x => x.Entry).ThenInclude(e => e.Squad).ThenInclude(s => s.Captain)
                .FirstOrDefaultAsync(x => x.Id == resultId, ct);
            if (r == null) return "Sonuç bulunamadı.";
            if (r.Game.Status == ArenaBrGameStatus.Done) return "Kapanmış oyunun sonucu değiştirilemez.";
            note = string.IsNullOrWhiteSpace(note) ? null : note.Trim()[..Math.Min(note.Trim().Length, 300)];
            if (approve)
            {
                var p = placement ?? r.Placement;
                var k = kills ?? r.Kills;
                if (p < 1 || p > 100) return "Sıralama 1-100 arasında olmalı.";
                if (k < 0 || k > MaxKills) return $"Öldürme sayısı 0-{MaxKills} arasında olmalı.";
                if (r.Game.Results.Any(x => x.Id != r.Id && x.Status == ArenaBrResultStatus.Approved && x.Placement == p))
                    return $"Bu oyunda {p}. sıra başka bir takıma onaylanmış.";
                r.Placement = p;
                r.Kills = k;
                r.Points = ResultPoints(r.Game.Tournament, p, k);
                r.Status = ArenaBrResultStatus.Approved;
            }
            else
            {
                r.Status = ArenaBrResultStatus.Rejected;
                r.Points = 0;
            }
            r.AdminNote = note;
            r.ReviewedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            if (!approve)
                await NotifyAsync(r.Entry.Squad.Captain, NotificationType.ArenaMatch, L.Key("{0}: {1}. oyundaki sonucun reddedildi; doğru sonucu yeniden bildir."),
                    TournamentUrl(r.Game.Tournament) + "#lobiler", ct, r.Game.Tournament.Title, r.Game.No);
            await ChangedAsync(r.Game.TournamentId, null);
            return null;
        }

        /// <summary>Yönetici, bildirmeyen bir takımın sonucunu doğrudan (onaylı) girer.</summary>
        public async Task<string?> BrAdminAddAsync(int gameId, int entryId, int placement, int kills, CancellationToken ct)
        {
            var g = await LoadBrGameAsync(gameId, ct);
            if (g == null) return "Oyun bulunamadı.";
            if (g.Status == ArenaBrGameStatus.Done) return "Kapanmış oyuna sonuç eklenemez.";
            if (!await _db.ArenaEntries.AnyAsync(e => e.Id == entryId && e.TournamentId == g.TournamentId && e.Status == ArenaEntryStatus.Registered, ct))
                return "Takım bulunamadı.";
            var r = g.Results.FirstOrDefault(x => x.EntryId == entryId);
            if (r == null)
            {
                r = new ArenaBrResult { GameId = g.Id, EntryId = entryId, Placement = placement, Kills = kills, Status = ArenaBrResultStatus.Pending };
                _db.ArenaBrResults.Add(r);
                await _db.SaveChangesAsync(ct);
            }
            return await BrReviewAsync(r.Id, true, placement, kills, "Yönetici girdi.", ct);
        }

        /// <summary>Oyunu kapatır: bekleyen sonuç kalmamalı. Sonraki oyun açılır; son oyunsa turnuva biter.</summary>
        public async Task<string?> BrCloseGameAsync(int gameId, CancellationToken ct)
        {
            var g = await LoadBrGameAsync(gameId, ct);
            if (g == null) return "Oyun bulunamadı.";
            if (g.Status != ArenaBrGameStatus.Open) return "Yalnızca açık oyun kapatılabilir.";
            if (g.Results.Any(r => r.Status == ArenaBrResultStatus.Pending)) return "Önce bekleyen sonuçları onayla ya da reddet.";
            var t = g.Tournament;
            g.Status = ArenaBrGameStatus.Done;
            g.ClosedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            // Oyunu kazanan takımın oyuncularına galibiyet puanı (puanlı turnuvada).
            var win = g.Results.FirstOrDefault(r => r.Status == ArenaBrResultStatus.Approved && r.Placement == 1);
            if (win != null && t.PointsEnabled && t.PointsPerWin > 0)
            {
                var refId = $"arena-br:{win.Id}";
                var players = await _db.ArenaEntryPlayers.Include(p => p.User).Where(p => p.EntryId == win.EntryId).ToListAsync(ct);
                var ids = players.Select(p => p.UserId).ToList();
                var already = await _db.PointTransactions.Where(x => x.Reason == PointReason.ArenaWin && x.RefId == refId && ids.Contains(x.UserId)).Select(x => x.UserId).ToListAsync(ct);
                foreach (var p in players.Where(p => !already.Contains(p.UserId)))
                    AwardPoints(p.User, t.PointsPerWin, PointReason.ArenaWin, refId, $"{t.Title}: {g.No}. oyun");
                await _db.SaveChangesAsync(ct);
            }

            var next = await _db.ArenaBrGames.Where(x => x.TournamentId == t.Id && x.No > g.No).OrderBy(x => x.No).FirstOrDefaultAsync(ct);
            if (next != null)
            {
                next.Status = ArenaBrGameStatus.Open;
                next.OpenedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(ct);
                await NotifyBrPlayersAsync(t, L.Key("{0}: {1}. oyun başladı. Lobi bilgisine ve sıralamaya göz at."), ct, next.No);
            }
            else
            {
                var entries = await _db.ArenaEntries.Where(e => e.TournamentId == t.Id && e.Status != ArenaEntryStatus.Invited && e.Status != ArenaEntryStatus.Waitlist).ToListAsync(ct);
                var games = await _db.ArenaBrGames.Include(x => x.Results).Where(x => x.TournamentId == t.Id).ToListAsync(ct);
                var top = BrStandings(entries.Where(e => e.Status == ArenaEntryStatus.Registered), games).FirstOrDefault(r => r.Played > 0);
                t.Status = ArenaTournamentStatus.Finished;
                t.FinishedAt = DateTime.UtcNow;
                t.ChampionEntryId = top?.Entry.Id;
                await _db.SaveChangesAsync(ct);
                if (top != null)
                {
                    await AwardChampionAsync(t, top.Entry.Id, ct);
                    await NotifyPlayersAsync(t.Id, top.Entry.Id, ArenaTournamentKindKey.Champion, t, ct);
                }
            }
            await ChangedAsync(t.Id, null);
            return null;
        }

        private async Task NotifyBrPlayersAsync(ArenaTournament t, string key, CancellationToken ct, int gameNo)
        {
            var players = await _db.ArenaEntryPlayers.Include(p => p.User).Include(p => p.Entry)
                .Where(p => p.TournamentId == t.Id && p.Entry.Status == ArenaEntryStatus.Registered).ToListAsync(ct);
            foreach (var p in players)
                await NotifyAsync(p.User, NotificationType.ArenaTournament, key, TournamentUrl(t) + "#lobiler", ct, t.Title, gameNo);
        }
    }
}
