using ESPORTSNews.Data;
using ESPORTSNews.Models.Arena;
using ESPORTSNews.Services.Arena;
using ESPORTSNews.Services.Community;
using ESPORTSNews.Services.I18n;
using ESPORTSNews.Services.Live;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Controllers
{
    /// <summary>Arena topluluk turnuvaları (Faz 10b): liste, turnuva sayfası ve ağaç, kayıt, maç sayfası.</summary>
    [Route("Arena")]
    public class ArenaTournamentController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CurrentUser _current;
        private readonly TournamentService _tournaments;
        private readonly ArenaUploads _uploads;
        private readonly ContentFormatter _formatter;

        public ArenaTournamentController(AppDbContext db, CurrentUser current, TournamentService tournaments,
            ArenaUploads uploads, ContentFormatter formatter)
        {
            _db = db;
            _current = current;
            _tournaments = tournaments;
            _uploads = uploads;
            _formatter = formatter;
        }

        private IActionResult ToLogin() =>
            Redirect($"{Request.PathBase}/Account/Login?returnUrl={Uri.EscapeDataString(Request.PathBase + Request.Path + Request.QueryString)}");

        private IActionResult Back(string path, string? error, string? ok = null)
        {
            if (error != null) TempData["ArenaError"] = error;
            else if (ok != null) TempData["ArenaMessage"] = ok;
            return Redirect(Request.PathBase + path);
        }

        // GET /Arena/Turnuvalar
        [HttpGet("Turnuvalar")]
        public async Task<IActionResult> List(string? game, string? prize, string? status, CancellationToken ct)
        {
            ViewData["Title"] = L.T("Turnuvalar");
            var q = _tournaments.Visible().Include(t => t.Game).AsNoTracking();
            if (!string.IsNullOrEmpty(game)) q = q.Where(t => t.Game.Slug == game);
            if (prize == "prize") q = q.Where(t => t.HasPrize);
            else if (prize == "noprize") q = q.Where(t => !t.HasPrize);
            q = status switch
            {
                "open" => q.Where(t => t.Status == ArenaTournamentStatus.Registration || t.Status == ArenaTournamentStatus.RegistrationClosed),
                "running" => q.Where(t => t.Status == ArenaTournamentStatus.Running),
                "finished" => q.Where(t => t.Status == ArenaTournamentStatus.Finished || t.Status == ArenaTournamentStatus.Cancelled),
                _ => q
            };
            var list = await q.ToListAsync(ct);
            // Önce kayıt açık / devam eden, sonra yaklaşan, en son bitenler.
            list = list.OrderBy(t => t.Status switch
                {
                    ArenaTournamentStatus.Running => 0,
                    ArenaTournamentStatus.Registration => 1,
                    ArenaTournamentStatus.RegistrationClosed => 2,
                    ArenaTournamentStatus.Finished => 3,
                    _ => 4
                })
                .ThenBy(t => t.Status >= ArenaTournamentStatus.Finished ? -t.StartsAt.Ticks : t.StartsAt.Ticks).Take(100).ToList();
            var ids = list.Select(t => t.Id).ToList();
            var counts = await _db.ArenaEntries.Where(e => ids.Contains(e.TournamentId) && e.Status == ArenaEntryStatus.Registered)
                .GroupBy(e => e.TournamentId).Select(g => new { g.Key, C = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.C, ct);
            var games = await _db.Games.AsNoTracking().OrderBy(g => g.DisplayOrder).ToListAsync(ct);
            return View("~/Views/Arena/Tournaments.cshtml", new ArenaTournamentListViewModel
            {
                Tournaments = list, TeamCounts = counts, Games = games, Game = game, Prize = prize, Status = status
            });
        }

        // GET /Arena/Turnuva/{id}/{slug?}
        [HttpGet("Turnuva/{id:int}/{slug?}")]
        public async Task<IActionResult> Details(int id, string? slug, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            var t = await _tournaments.LoadAsync(id, ct);
            if (t == null || (t.Status == ArenaTournamentStatus.Draft && user?.CanModerate != true)) return NotFound();
            if (slug != t.Slug) return RedirectPermanent($"{Request.PathBase}/Arena/Turnuva/{t.Id}/{t.Slug}");
            ViewData["Title"] = t.Title;
            ViewData["Description"] = L.T("{0} topluluk turnuvası: kayıt, takımlar ve turnuva ağacı.", t.Game.Name);

            var vm = new ArenaTournamentViewModel
            {
                Tournament = t,
                MeId = user?.Id,
                IsStaff = user?.CanModerate == true,
                RegistrationOpen = TournamentService.RegistrationOpen(t),
                Registered = t.Entries.Where(e => e.Status == ArenaEntryStatus.Registered).OrderBy(e => e.Seed ?? int.MaxValue).ThenBy(e => e.CreatedAt).ToList(),
                Waitlist = t.Entries.Where(e => e.Status == ArenaEntryStatus.Waitlist).OrderBy(e => e.CreatedAt).ToList(),
                Invited = t.Entries.Where(e => e.Status == ArenaEntryStatus.Invited).OrderBy(e => e.Name).ToList(),
                EntriesById = t.Entries.ToDictionary(e => e.Id),
                RulesHtml = string.IsNullOrWhiteSpace(t.Rules) ? null : _formatter.RenderPost(t.Rules)
            };
            var shape = TournamentService.Shape(t, t.Matches);
            vm.Shape = shape;
            vm.Groups = t.Matches.Where(m => m.Bracket == ArenaBracket.Group).GroupBy(m => m.GroupNo ?? 1).OrderBy(g => g.Key)
                .Select(g => new ArenaGroupView
                {
                    No = g.Key,
                    Rows = TournamentService.Standings(t.Entries.Where(e => e.GroupNo == g.Key), g, t.AdvancePerGroup),
                    Rounds = g.GroupBy(m => m.Round).OrderBy(r => r.Key).Select(r => new BracketRound
                    {
                        Bracket = ArenaBracket.Group, Round = r.Key, Name = TournamentService.RoundName(r.First(), shape),
                        BestOf = r.First().BestOf, Matches = r.OrderBy(m => m.Position).ToList()
                    }).ToList()
                }).ToList();
            vm.Rounds = t.Matches.Where(m => m.Bracket != ArenaBracket.Group).GroupBy(m => new { m.Bracket, m.Round })
                .OrderBy(g => g.Key.Bracket == ArenaBracket.Lower ? 1 : 0).ThenBy(g => g.Key.Bracket).ThenBy(g => g.Key.Round)
                .Select(g => new BracketRound
                {
                    Bracket = g.Key.Bracket,
                    Round = g.Key.Round,
                    Name = TournamentService.RoundName(g.First(), shape),
                    BestOf = g.First().BestOf,
                    Matches = g.OrderBy(m => m.Position).ToList()
                }).ToList();
            if (TournamentService.IsBattleRoyale(t))
            {
                vm.BrGames = await _db.ArenaBrGames.AsNoTracking().Include(g => g.Results).Where(g => g.TournamentId == t.Id).OrderBy(g => g.No).ToListAsync(ct);
                vm.BrRows = TournamentService.BrStandings(t.Entries.Where(e => e.Status is ArenaEntryStatus.Registered or ArenaEntryStatus.Disqualified), vm.BrGames);
            }
            vm.Season = t.SeasonId == null ? null : await _db.ArenaSeasons.AsNoTracking().FirstOrDefaultAsync(x => x.Id == t.SeasonId && x.IsPublished, ct);
            vm.FinalOfSeason = await _db.ArenaSeasons.AsNoTracking().FirstOrDefaultAsync(x => x.FinalTournamentId == t.Id && x.IsPublished, ct);
            vm.Thread = await _db.Posts.AsNoTracking().Where(p => p.ArenaTournamentId == t.Id && !p.IsHidden).OrderBy(p => p.Id).FirstOrDefaultAsync(ct);
            vm.Champion = t.ChampionEntryId != null && vm.EntriesById.TryGetValue(t.ChampionEntryId.Value, out var c) ? c : null;
            if (user != null)
            {
                var mine = await _db.Squads.AsNoTracking().Where(s => s.DisbandedAt == null && !s.IsSolo && s.GameId == t.GameId && s.CaptainId == user.Id)
                    .Include(s => s.Members).OrderBy(s => s.Name).ToListAsync(ct);
                vm.MyCaptainSquads = mine.Select(s => (s, t.Entries.FirstOrDefault(e => e.SquadId == s.Id))).ToList();
                if (TournamentService.IsSoloTournament(t))
                {
                    vm.MySoloEntry = t.Entries.FirstOrDefault(e => e.Squad.IsSolo && e.Squad.CaptainId == user.Id && e.Status != ArenaEntryStatus.Withdrawn);
                    vm.SoloInGameName = vm.MySoloEntry?.Players.FirstOrDefault(p => p.UserId == user.Id)?.InGameName
                        ?? await _db.GameAccounts.AsNoTracking().Where(a => a.UserId == user.Id && a.GameId == t.GameId).Select(a => a.InGameName).FirstOrDefaultAsync(ct);
                }
                vm.MyEntry = t.Entries.FirstOrDefault(e => e.Status is ArenaEntryStatus.Registered or ArenaEntryStatus.Waitlist
                                                           && e.Players.Any(p => p.UserId == user.Id));
                if (vm.MyEntry != null)
                    vm.MyNextMatch = t.Matches.Where(m => m.Status != ArenaMatchStatus.Completed && (m.Entry1Id == vm.MyEntry.Id || m.Entry2Id == vm.MyEntry.Id))
                        .OrderBy(m => m.Bracket == ArenaBracket.GrandFinal ? 1 : 0).ThenBy(m => m.Round).FirstOrDefault();
            }
            return View("~/Views/Arena/Tournament.cshtml", vm);
        }

        // GET /Arena/Turnuva/{id}/Kayit?squad=
        [HttpGet("Turnuva/{id:int}/Kayit")]
        public async Task<IActionResult> Register(int id, int squad, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var t = await _db.ArenaTournaments.Include(x => x.Game).AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.Status != ArenaTournamentStatus.Draft, ct);
            if (t == null) return NotFound();
            var s = await _db.Squads.Include(x => x.Members).ThenInclude(m => m.User).AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == squad && x.DisbandedAt == null, ct);
            if (s == null || s.CaptainId != user.Id || s.GameId != t.GameId)
                return Back(TournamentService.TournamentUrl(t), L.T("Takımı turnuvaya yalnızca kaptan kaydedebilir."));
            ViewData["Title"] = L.T("Turnuvaya kaydol");
            var entry = await _db.ArenaEntries.Include(e => e.Players).AsNoTracking().FirstOrDefaultAsync(e => e.TournamentId == t.Id && e.SquadId == s.Id, ct);
            return View("~/Views/Arena/Register.cshtml", new ArenaRegisterViewModel { Tournament = t, Squad = s, Entry = entry });
        }

        // POST /Arena/Turnuva/{id}/Kayit
        [HttpPost("Turnuva/{id:int}/Kayit")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RegisterPost(int id, int squadId, int[] players, int[] subs, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var (err, entry) = await _tournaments.RegisterAsync(id, squadId, user.Id, players ?? Array.Empty<int>(), subs ?? Array.Empty<int>(), ct);
            if (err == null) await _tournaments.NotifyChangedAsync(id, null, ct);
            var t = await _db.ArenaTournaments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
            if (t == null) return NotFound();
            if (err != null) return Back($"/Arena/Turnuva/{id}/Kayit?squad={squadId}", err);
            return Back(TournamentService.TournamentUrl(t), null, entry!.Status == ArenaEntryStatus.Waitlist
                ? L.T("Kontenjan dolu; takımın yedek listesine alındı. Yer açılırsa haber vereceğiz.")
                : L.T("Kaydın tamam. Kadronu turnuva başlayana kadar değiştirebilirsin."));
        }

        // POST /Arena/Turnuva/{id}/Oyun/{gameId}/Sonuc — battle royale: kaptan sıralama ve öldürme sayısını bildirir
        [HttpPost("Turnuva/{id:int}/Oyun/{gameId:int}/Sonuc")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(4 * 1024 * 1024)]
        public async Task<IActionResult> BrReport(int id, int gameId, int placement, int kills, IFormFile? screenshot, string? note, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var t = await _db.ArenaTournaments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
            if (t == null || !await _db.ArenaBrGames.AnyAsync(g => g.Id == gameId && g.TournamentId == id, ct)) return NotFound();
            var err = await _tournaments.BrReportAsync(gameId, user.Id, placement, kills, screenshot, note, ct);
            return Back(TournamentService.TournamentUrl(t) + "#oyun-" + gameId, err, L.T("Sonuç bildirildi; yönetici onaylayınca puan tablosuna eklenir."));
        }

        // GET /Arena/Turnuva/{id}/Kanit/{name}: battle royale sonuç ekran görüntüsü (takımın oyuncuları ve yöneticiler)
        [HttpGet("Turnuva/{id:int}/Kanit/{name}")]
        public async Task<IActionResult> BrProof(int id, string name, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var r = await _db.ArenaBrResults.AsNoTracking().Include(x => x.Entry).ThenInclude(e => e.Players)
                .FirstOrDefaultAsync(x => x.Screenshot == name && x.Game.TournamentId == id, ct);
            if (r == null) return NotFound();
            if (!user.CanModerate && !r.Entry.Players.Any(p => p.UserId == user.Id)) return StatusCode(403);
            var f = _uploads.Find(name, false);
            Response.Headers.CacheControl = "private, no-store";
            return f == null ? NotFound() : PhysicalFile(f.Value.Path, f.Value.ContentType);
        }

        // POST /Arena/Turnuva/{id}/TekKayit — tek kişilik turnuvaya takım kurmadan katılım
        [HttpPost("Turnuva/{id:int}/TekKayit")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SoloRegister(int id, string? inGameName, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var t = await _db.ArenaTournaments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
            if (t == null) return NotFound();
            var already = await _db.ArenaEntries.AnyAsync(e => e.TournamentId == id && e.Squad.IsSolo && e.Squad.CaptainId == user.Id
                && (e.Status == ArenaEntryStatus.Registered || e.Status == ArenaEntryStatus.Waitlist), ct);
            var (err, entry) = await _tournaments.SoloRegisterAsync(id, user.Id, inGameName, ct);
            if (err == null) await _tournaments.NotifyChangedAsync(id, null, ct);
            return Back(TournamentService.TournamentUrl(t) + "#tek-basina", err, already ? L.T("Oyun içi adın güncellendi.") : entry?.Status == ArenaEntryStatus.Waitlist
                ? L.T("Kontenjan dolu; yedek listesine alındın. Yer açılırsa haber vereceğiz.")
                : L.T("Kaydın tamam. Turnuva başlayınca ilk maçın burada görünecek."));
        }

        // POST /Arena/Turnuva/{id}/Cekil
        [HttpPost("Turnuva/{id:int}/Cekil")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Withdraw(int id, int squadId, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var t = await _db.ArenaTournaments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
            if (t == null) return NotFound();
            var err = await _tournaments.WithdrawAsync(id, squadId, user.Id, ct);
            if (err == null) await _tournaments.NotifyChangedAsync(id, null, ct);
            return Back(TournamentService.TournamentUrl(t), err, L.T("Takımın turnuvadan çekildi."));
        }

        // GET /Arena/Mac/{id}
        [HttpGet("Mac/{id:int}")]
        public async Task<IActionResult> Match(int id, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            var m = await _tournaments.LoadMatchAsync(id, ct);
            if (m == null || (m.Tournament.Status == ArenaTournamentStatus.Draft && user?.CanModerate != true)) return NotFound();
            ViewData["Title"] = $"{m.Entry1?.Name ?? "?"} – {m.Entry2?.Name ?? "?"}";
            var all = await _db.ArenaMatches.AsNoTracking().Where(x => x.TournamentId == m.TournamentId)
                .Select(x => new ArenaMatch { Bracket = x.Bracket, Round = x.Round }).ToListAsync(ct);
            var vm = new ArenaMatchViewModel
            {
                Match = m,
                Shape = TournamentService.Shape(m.Tournament, all),
                MeId = user?.Id,
                IsStaff = user?.CanModerate == true,
                Report1 = m.Reports.Where(r => r.EntryId == m.Entry1Id).OrderByDescending(r => r.CreatedAt).FirstOrDefault(),
                Report2 = m.Reports.Where(r => r.EntryId == m.Entry2Id).OrderByDescending(r => r.CreatedAt).FirstOrDefault()
            };
            if (user != null)
            {
                vm.CaptainSide = TournamentService.IsCaptainOf(m.Entry1, user.Id) ? 1 : TournamentService.IsCaptainOf(m.Entry2, user.Id) ? 2 : 0;
                vm.IsParticipant = (m.Entry1?.Players.Any(p => p.UserId == user.Id) ?? false) || (m.Entry2?.Players.Any(p => p.UserId == user.Id) ?? false) || vm.CaptainSide > 0;
            }
            vm.Prediction = await _tournaments.PredictionSummaryAsync(m, user?.Id, ct);
            return View("~/Views/Arena/Match.cshtml", vm);
        }

        [HttpPost("Mac/{id:int}/Lobi")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Lobby(int id, string? lobby, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var err = await _tournaments.SetLobbyAsync(id, user.Id, lobby, ct);
            if (err == null) await _tournaments.NotifyChangedAsync(null, id, ct);
            return Back($"/Arena/Mac/{id}", err, L.T("Lobi bilgisi kaydedildi."));
        }

        [HttpPost("Mac/{id:int}/Skor")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(4 * 1024 * 1024)]
        public async Task<IActionResult> Score(int id, int score1, int score2, int? leg2Score1, int? leg2Score2, int? pen1, int? pen2,
            IFormFile? screenshot, string? note, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var err = await _tournaments.ReportAsync(id, user.Id,
                new ArenaScoreInput { S1 = score1, S2 = score2, Leg2S1 = leg2Score1, Leg2S2 = leg2Score2, Pen1 = pen1, Pen2 = pen2 }, screenshot, note, ct);
            if (err == null) await _tournaments.NotifyChangedAsync(null, id, ct);
            return Back($"/Arena/Mac/{id}", err, L.T("Skor bildirildi."));
        }

        [HttpPost("Mac/{id:int}/Itiraz")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Dispute(int id, string? note, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var err = await _tournaments.DisputeAsync(id, user.Id, note, ct);
            if (err == null) await _tournaments.NotifyChangedAsync(null, id, ct);
            return Back($"/Arena/Mac/{id}", err, L.T("İtirazın iletildi. Yöneticiler inceleyip karar verecek."));
        }

        // GET /Arena/Dosya/{name}: ödül görselleri (herkese açık)
        [HttpPost("Mac/{id:int}/Hazir")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CheckIn(int id, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var err = await _tournaments.CheckInAsync(id, user.Id, ct);
            return Back($"/Arena/Mac/{id}", err, L.T("Check-in yapıldı. Rakip bekleniyor."));
        }

        [HttpPost("Mac/{id:int}/Tahmin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Predict(int id, int entryId, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var err = await _tournaments.PredictAsync(id, user.Id, entryId, ct);
            return Back($"/Arena/Mac/{id}#tahmin", err, L.T("Tahminin kaydedildi. Maç başlayana kadar değiştirebilirsin."));
        }

        [HttpPost("Mac/{id:int}/Veto")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Veto(int id, string? map, string? side, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var err = await _tournaments.VetoAsync(id, user.Id, map, side, ct);
            return Back($"/Arena/Mac/{id}", err, null);
        }

        [HttpGet("Dosya/{name}")]
        [ResponseCache(Duration = 86400)]
        public IActionResult PublicFile(string name)
        {
            var f = _uploads.Find(name, true);
            return f == null ? NotFound() : PhysicalFile(f.Value.Path, f.Value.ContentType);
        }

        // GET /Arena/Mac/{id}/Kanit/{name}: skor ekran görüntüsü (maçın oyuncuları ve yöneticiler)
        [HttpGet("Mac/{id:int}/Kanit/{name}")]
        public async Task<IActionResult> Proof(int id, string name, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var m = await _tournaments.LoadMatchAsync(id, ct);
            if (m == null || !m.Reports.Any(r => r.Screenshot == name)) return NotFound();
            var allowed = user.CanModerate || (m.Entry1?.Players.Any(p => p.UserId == user.Id) ?? false)
                          || (m.Entry2?.Players.Any(p => p.UserId == user.Id) ?? false)
                          || TournamentService.IsCaptainOf(m.Entry1, user.Id) || TournamentService.IsCaptainOf(m.Entry2, user.Id);
            if (!allowed) return StatusCode(403);
            var f = _uploads.Find(name, false);
            Response.Headers.CacheControl = "private, no-store";
            return f == null ? NotFound() : PhysicalFile(f.Value.Path, f.Value.ContentType);
        }
    }
}
