using ESPORTSNews.Models;
using ESPORTSNews.Models.Arena;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Services.I18n;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Arena
{
    /// <summary>Maçın şu anki aşaması (durumdan ve check-in/veto alanlarından hesaplanır).</summary>
    public enum ArenaMatchPhase { Waiting, CheckIn, Veto, Play, Done }

    /// <summary>Veto sırasındaki bir adım: tür ve adımı yapacak takım (1 = ev sahibi, 2 = deplasman, 0 = kimse).</summary>
    public readonly record struct ArenaVetoTurn(ArenaVetoKind Kind, int Team);

    /// <summary>
    /// Faz 10c: check-in, harita veto (sırayla yasakla/seç, taraf seçimi) ve süre dolunca otomatik işlemler.
    /// Her değişiklikten sonra açık maç ve turnuva sayfalarına SignalR ile haber verilir.
    /// </summary>
    public partial class TournamentService
    {
        /// <summary>Oyuna göre varsayılan harita havuzu (2026 sonu rekabetçi havuzlar). Yönetici turnuvada değiştirebilir.</summary>
        public static readonly IReadOnlyDictionary<string, string[]> DefaultMapPools = new Dictionary<string, string[]>
        {
            ["cs2"] = new[] { "Ancient", "Anubis", "Cache", "Dust II", "Inferno", "Mirage", "Nuke" },
            ["valorant"] = new[] { "Abyss", "Bind", "Corrode", "Haven", "Lotus", "Summit", "Sunset" }
        };

        public static readonly int[] AllowedCheckInMinutes = { 0, 5, 10, 15, 20, 30 };

        // Kalıcı notlar çeviri anahtarıdır; sayfada kullanıcının diline çevrilir.
        public static readonly string NoteNoShow = L.Key("Hükmen: rakip zamanında check-in yapmadı.");
        public static readonly string NoteBothNoShow = L.Key("İki takım da zamanında check-in yapmadı.");

        public static List<string> PoolOf(ArenaTournament t) => ParsePool(t.MapPool);

        public static List<string> ParsePool(string? text) =>
            (text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        public static string[] SideCodes(string? gameSlug) => gameSlug switch
        {
            "cs2" => new[] { "ct", "t" },
            "lol" => new[] { "blue", "red" },
            _ => new[] { "atk", "def" }
        };

        /// <summary>Yalnızca taraf seçimi olan maçlarda adımın "harita" alanına yazılan ad.</summary>
        public static string SideOnlyMap(string? gameSlug) => gameSlug == "lol" ? "Summoner's Rift" : "—";

        /// <summary>Taraf seçimi açık ama harita seçimi kapalı: tek adım, üst tohumlu takım seçer.</summary>
        public static bool SideOnly(ArenaTournament t) => t.SideChoice && !t.MapVeto;

        /// <summary>Maçın veto/taraf adımları: harita seçimi varsa veto sırası, yalnızca taraf seçimi varsa tek adım.</summary>
        public static List<ArenaVetoTurn> TurnSequence(ArenaMatch m, ArenaTournament t)
        {
            if (t.MapVeto) return VetoSequence(PoolOf(t).Count, m.BestOf);
            if (!t.SideChoice) return new List<ArenaVetoTurn>();
            var s1 = m.Entry1?.Seed ?? int.MaxValue;
            var s2 = m.Entry2?.Seed ?? int.MaxValue;
            return new List<ArenaVetoTurn> { new(ArenaVetoKind.Side, s2 < s1 ? 2 : 1) };
        }

        public static string SideName(string? code) => code switch
        {
            "ct" => "CT",
            "t" => "T",
            "atk" => L.T("Saldırı"),
            "blue" => L.T("Mavi taraf"),
            "red" => L.T("Kırmızı taraf"),
            "def" => L.T("Savunma"),
            _ => ""
        };

        /// <summary>
        /// Veto sırası. Ev sahibi (1) başlar. Bo1: son harita kalana kadar sırayla yasak.
        /// Bo3/Bo5: önce 2 yasak, sonra sırayla seçimler (her seçimden sonra rakip taraf seçer), kalan yasaklar, son harita.
        /// </summary>
        public static List<ArenaVetoTurn> VetoSequence(int pool, int bestOf)
        {
            var seq = new List<ArenaVetoTurn>();
            if (pool < 2 || pool < bestOf) return seq;
            var bans = pool - bestOf;
            var picks = bestOf - 1;
            var banTeam = 1;
            void Ban() { seq.Add(new ArenaVetoTurn(ArenaVetoKind.Ban, banTeam)); banTeam = 3 - banTeam; }
            var first = Math.Min(2, bans);
            for (var i = 0; i < first; i++) Ban();
            var pickTeam = 1;
            for (var i = 0; i < picks; i++)
            {
                seq.Add(new ArenaVetoTurn(ArenaVetoKind.Pick, pickTeam));
                seq.Add(new ArenaVetoTurn(ArenaVetoKind.Side, 3 - pickTeam));
                pickTeam = 3 - pickTeam;
            }
            for (var i = first; i < bans; i++) Ban();
            seq.Add(new ArenaVetoTurn(ArenaVetoKind.Decider, 0));
            return seq;
        }

        public static ArenaMatchPhase Phase(ArenaMatch m)
        {
            if (m.Status == ArenaMatchStatus.Completed || m.Tournament?.Status == ArenaTournamentStatus.Cancelled) return ArenaMatchPhase.Done;
            if (m.Status == ArenaMatchStatus.Waiting || m.Entry1Id == null || m.Entry2Id == null) return ArenaMatchPhase.Waiting;
            if (m.Status == ArenaMatchStatus.Disputed) return ArenaMatchPhase.Play;
            if (m.CheckInDeadline != null && (m.CheckIn1At == null || m.CheckIn2At == null)) return ArenaMatchPhase.CheckIn;
            if ((m.Tournament.MapVeto || m.Tournament.SideChoice) && !m.VetoDone) return ArenaMatchPhase.Veto;
            return ArenaMatchPhase.Play;
        }

        /// <summary>Ağaçta ve yönetimde gösterilen durum: check-in ve harita seçimi aşamalarını da söyler.</summary>
        public static string PhaseLabel(ArenaMatch m) => m.Tournament == null ? MatchStatusName(m.Status) : Phase(m) switch
        {
            ArenaMatchPhase.CheckIn => L.T("Check-in"),
            ArenaMatchPhase.Veto => SideOnly(m.Tournament) ? L.T("Taraf seçimi") : L.T("Harita seçimi"),
            _ => MatchStatusName(m.Status)
        };

        /// <summary>Henüz yasaklanmamış ve seçilmemiş haritalar (havuz sırasıyla).</summary>
        public static List<string> RemainingMaps(ArenaMatch m)
        {
            var used = m.Vetoes.Where(v => v.Kind != ArenaVetoKind.Side).Select(v => v.Map).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return PoolOf(m.Tournament).Where(x => !used.Contains(x)).ToList();
        }

        /// <summary>Sıradaki veto adımı (yoksa null).</summary>
        public static ArenaVetoTurn? NextVetoTurn(ArenaMatch m)
        {
            if (!(m.Tournament.MapVeto || m.Tournament.SideChoice) || m.VetoDone) return null;
            var seq = TurnSequence(m, m.Tournament);
            var i = m.Vetoes.Count;
            return i < seq.Count ? seq[i] : null;
        }

        private static int TeamOf(ArenaMatch m, int userId) =>
            m.Entry1?.Players.Any(p => p.UserId == userId) == true || IsCaptainOf(m.Entry1, userId) ? 1
            : m.Entry2?.Players.Any(p => p.UserId == userId) == true || IsCaptainOf(m.Entry2, userId) ? 2 : 0;

        private Task ChangedAsync(int tournamentId, int? matchId) => _notifier.ArenaChangedAsync(tournamentId, matchId);

        /// <summary>Bir işlemden sonra açık sayfalara haber verir (turnuva kimliği verilmezse maçtan bulunur).</summary>
        public async Task NotifyChangedAsync(int? tournamentId, int? matchId, CancellationToken ct)
        {
            if (tournamentId == null && matchId != null)
                tournamentId = await _db.ArenaMatches.Where(x => x.Id == matchId).Select(x => (int?)x.TournamentId).FirstOrDefaultAsync(ct);
            if (tournamentId != null) await ChangedAsync(tournamentId.Value, matchId);
        }

        // ---------- Hazır olma: check-in ya da veto başlat ----------

        /// <summary>İki takımı belli olan maç hazırlanır: check-in açılır, yoksa veto başlar, yoksa doğrudan oynanır.</summary>
        private async Task BeginMatchAsync(ArenaMatch m, ArenaTournament t, ArenaEntry e1, ArenaEntry e2, CancellationToken ct)
        {
            var players = await _db.ArenaEntryPlayers.Include(p => p.User)
                .Where(p => p.EntryId == m.Entry1Id || p.EntryId == m.Entry2Id).ToListAsync(ct);
            if (t.CheckInMinutes > 0)
            {
                m.CheckInDeadline = DateTime.UtcNow.AddMinutes(t.CheckInMinutes);
                await _db.SaveChangesAsync(ct);
                foreach (var p in players)
                    await NotifyAsync(p.User, NotificationType.ArenaMatch, L.Key("Check-in başladı: {0} – {1}. {2} dakika içinde “Hazırız” de."), $"/Arena/Mac/{m.Id}", ct,
                        e1.Name, e2.Name, t.CheckInMinutes);
                return;
            }
            foreach (var p in players)
                await NotifyAsync(p.User, NotificationType.ArenaMatch, L.Key("Maçın hazır: {0} – {1} ({2})"), $"/Arena/Mac/{m.Id}", ct, e1.Name, e2.Name, t.Title);
            await StartVetoAsync(m, t, ct);
        }

        private async Task StartVetoAsync(ArenaMatch m, ArenaTournament t, CancellationToken ct)
        {
            if (!t.MapVeto && !t.SideChoice) return;
            var seq = TurnSequence(m, t);
            if (seq.Count == 0)
            {
                m.VetoDone = true;
                await _db.SaveChangesAsync(ct);
                return;
            }
            m.VetoDeadline = DateTime.UtcNow.AddSeconds(t.VetoTurnSeconds);
            await _db.SaveChangesAsync(ct);
            await NotifyVetoTurnAsync(m, seq[0].Team, ct);
        }

        private async Task NotifyVetoTurnAsync(ArenaMatch m, int team, CancellationToken ct)
        {
            var entryId = team == 1 ? m.Entry1Id : m.Entry2Id;
            var cap = await _db.ArenaEntryPlayers.Include(p => p.User).Include(p => p.Entry)
                .FirstOrDefaultAsync(p => p.EntryId == entryId && p.IsCaptain, ct);
            var other = await _db.ArenaEntries.Where(e => e.Id == (team == 1 ? m.Entry2Id : m.Entry1Id)).Select(e => e.Name).FirstOrDefaultAsync(ct);
            if (cap != null)
                await NotifyAsync(cap.User, NotificationType.ArenaMatch,
                    m.Tournament != null && SideOnly(m.Tournament) ? L.Key("Taraf seçiminde sıra sende: {0} – {1}") : L.Key("Harita seçiminde sıra sende: {0} – {1}"),
                    $"/Arena/Mac/{m.Id}", ct, cap.Entry.Name, other ?? "?");
        }

        // ---------- Check-in ----------

        public async Task<string?> CheckInAsync(int matchId, int userId, CancellationToken ct)
        {
            var m = await LoadMatchAsync(matchId, ct);
            if (m == null) return L.T("Maç bulunamadı.");
            if (Phase(m) != ArenaMatchPhase.CheckIn) return L.T("Bu maçta şu an check-in yok.");
            var team = TeamOf(m, userId);
            if (team == 0) return L.T("Check-in'i yalnızca maçtaki takımların oyuncuları yapabilir.");
            if (m.CheckInDeadline < DateTime.UtcNow) return L.T("Check-in süresi doldu.");
            var already = team == 1 ? m.CheckIn1At : m.CheckIn2At;
            if (already != null) return null;
            if (team == 1) m.CheckIn1At = DateTime.UtcNow; else m.CheckIn2At = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            var mine = team == 1 ? m.Entry1! : m.Entry2!;
            var theirs = team == 1 ? m.Entry2! : m.Entry1!;
            var cap = theirs.Players.FirstOrDefault(p => p.IsCaptain)?.User;
            if (cap != null)
                await NotifyAsync(cap, NotificationType.ArenaMatch, L.Key("Rakip hazır: {0} check-in yaptı."), $"/Arena/Mac/{m.Id}", ct, mine.Name);

            if (m.CheckIn1At != null && m.CheckIn2At != null)
            {
                if (m.Tournament.MapVeto || m.Tournament.SideChoice) await StartVetoAsync(m, m.Tournament, ct);
                else
                    foreach (var e in new[] { m.Entry1!, m.Entry2! })
                    {
                        var c = e.Players.FirstOrDefault(p => p.IsCaptain)?.User;
                        if (c != null)
                            await NotifyAsync(c, NotificationType.ArenaMatch, L.Key("İki takım da hazır: {0} – {1}. Lobiye geçin."), $"/Arena/Mac/{m.Id}", ct, m.Entry1!.Name, m.Entry2!.Name);
                    }
            }
            await ChangedAsync(m.TournamentId, m.Id);
            return null;
        }

        // ---------- Harita veto ----------

        public async Task<string?> VetoAsync(int matchId, int userId, string? map, string? side, CancellationToken ct)
        {
            var m = await LoadMatchAsync(matchId, ct);
            if (m == null) return L.T("Maç bulunamadı.");
            if (Phase(m) != ArenaMatchPhase.Veto) return L.T("Bu maçta şu an harita seçimi yok.");
            var turn = NextVetoTurn(m);
            if (turn == null) return L.T("Bu maçta şu an harita seçimi yok.");
            var actor = turn.Value.Team == 1 ? m.Entry1 : m.Entry2;
            if (!IsCaptainOf(actor, userId))
                return IsCaptainOf(m.Entry1, userId) || IsCaptainOf(m.Entry2, userId) ? L.T("Sıra rakip takımda.") : L.T("Harita seçimini yalnızca kaptanlar yapabilir.");

            string chosenMap;
            string? chosenSide = null;
            if (turn.Value.Kind == ArenaVetoKind.Side)
            {
                if (side == null || !SideCodes(m.Tournament.Game.Slug).Contains(side)) return L.T("Bir taraf seç.");
                chosenMap = SideOnly(m.Tournament) ? SideOnlyMap(m.Tournament.Game.Slug) : m.Vetoes.OrderBy(v => v.Step).Last(v => v.Kind == ArenaVetoKind.Pick).Map;
                chosenSide = side;
            }
            else
            {
                var found = RemainingMaps(m).FirstOrDefault(x => string.Equals(x, map?.Trim(), StringComparison.OrdinalIgnoreCase));
                if (found == null) return L.T("Bu harita seçilemez.");
                chosenMap = found;
            }
            try
            {
                await ApplyVetoAsync(m, turn.Value, chosenMap, chosenSide, auto: false, ct);
            }
            catch (DbUpdateException)
            {
                // Aynı anda süre doldu ve sistem seçti.
                return L.T("Sıra bu arada değişti; sayfayı yenile.");
            }
            return null;
        }

        private async Task ApplyVetoAsync(ArenaMatch m, ArenaVetoTurn turn, string map, string? side, bool auto, CancellationToken ct)
        {
            var step = new ArenaVetoStep
            {
                MatchId = m.Id, Step = m.Vetoes.Count, Kind = turn.Kind,
                EntryId = turn.Team == 1 ? m.Entry1Id : m.Entry2Id, Map = map, Side = side, IsAuto = auto
            };
            m.Vetoes.Add(step);
            await _db.SaveChangesAsync(ct);

            var seq = TurnSequence(m, m.Tournament);
            var next = m.Vetoes.Count < seq.Count ? seq[m.Vetoes.Count] : (ArenaVetoTurn?)null;
            if (next == null || next.Value.Kind == ArenaVetoKind.Decider)
            {
                var left = RemainingMaps(m);
                if (next != null && left.Count > 0)
                    m.Vetoes.Add(new ArenaVetoStep { MatchId = m.Id, Step = m.Vetoes.Count, Kind = ArenaVetoKind.Decider, Map = left[0] });
                m.VetoDone = true;
                m.VetoDeadline = null;
                await _db.SaveChangesAsync(ct);
                var maps = string.Join(", ", m.Vetoes.Where(v => v.Kind is ArenaVetoKind.Pick or ArenaVetoKind.Decider).OrderBy(v => v.Step).Select(v => v.Map));
                var players = await _db.ArenaEntryPlayers.Include(p => p.User)
                    .Where(p => p.EntryId == m.Entry1Id || p.EntryId == m.Entry2Id).ToListAsync(ct);
                var sideStep = SideOnly(m.Tournament) ? m.Vetoes.FirstOrDefault(v => v.Kind == ArenaVetoKind.Side) : null;
                var chooser = sideStep?.EntryId == m.Entry1Id ? m.Entry1 : m.Entry2;
                foreach (var p in players)
                {
                    if (sideStep != null)
                        await NotifyAsync(p.User, NotificationType.ArenaMatch, L.Key("Taraf seçildi: {0} ilk oyun için {1} ({2} – {3})."), $"/Arena/Mac/{m.Id}", ct,
                            chooser?.Name ?? "?", L.For(p.User.PreferredLanguage, sideStep.Side == "red" ? "Kırmızı taraf" : "Mavi taraf"), m.Entry1!.Name, m.Entry2!.Name);
                    else
                        await NotifyAsync(p.User, NotificationType.ArenaMatch, L.Key("Haritalar belli: {0} – {1} · {2}"), $"/Arena/Mac/{m.Id}", ct,
                            m.Entry1!.Name, m.Entry2!.Name, maps);
                }
            }
            else
            {
                m.VetoDeadline = DateTime.UtcNow.AddSeconds(m.Tournament.VetoTurnSeconds);
                await _db.SaveChangesAsync(ct);
                // Aynı takım art arda oynuyorsa tekrar bildirme.
                if (next.Value.Team != turn.Team) await NotifyVetoTurnAsync(m, next.Value.Team, ct);
            }
            await ChangedAsync(m.TournamentId, m.Id);
        }

        // ---------- Süreler ----------

        /// <summary>Süresi dolan check-in ve veto adımlarını işler. Arka plan işçisi birkaç saniyede bir çağırır.</summary>
        public async Task<int> ProcessTimersAsync(CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var done = 0;

            var noShow = await _db.ArenaMatches
                .Where(m => m.Status == ArenaMatchStatus.Ready && m.Tournament.Status == ArenaTournamentStatus.Running && m.CheckInDeadline != null && m.CheckInDeadline < now
                            && (m.CheckIn1At == null || m.CheckIn2At == null))
                .Select(m => m.Id).Take(50).ToListAsync(ct);
            foreach (var id in noShow)
            {
                var m = await LoadMatchAsync(id, ct);
                if (m == null || m.Entry1 == null || m.Entry2 == null) continue;
                if (m.CheckIn1At == null && m.CheckIn2At == null)
                {
                    m.Status = ArenaMatchStatus.Disputed;
                    m.DisputedAt = now;
                    m.DisputeNote = NoteBothNoShow;
                    await _db.SaveChangesAsync(ct);
                    await NotifyStaffAsync(m, ct);
                }
                else
                {
                    var winner = m.CheckIn1At != null ? m.Entry1 : m.Entry2;
                    var loser = winner == m.Entry1 ? m.Entry2 : m.Entry1;
                    var need = ForfeitScore(m.Tournament, m);
                    m.AdminNote = NoteNoShow;
                    await CompleteAsync(m, winner.Id, winner == m.Entry1 ? need : 0, winner == m.Entry2 ? need : 0, forfeit: true, ct);
                    foreach (var e in new[] { m.Entry1, m.Entry2 })
                    {
                        var cap = e.Players.FirstOrDefault(p => p.IsCaptain)?.User;
                        if (cap != null)
                            await NotifyAsync(cap, NotificationType.ArenaMatch, L.Key("{0} check-in yapmadığı için maç hükmen {1} takımına verildi."), $"/Arena/Mac/{m.Id}", ct,
                                loser.Name, winner.Name);
                    }
                }
                await ChangedAsync(m.TournamentId, m.Id);
                done++;
            }

            var vetoLate = await _db.ArenaMatches
                .Where(m => m.Status == ArenaMatchStatus.Ready && m.Tournament.Status == ArenaTournamentStatus.Running && !m.VetoDone && m.VetoDeadline != null && m.VetoDeadline < now)
                .Select(m => m.Id).Take(50).ToListAsync(ct);
            foreach (var id in vetoLate)
            {
                var m = await LoadMatchAsync(id, ct);
                if (m == null || Phase(m) != ArenaMatchPhase.Veto) continue;
                var turn = NextVetoTurn(m);
                if (turn == null) continue;
                if (turn.Value.Kind == ArenaVetoKind.Side)
                {
                    var codes = SideCodes(m.Tournament.Game.Slug);
                    var pick = SideOnly(m.Tournament) ? SideOnlyMap(m.Tournament.Game.Slug) : m.Vetoes.OrderBy(v => v.Step).Last(v => v.Kind == ArenaVetoKind.Pick).Map;
                    await ApplyVetoAsync(m, turn.Value, pick, codes[Random.Shared.Next(codes.Length)], auto: true, ct);
                }
                else
                {
                    var left = RemainingMaps(m);
                    if (left.Count == 0) continue;
                    await ApplyVetoAsync(m, turn.Value, left[Random.Shared.Next(left.Count)], null, auto: true, ct);
                }
                done++;
            }
            return done;
        }
    }

    /// <summary>Check-in ve veto sürelerini birkaç saniyede bir denetler (Faz 10c).</summary>
    public class ArenaTimerWorker : BackgroundService
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<ArenaTimerWorker> _logger;

        public ArenaTimerWorker(IServiceScopeFactory scopes, ILogger<ArenaTimerWorker> logger)
        {
            _scopes = scopes;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
            var tick = 0;
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopes.CreateScope();
                    var svc = scope.ServiceProvider.GetRequiredService<TournamentService>();
                    await svc.ProcessTimersAsync(stoppingToken);
                    // Topluluk konuları ve Discord duyuruları (Faz 10e-4) yaklaşık 20 saniyede bir.
                    if (tick++ % 5 == 0)
                    {
                        await scope.ServiceProvider.GetRequiredService<ESPORTSNews.Services.Community.AutoPostService>().ProcessArenaTournamentThreadsAsync(stoppingToken);
                        await scope.ServiceProvider.GetRequiredService<ESPORTSNews.Services.Discord.DiscordService>().ProcessAsync(stoppingToken);
                    }
                    // Haftanın klibi (Faz 11a-3): biten haftaları dakikada bir kontrol et.
                    if (tick % 15 == 1)
                        await scope.ServiceProvider.GetRequiredService<ESPORTSNews.Services.Community.ClipService>().SettleAsync(stoppingToken);
                    // Quiz geceleri (Faz 11a-4): hatırlatma ve biten quizlerin sonuçları, her turda (4 sn).
                    await scope.ServiceProvider.GetRequiredService<ESPORTSNews.Services.Community.QuizService>().ProcessAsync(stoppingToken);
                    // Ortak yayınlar (Faz 11a-6): hatırlatma, açılış konusu ve sonuçlandırma; iki turda bir (8 sn).
                    if (tick % 2 == 0)
                        await scope.ServiceProvider.GetRequiredService<ESPORTSNews.Services.Community.WatchPartyService>().ProcessAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
                catch (Exception ex) { _logger.LogWarning(ex, "Arena süre denetimi başarısız."); }
                await Task.Delay(TimeSpan.FromSeconds(4), stoppingToken);
            }
        }
    }
}
