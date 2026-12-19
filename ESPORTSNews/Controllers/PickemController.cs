using ESPORTSNews.Data;
using ESPORTSNews.Models.Pickem;
using ESPORTSNews.Services.Live;
using ESPORTSNews.Services.Pickem;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Controllers
{
    /// <summary>
    /// Pick'em tahmin ligi (Faz 8): üyeler maç başlamadan kazananı (isteğe bağlı seri skorunu) tahmin eder,
    /// doğru tahminler sadakat puanı kazandırır. Para yatırma, puan satın alma ya da bahis yoktur.
    /// </summary>
    [Route("Tahmin")]
    public class PickemController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CurrentUser _current;
        private readonly PickemService _pickem;

        private readonly BracketService _brackets;

        public PickemController(AppDbContext db, CurrentUser current, PickemService pickem, BracketService brackets)
        {
            _brackets = brackets;
            _db = db;
            _current = current;
            _pickem = pickem;
        }

        // GET /Tahmin?game=cs2
        [HttpGet("")]
        [HttpGet("/Pickem")]
        public async Task<IActionResult> Index(string? game, CancellationToken ct)
        {
            ViewData["Title"] = L.T("Tahmin Ligi");
            var now = DateTime.UtcNow;
            var user = await _current.GetAsync(ct);
            var vm = new PickemIndexViewModel { Game = game, SignedIn = user != null, Options = _pickem.Options };

            vm.Matches = await _pickem.OpenMatchesQuery(now, game).Take(60).AsSplitQuery().ToListAsync(ct);
            vm.Games = await _pickem.OpenMatchesQuery(now, null).Select(m => m.Tournament.Game).Distinct()
                .OrderBy(g => g.DisplayOrder).ThenBy(g => g.Name).ToListAsync(ct);

            if (user != null)
            {
                var ids = vm.Matches.Select(m => m.Id).ToList();
                vm.MyPredictions = await _db.Predictions.AsNoTracking()
                    .Where(p => p.UserId == user.Id && ids.Contains(p.MatchId)).ToDictionaryAsync(p => p.MatchId, ct);
                vm.Me = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == user.Id, ct);
                vm.Banned = vm.Me?.PickemBanned == true;
                if (vm.Me != null && !vm.Banned) vm.WaitMessage = _pickem.NewAccountBlock(vm.Me);
                vm.Level = PickemService.LevelFor(vm.Me?.LoyaltyPoints ?? 0);
            }
            var week = await _pickem.LeaderboardAsync(LeaderboardPeriod.Week, 500, ct);
            vm.WeekTop = week.Take(5).ToList();
            if (user != null) vm.WeekRank = week.FirstOrDefault(r => r.UserId == user.Id)?.Rank;
            return View(vm);
        }

        // POST /Tahmin/Kaydet
        [HttpPost("Kaydet")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Submit(int matchId, int winnerTeamId, int? loserScore, string? game, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            var error = await _pickem.SubmitAsync(user.Id, matchId, winnerTeamId, loserScore, ct);
            TempData[error == null ? "PickemMessage" : "PickemError"] = error ?? L.T("Tahminin kaydedildi. Maç başlayana kadar değiştirebilirsin.");
            TempData["PickemMatch"] = matchId;
            return Redirect($"{Request.PathBase}/Tahmin{(string.IsNullOrEmpty(game) ? "" : "?game=" + Uri.EscapeDataString(game))}#mac-{matchId}");
        }

        // POST /Tahmin/Sil
        [HttpPost("Sil")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Remove(int matchId, string? game, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            var ok = await _pickem.RemoveAsync(user.Id, matchId, ct);
            TempData[ok ? "PickemMessage" : "PickemError"] = ok ? L.T("Tahminin silindi.") : L.T("Bu tahmin artık değiştirilemez.");
            TempData["PickemMatch"] = matchId;
            return Redirect($"{Request.PathBase}/Tahmin{(string.IsNullOrEmpty(game) ? "" : "?game=" + Uri.EscapeDataString(game))}#mac-{matchId}");
        }

        // GET /Tahmin/Agac: ağaç tahmini yapılabilen turnuvalar (Faz 11a-1)
        [HttpGet("Agac")]
        public async Task<IActionResult> Brackets(CancellationToken ct)
        {
            ViewData["Title"] = L.T("Turnuva ağacı tahmini");
            var list = await _brackets.ListAsync(ct);
            var ids = list.Select(b => b.Tournament.Id).ToList();
            var vm = new BracketListViewModel { Brackets = list };
            vm.Players = await _db.BracketPicks.Where(p => ids.Contains(p.TournamentId)).GroupBy(p => p.TournamentId)
                .Select(g => new { g.Key, C = g.Select(x => x.UserId).Distinct().Count() }).ToDictionaryAsync(x => x.Key, x => x.C, ct);
            var userId = await _current.GetIdAsync(ct);
            if (userId != null)
                vm.MyPickCounts = await _db.BracketPicks.Where(p => p.UserId == userId && ids.Contains(p.TournamentId)).GroupBy(p => p.TournamentId)
                    .Select(g => new { g.Key, C = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.C, ct);
            return View("Brackets", vm);
        }

        // GET /Tahmin/Agac/{id}
        [HttpGet("Agac/{id:int}")]
        public async Task<IActionResult> Bracket(int id, CancellationToken ct)
        {
            var b = await _brackets.LoadAsync(id, ct);
            if (b == null || (!b.Ready && !b.Locked)) return NotFound();
            ViewData["Title"] = L.T("Ağaç tahmini: {0}", b.Tournament.DisplayName);
            var user = await _current.GetAsync(ct);
            var vm = new BracketPageViewModel { Bracket = b, SignedIn = user != null, MyUserId = user?.Id };
            if (user != null)
            {
                vm.Picks = await _brackets.PicksAsync(user.Id, id, ct);
                var me = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == user.Id, ct);
                vm.Banned = me?.PickemBanned == true;
                if (me != null && !vm.Banned) vm.WaitMessage = _pickem.NewAccountBlock(me);
            }
            var shown = new Dictionary<int, int>(vm.Picks);
            vm.Candidates = BracketService.Candidates(b, shown);
            var board = await _brackets.LeaderboardAsync(b, 1000, ct);
            vm.Players = board.Count;
            vm.Leaderboard = board.Take(20).ToList();
            vm.MyRow = user == null ? null : board.FirstOrDefault(r => r.UserId == user.Id);
            return View("Bracket", vm);
        }

        // POST /Tahmin/Agac/{id}: p[maçId]=takımId
        [HttpPost("Agac/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveBracket(int id, [FromForm(Name = "p")] Dictionary<int, int>? p, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            var msg = await _brackets.SaveAsync(user.Id, id, p ?? new(), ct);
            var saved = msg == null || msg.StartsWith(L.T("Ağacın kaydedildi"));
            TempData[saved ? "PickemMessage" : "PickemError"] = msg ?? L.T("Ağacın kaydedildi. İlk maç başlayana kadar değiştirebilirsin.");
            return Redirect($"{Request.PathBase}/Tahmin/Agac/{id}");
        }

        // GET /Tahmin/Tahminlerim
        [HttpGet("Tahminlerim")]
        public async Task<IActionResult> Mine(CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            ViewData["Title"] = L.T("Tahminlerim ve puanlarım");
            var profile = await _pickem.ProfileAsync(user.Id, ct);
            return profile == null ? NotFound() : View(profile);
        }

        // GET /Tahmin/Liderlik?period=week|month|all
        [HttpGet("Liderlik")]
        public async Task<IActionResult> Leaderboard(string? period, CancellationToken ct)
        {
            var p = ParsePeriod(period);
            ViewData["Title"] = L.T("Liderlik tablosu");
            var rows = await _pickem.LeaderboardAsync(p, 500, ct);
            var userId = await _current.GetIdAsync(ct);
            return View(new PickemLeaderboardViewModel
            {
                Period = p, Rows = rows.Take(100).ToList(), MyUserId = userId,
                MyRow = userId == null ? null : rows.FirstOrDefault(r => r.UserId == userId)
            });
        }

        // GET /api/v1/pickem/leaderboard?period=week&take=20
        [HttpGet("/api/v1/pickem/leaderboard")]
        public async Task<IActionResult> LeaderboardApi(string? period, int take = 20, CancellationToken ct = default)
        {
            var rows = await _pickem.LeaderboardAsync(ParsePeriod(period), Math.Clamp(take, 1, 100), ct);
            return Json(rows.Select(r => new { r.Rank, r.Username, r.Points, r.Level }));
        }

        private static LeaderboardPeriod ParsePeriod(string? period) => period?.ToLowerInvariant() switch
        {
            "month" or "ay" => LeaderboardPeriod.Month,
            "all" or "tum" or "tumu" => LeaderboardPeriod.All,
            _ => LeaderboardPeriod.Week
        };
    }
}
