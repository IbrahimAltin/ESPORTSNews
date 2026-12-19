using ESPORTSNews.Data;
using ESPORTSNews.Models.Arena;
using ESPORTSNews.Services.Esports;
using ESPORTSNews.Services.I18n;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Arena
{
    public enum ArenaSeasonState
    {
        /// <summary>Henüz başlamadı.</summary>
        Upcoming = 0,
        Active = 1,
        /// <summary>Sezon bitti, final oluşturulmadı ya da oynanıyor.</summary>
        Final = 2,
        /// <summary>Final oynandı ve sezon şampiyonu belli.</summary>
        Done = 3
    }

    /// <summary>Sezon sıralamasında bir takım.</summary>
    public class ArenaSeasonRow
    {
        public int SquadId { get; set; }
        public string Name { get; set; } = "";
        public string Tag { get; set; } = "";
        public bool IsSolo { get; set; }
        public int Rank { get; set; }
        public int Points { get; set; }
        public int Tournaments { get; set; }
        public int Wins { get; set; }
        public int Titles { get; set; }
        public int RunnerUps { get; set; }
        /// <summary>Sezon finaline davet edildi mi?</summary>
        public bool Finalist { get; set; }
    }

    /// <summary>Sezonun biten bir turnuvası ve sonucu.</summary>
    public class ArenaSeasonTournament
    {
        public ArenaTournament Tournament { get; set; } = null!;
        public string? Champion { get; set; }
        public string? RunnerUp { get; set; }
        public int Teams { get; set; }
    }

    public class ArenaSeasonStandings
    {
        public ArenaSeason Season { get; set; } = null!;
        public ArenaSeasonState State { get; set; }
        public List<ArenaSeasonRow> Rows { get; set; } = new();
        public List<ArenaTournament> Tournaments { get; set; } = new();
        public List<ArenaSeasonTournament> Results { get; set; } = new();
        public ArenaTournament? Final { get; set; }
        /// <summary>Sezon şampiyonu (finali kazanan takımın adı).</summary>
        public string? Champion { get; set; }
        public int? ChampionSquadId { get; set; }
    }

    /// <summary>Yöneticinin sezon formu.</summary>
    public class ArenaSeasonForm
    {
        public int GameId { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        /// <summary>Türkiye saatiyle başlangıç ve bitiş.</summary>
        public DateTime StartsAtLocal { get; set; }
        public DateTime EndsAtLocal { get; set; }
        public bool IsPublished { get; set; }
        public int ParticipationPoints { get; set; } = 10;
        public int WinPoints { get; set; } = 15;
        public int RunnerUpPoints { get; set; } = 30;
        public int ChampionPoints { get; set; } = 60;
        public int FinalTeams { get; set; } = 4;
    }

    /// <summary>
    /// Faz 11a-2: aylık sezonlar. Sezona bağlı biten turnuvalar takımlara sezon puanı verir: oynadığı her turnuvada
    /// katılım, her galibiyette (hükmen ve bay hariç; battle royale'de oyun birinciliği) galibiyet, ikinciye ve şampiyona
    /// ek puan. Sıralama sonuçlardan her seferinde hesaplanır. Sezon bitince ilk sıralar davetli sezon finaline çağrılır.
    /// </summary>
    public class SeasonService
    {
        private readonly AppDbContext _db;
        private readonly TournamentService _tournaments;

        public SeasonService(AppDbContext db, TournamentService tournaments)
        {
            _db = db;
            _tournaments = tournaments;
        }

        public IQueryable<ArenaSeason> Visible() => _db.ArenaSeasons.Where(s => s.IsPublished);

        public static string SeasonUrl(ArenaSeason s) => $"/Arena/Sezon/{s.Id}/{s.Slug}";

        public static string StateName(ArenaSeasonState s) => s switch
        {
            ArenaSeasonState.Upcoming => L.T("Yakında"),
            ArenaSeasonState.Active => L.T("Sezon sürüyor"),
            ArenaSeasonState.Final => L.T("Sezon finali"),
            _ => L.T("Sezon bitti")
        };

        public static ArenaSeasonState StateOf(ArenaSeason s, ArenaTournament? final)
        {
            var now = DateTime.UtcNow;
            if (final?.Status == ArenaTournamentStatus.Finished) return ArenaSeasonState.Done;
            if (now < s.StartsAt) return ArenaSeasonState.Upcoming;
            if (now < s.EndsAt) return ArenaSeasonState.Active;
            // Final yoksa (oluşturulmadı ya da iptal edildi) sezon bitmiş sayılır; final varsa final aşamasıdır.
            // Final henüz oluşturulmadıysa sezon 14 gün "final" aşamasında görünür; final iptal edildiyse sezon biter.
            if (final == null) return now < s.EndsAt.AddDays(14) ? ArenaSeasonState.Final : ArenaSeasonState.Done;
            return final.Status == ArenaTournamentStatus.Cancelled ? ArenaSeasonState.Done : ArenaSeasonState.Final;
        }

        /// <summary>Sezonun turnuva puanlarını ve sıralamasını hesaplar.</summary>
        public async Task<ArenaSeasonStandings?> StandingsAsync(int seasonId, CancellationToken ct)
        {
            var s = await _db.ArenaSeasons.AsNoTracking().Include(x => x.Game).FirstOrDefaultAsync(x => x.Id == seasonId, ct);
            if (s == null) return null;
            var tournaments = await _db.ArenaTournaments.AsNoTracking().Include(t => t.Game)
                .Where(t => t.SeasonId == s.Id && t.Status != ArenaTournamentStatus.Draft)
                .OrderBy(t => t.StartsAt).ToListAsync(ct);
            var final = s.FinalTournamentId == null ? null
                : await _db.ArenaTournaments.AsNoTracking().Include(t => t.Game).FirstOrDefaultAsync(t => t.Id == s.FinalTournamentId, ct);
            var result = new ArenaSeasonStandings { Season = s, Tournaments = tournaments, Final = final, State = StateOf(s, final) };

            var finishedIds = tournaments.Where(t => t.Status == ArenaTournamentStatus.Finished).Select(t => t.Id).ToList();
            var entries = await _db.ArenaEntries.AsNoTracking().Include(e => e.Squad)
                .Where(e => finishedIds.Contains(e.TournamentId) && e.Status == ArenaEntryStatus.Registered).ToListAsync(ct);
            var matches = await _db.ArenaMatches.AsNoTracking()
                .Where(m => finishedIds.Contains(m.TournamentId) && m.Status == ArenaMatchStatus.Completed).ToListAsync(ct);
            var brGames = await _db.ArenaBrGames.AsNoTracking().Include(g => g.Results)
                .Where(g => finishedIds.Contains(g.TournamentId)).ToListAsync(ct);

            var rows = new Dictionary<int, ArenaSeasonRow>();
            ArenaSeasonRow RowOf(ArenaEntry e)
            {
                if (!rows.TryGetValue(e.SquadId, out var r))
                    rows[e.SquadId] = r = new ArenaSeasonRow { SquadId = e.SquadId, IsSolo = e.Squad.IsSolo };
                // En son turnuvadaki ad görünür (takım adı değişmiş olabilir).
                r.Name = e.Name;
                r.Tag = e.Tag;
                return r;
            }

            foreach (var t in tournaments.Where(t => t.Status == ArenaTournamentStatus.Finished))
            {
                var tEntries = entries.Where(e => e.TournamentId == t.Id).ToList();
                var tMatches = matches.Where(m => m.TournamentId == t.Id).ToList();
                var info = new ArenaSeasonTournament { Tournament = t, Teams = tEntries.Count };
                int? runnerUp = null;
                if (TournamentService.IsBattleRoyale(t))
                {
                    var games = brGames.Where(g => g.TournamentId == t.Id).ToList();
                    var table = TournamentService.BrStandings(tEntries, games);
                    runnerUp = table.Where(x => x.Played > 0 && x.Entry.Id != t.ChampionEntryId).Select(x => (int?)x.Entry.Id).FirstOrDefault();
                    foreach (var x in table.Where(x => x.Played > 0))
                    {
                        var r = RowOf(x.Entry);
                        r.Tournaments++;
                        r.Wins += x.Wins;
                        r.Points += s.ParticipationPoints + x.Wins * s.WinPoints;
                    }
                }
                else
                {
                    // Finali kaybeden ikincidir: ağacın son maçı (kazananı başka maça gitmeyen, gruplar hariç).
                    var last = tMatches.Where(m => m.Bracket != ArenaBracket.Group && m.WinnerToMatchId == null && !m.IsBye
                            && m.WinnerEntryId != null && m.WinnerEntryId == t.ChampionEntryId)
                        .OrderByDescending(m => m.Bracket).ThenByDescending(m => m.Round).FirstOrDefault();
                    if (last != null) runnerUp = last.WinnerEntryId == last.Entry1Id ? last.Entry2Id : last.Entry1Id;
                    foreach (var e in tEntries)
                    {
                        var played = tMatches.Where(m => !m.IsBye && (m.Entry1Id == e.Id || m.Entry2Id == e.Id)).ToList();
                        if (played.Count == 0 && t.ChampionEntryId != e.Id) continue;
                        var wins = played.Count(m => m.WinnerEntryId == e.Id && !m.IsForfeit);
                        var r = RowOf(e);
                        r.Tournaments++;
                        r.Wins += wins;
                        r.Points += s.ParticipationPoints + wins * s.WinPoints;
                    }
                }
                var champ = tEntries.FirstOrDefault(e => e.Id == t.ChampionEntryId);
                if (champ != null)
                {
                    var r = RowOf(champ);
                    r.Titles++;
                    r.Points += s.ChampionPoints;
                    info.Champion = champ.Name;
                }
                var second = runnerUp == null ? null : tEntries.FirstOrDefault(e => e.Id == runnerUp);
                if (second != null)
                {
                    var r = RowOf(second);
                    r.RunnerUps++;
                    r.Points += s.RunnerUpPoints;
                    info.RunnerUp = second.Name;
                }
                result.Results.Add(info);
            }

            result.Rows = rows.Values.OrderByDescending(r => r.Points).ThenByDescending(r => r.Titles)
                .ThenByDescending(r => r.RunnerUps).ThenByDescending(r => r.Wins).ThenBy(r => r.Name).ToList();
            for (var i = 0; i < result.Rows.Count; i++) result.Rows[i].Rank = i + 1;

            if (final != null)
            {
                var finalEntries = await _db.ArenaEntries.AsNoTracking().Where(e => e.TournamentId == final.Id
                        && (e.Status == ArenaEntryStatus.Registered || e.Status == ArenaEntryStatus.Invited)).ToListAsync(ct);
                var finalSquads = finalEntries.Select(e => e.SquadId).ToHashSet();
                foreach (var r in result.Rows) r.Finalist = finalSquads.Contains(r.SquadId);
                if (final.Status == ArenaTournamentStatus.Finished && final.ChampionEntryId != null)
                {
                    var c = await _db.ArenaEntries.AsNoTracking().FirstOrDefaultAsync(e => e.Id == final.ChampionEntryId, ct);
                    result.Champion = c?.Name;
                    result.ChampionSquadId = c?.SquadId;
                }
            }
            return result;
        }

        /// <summary>Sezonlar (liste sayfası ve Arena kartı): yeniden eskiye.</summary>
        public async Task<List<(ArenaSeason Season, ArenaSeasonState State, ArenaTournament? Final)>> ListAsync(bool includeDrafts, CancellationToken ct)
        {
            var q = _db.ArenaSeasons.AsNoTracking().Include(s => s.Game).AsQueryable();
            if (!includeDrafts) q = q.Where(s => s.IsPublished);
            var list = await q.OrderByDescending(s => s.StartsAt).Take(100).ToListAsync(ct);
            var finalIds = list.Where(s => s.FinalTournamentId != null).Select(s => s.FinalTournamentId!.Value).ToList();
            var finals = await _db.ArenaTournaments.AsNoTracking().Where(t => finalIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, ct);
            return list.Select(s =>
            {
                var f = s.FinalTournamentId != null && finals.TryGetValue(s.FinalTournamentId.Value, out var x) ? x : null;
                return (s, StateOf(s, f), f);
            }).ToList();
        }

        /// <summary>Şu an süren ya da finali oynanan sezonlar (Arena ana sayfası, turnuva formu).</summary>
        public async Task<List<(ArenaSeason Season, ArenaSeasonState State, ArenaTournament? Final)>> CurrentAsync(CancellationToken ct) =>
            (await ListAsync(false, ct)).Where(x => x.State is ArenaSeasonState.Active or ArenaSeasonState.Final).ToList();

        // ---------- Yönetici ----------

        public static ArenaSeasonForm FormOf(ArenaSeason s) => new()
        {
            GameId = s.GameId, Name = s.Name, Description = s.Description, IsPublished = s.IsPublished,
            StartsAtLocal = TimeZoneInfo.ConvertTimeFromUtc(s.StartsAt, TournamentService.Tz),
            EndsAtLocal = TimeZoneInfo.ConvertTimeFromUtc(s.EndsAt, TournamentService.Tz),
            ParticipationPoints = s.ParticipationPoints, WinPoints = s.WinPoints, RunnerUpPoints = s.RunnerUpPoints,
            ChampionPoints = s.ChampionPoints, FinalTeams = s.FinalTeams
        };

        private static readonly string[] MonthNames =
            { "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık" };

        /// <summary>Verilen ayın (Türkiye saati) sezon formu: ayın 1'i 00:00 - sonraki ayın 1'i 00:00.</summary>
        public static ArenaSeasonForm MonthForm(int gameId, string gameName, DateTime monthLocal, ArenaSeason? copyFrom = null)
        {
            var start = new DateTime(monthLocal.Year, monthLocal.Month, 1);
            var f = copyFrom == null ? new ArenaSeasonForm() : FormOf(copyFrom);
            f.GameId = gameId;
            f.Name = $"{gameName} {MonthNames[start.Month - 1]} {start.Year} Sezonu";
            f.StartsAtLocal = start;
            f.EndsAtLocal = start.AddMonths(1);
            f.IsPublished = false;
            return f;
        }

        public async Task<(string? Error, ArenaSeason? Season)> SaveAsync(int? id, ArenaSeasonForm f, int adminId, CancellationToken ct)
        {
            f.Name = SquadService.Clean(f.Name);
            if (f.Name.Length < 4 || f.Name.Length > 60) return ("Sezon adı 4-60 karakter olmalı.", null);
            if (f.Description?.Length > 2000) return ("Açıklama en fazla 2000 karakter olabilir.", null);
            if (f.StartsAtLocal == default || f.EndsAtLocal == default) return ("Başlangıç ve bitiş tarihi gerekli.", null);
            if (f.EndsAtLocal <= f.StartsAtLocal) return ("Bitiş başlangıçtan sonra olmalı.", null);
            if ((f.EndsAtLocal - f.StartsAtLocal).TotalDays > 92) return ("Bir sezon en fazla 3 ay sürebilir.", null);
            if (new[] { f.ParticipationPoints, f.WinPoints, f.RunnerUpPoints, f.ChampionPoints }.Any(x => x < 0 || x > 1000))
                return ("Sezon puanları 0-1000 arasında olmalı.", null);
            if (f.FinalTeams < 2 || f.FinalTeams > 16) return ("Finale çıkan takım sayısı 2-16 arasında olmalı.", null);
            if (!await _db.Games.AnyAsync(g => g.Id == f.GameId, ct)) return ("Bir oyun seç.", null);
            var start = TournamentService.ToUtc(f.StartsAtLocal);
            var end = TournamentService.ToUtc(f.EndsAtLocal);
            if (await _db.ArenaSeasons.AnyAsync(x => x.Id != id && x.GameId == f.GameId && x.StartsAt < end && start < x.EndsAt, ct))
                return ("Bu oyunda bu tarihlerle çakışan bir sezon var.", null);
            ArenaSeason s;
            if (id == null)
            {
                s = new ArenaSeason { CreatedById = adminId };
                _db.ArenaSeasons.Add(s);
            }
            else
            {
                s = await _db.ArenaSeasons.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new InvalidOperationException();
                if (s.GameId != f.GameId && await _db.ArenaTournaments.AnyAsync(t => t.SeasonId == s.Id, ct))
                    return ("Turnuva bağlanmış sezonun oyunu değiştirilemez.", null);
                var outside = await _db.ArenaTournaments.AnyAsync(t => t.SeasonId == s.Id && (t.StartsAt < start || t.StartsAt >= end), ct);
                if (outside) return ("Bağlı turnuvalardan biri yeni tarihlerin dışında kalıyor; önce turnuvanın sezonunu kaldır.", null);
            }
            s.GameId = f.GameId;
            s.Name = f.Name;
            s.Slug = Slug.From(f.Name);
            s.Description = string.IsNullOrWhiteSpace(f.Description) ? null : f.Description.Trim();
            s.StartsAt = start;
            s.EndsAt = end;
            s.IsPublished = f.IsPublished;
            s.ParticipationPoints = f.ParticipationPoints;
            s.WinPoints = f.WinPoints;
            s.RunnerUpPoints = f.RunnerUpPoints;
            s.ChampionPoints = f.ChampionPoints;
            s.FinalTeams = f.FinalTeams;
            await _db.SaveChangesAsync(ct);
            return (null, s);
        }

        public async Task<string?> DeleteAsync(int id, CancellationToken ct)
        {
            var s = await _db.ArenaSeasons.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (s == null) return "Sezon bulunamadı.";
            if (await _db.ArenaTournaments.AnyAsync(t => t.SeasonId == id, ct) || s.FinalTournamentId != null)
                return "Turnuva bağlanmış sezon silinemez; taslağa alabilirsin.";
            _db.ArenaSeasons.Remove(s);
            await _db.SaveChangesAsync(ct);
            return null;
        }

        /// <summary>
        /// Sezon finalini oluşturur: sezonun son turnuvasının ayarlarıyla davetli bir taslak turnuva açar ve sıralamanın ilk
        /// takımlarını davet eder (kaptanlara bildirim gider). Yönetici tarihi ve ayarları gözden geçirip kaydı açar.
        /// </summary>
        public async Task<(string? Error, ArenaTournament? Final)> CreateFinalAsync(int seasonId, int adminId, CancellationToken ct)
        {
            var st = await StandingsAsync(seasonId, ct);
            if (st == null) return ("Sezon bulunamadı.", null);
            var s = st.Season;
            if (DateTime.UtcNow < s.EndsAt) return ("Sezon finali sezon bittikten sonra oluşturulur.", null);
            if (s.FinalTournamentId != null && st.Final != null && st.Final.Status != ArenaTournamentStatus.Cancelled)
                return ("Bu sezonun finali zaten oluşturuldu.", null);
            if (st.Tournaments.Any(t => t.Status is ArenaTournamentStatus.Registration or ArenaTournamentStatus.RegistrationClosed or ArenaTournamentStatus.Running))
                return ("Sezonda bitmemiş turnuvalar var; önce onları bitir ya da iptal et.", null);
            var top = st.Rows.Take(s.FinalTeams).ToList();
            if (top.Count < 2) return ("Finale en az 2 takım gerekir; sezonda yeterli sonuç yok.", null);
            var template = st.Tournaments.Where(t => t.Status == ArenaTournamentStatus.Finished).OrderByDescending(t => t.StartsAt).First();

            var f = TournamentService.FormOf(template);
            f.Title = s.Name.Length + 7 <= 80 ? s.Name + " Finali" : s.Name[..73] + " Finali";
            f.Kind = ArenaTournamentKind.InviteOnly;
            f.SeasonId = null;
            f.HasPrize = false;
            f.PrizeText = null;
            f.Rules = $"{s.Name} sıralamasının ilk {top.Count} takımı davetlidir. Kazanan sezon şampiyonu olur."
                      + (string.IsNullOrWhiteSpace(template.Rules) ? "" : "\n\n" + template.Rules);
            if (f.Rules.Length > 8000) f.Rules = f.Rules[..8000];
            if (f.Format == ArenaFormat.GroupStage) f.Format = f.PlayoffFormat;
            if (f.Format == ArenaFormat.DoubleElimination && top.Count < 3) f.Format = ArenaFormat.SingleElimination;
            f.MaxTeams = f.Format == ArenaFormat.BattleRoyale ? top.Count : Math.Max(2, top.Count);
            var startLocal = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TournamentService.Tz).Date.AddDays(7).AddHours(20);
            f.StartsAtLocal = startLocal;
            f.RegistrationClosesAtLocal = startLocal.AddHours(-1);
            var (err, final) = await _tournaments.SaveAsync(null, f, null, adminId, ct);
            if (err != null) return ("Final oluşturulamadı: " + err, null);

            var season = await _db.ArenaSeasons.FirstAsync(x => x.Id == s.Id, ct);
            season.FinalTournamentId = final!.Id;
            await _db.SaveChangesAsync(ct);
            var ids = top.Select(r => r.SquadId).ToList();
            var squads = await _db.Squads.Include(q => q.Captain).Where(q => ids.Contains(q.Id)).ToListAsync(ct);
            var skipped = 0;
            foreach (var r in top)
            {
                var squad = squads.FirstOrDefault(q => q.Id == r.SquadId);
                if (squad == null || squad.DisbandedAt != null) { skipped++; continue; }
                if (await _tournaments.InviteAsync(final, squad, ct) != null) skipped++;
            }
            return (skipped > 0 ? $"{skipped} takım davet edilemedi (dağıtılmış olabilir)." : null, final);
        }
    }
}
