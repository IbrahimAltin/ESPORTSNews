using ESPORTSNews.Data;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Services.Live;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Controllers
{
    /// <summary>Favori takımlar (Faz 4). Giriş yapmış kullanıcılar takım takip eder, maçlar başlayınca bildirim alır.</summary>
    public class FavoritesController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CurrentUser _user;

        public FavoritesController(AppDbContext db, CurrentUser user)
        {
            _db = db;
            _user = user;
        }

        // GET: /Favorites
        public async Task<IActionResult> Index(CancellationToken ct)
        {
            var userId = await _user.GetIdAsync(ct);
            if (userId == null) return RedirectToAction("Login", "Account");
            ViewData["Title"] = L.T("Favorilerim");

            var teams = await _db.FavoriteTeams.Where(f => f.UserId == userId)
                .Include(f => f.Team).ThenInclude(t => t.Game)
                .OrderBy(f => f.Team.Name)
                .Select(f => f.Team)
                .ToListAsync(ct);
            var teamIds = teams.Select(t => t.Id).ToList();

            IQueryable<Match> Matches() => _db.Matches
                .Where(m => m.Opponents.Any(o => teamIds.Contains(o.TeamId)))
                .Include(m => m.Tournament).ThenInclude(t => t.Game)
                .Include(m => m.Opponents).ThenInclude(o => o.Team)
                .Include(m => m.Streams)
                .AsSplitQuery();

            return View(new FavoritesViewModel
            {
                Teams = teams,
                Live = await Matches().Where(m => m.Status == MatchStatus.Live).ToListAsync(ct),
                Upcoming = await Matches().Where(m => m.Status == MatchStatus.Upcoming).OrderBy(m => m.ScheduledAt).Take(10).ToListAsync(ct),
                Recent = await Matches().Where(m => m.Status == MatchStatus.Finished).OrderByDescending(m => m.EndAt ?? m.ScheduledAt).Take(10).ToListAsync(ct)
            });
        }

        // POST: /Favorites/Toggle
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Toggle(int teamId, string? returnUrl, CancellationToken ct)
        {
            var userId = await _user.GetIdAsync(ct);
            if (userId == null) return RedirectToAction("Login", "Account");

            var existing = await _db.FavoriteTeams.FirstOrDefaultAsync(f => f.UserId == userId && f.TeamId == teamId, ct);
            if (existing != null)
            {
                _db.FavoriteTeams.Remove(existing);
            }
            else if (await _db.Teams.AnyAsync(t => t.Id == teamId, ct))
            {
                _db.FavoriteTeams.Add(new FavoriteTeam { UserId = userId.Value, TeamId = teamId });
            }
            await _db.SaveChangesAsync(ct);

            return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction("Details", "Teams", new { id = teamId });
        }
    }
}
