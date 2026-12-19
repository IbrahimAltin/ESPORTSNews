using ESPORTSNews.Data;
using ESPORTSNews.Models.Arena;
using ESPORTSNews.Services.Arena;
using ESPORTSNews.Services.I18n;
using ESPORTSNews.Services.Live;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Controllers
{
    public class ArenaSeasonListViewModel
    {
        public List<ArenaSeasonCard> Seasons { get; set; } = new();
    }

    /// <summary>Sezon kartı: sezon, durum ve lider ya da şampiyon.</summary>
    public class ArenaSeasonCard
    {
        public ArenaSeason Season { get; set; } = null!;
        public ArenaSeasonState State { get; set; }
        public string? Leader { get; set; }
        public int LeaderPoints { get; set; }
        public string? Champion { get; set; }
        public int Teams { get; set; }
        public int Tournaments { get; set; }
    }

    public class ArenaSeasonViewModel
    {
        public ArenaSeasonStandings Standings { get; set; } = null!;
        /// <summary>Üyenin sezonda oynadığı takımlar (sıralamada vurgulanır).</summary>
        public HashSet<int> MySquadIds { get; set; } = new();
        public bool IsStaff { get; set; }
        public Dictionary<int, int> TeamCounts { get; set; } = new();
    }

    /// <summary>Aylık sezonlar (Faz 11a-2): sezon listesi ve sezon sıralaması.</summary>
    [Route("Arena")]
    public class ArenaSeasonController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CurrentUser _current;
        private readonly SeasonService _seasons;

        public ArenaSeasonController(AppDbContext db, CurrentUser current, SeasonService seasons)
        {
            _db = db;
            _current = current;
            _seasons = seasons;
        }

        public static async Task<List<ArenaSeasonCard>> CardsAsync(SeasonService seasons, IEnumerable<(ArenaSeason Season, ArenaSeasonState State, ArenaTournament? Final)> list, CancellationToken ct)
        {
            var cards = new List<ArenaSeasonCard>();
            foreach (var (s, state, _) in list)
            {
                var card = new ArenaSeasonCard { Season = s, State = state };
                if (state != ArenaSeasonState.Upcoming)
                {
                    var st = await seasons.StandingsAsync(s.Id, ct);
                    if (st != null)
                    {
                        card.Leader = st.Rows.FirstOrDefault()?.Name;
                        card.LeaderPoints = st.Rows.FirstOrDefault()?.Points ?? 0;
                        card.Champion = st.Champion;
                        card.Teams = st.Rows.Count;
                        card.Tournaments = st.Tournaments.Count;
                    }
                }
                cards.Add(card);
            }
            return cards;
        }

        // GET /Arena/Sezonlar
        [HttpGet("Sezonlar")]
        public async Task<IActionResult> List(CancellationToken ct)
        {
            ViewData["Title"] = L.T("Sezonlar");
            ViewData["Description"] = L.T("Arena aylık sezonları: turnuvalardan sezon puanı topla, sezon finaline çık.");
            var list = await _seasons.ListAsync(false, ct);
            return View("~/Views/Arena/Seasons.cshtml", new ArenaSeasonListViewModel { Seasons = await CardsAsync(_seasons, list.Take(24), ct) });
        }

        // GET /Arena/Sezon/{id}/{slug?}
        [HttpGet("Sezon/{id:int}/{slug?}")]
        public async Task<IActionResult> Details(int id, string? slug, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            var st = await _seasons.StandingsAsync(id, ct);
            if (st == null || (!st.Season.IsPublished && user?.CanModerate != true)) return NotFound();
            if (slug != st.Season.Slug) return RedirectPermanent($"{Request.PathBase}{SeasonService.SeasonUrl(st.Season)}");
            ViewData["Title"] = st.Season.Name;
            ViewData["Description"] = L.T("{0} sezon sıralaması, turnuvaları ve sezon finali.", st.Season.Name);
            var vm = new ArenaSeasonViewModel { Standings = st, IsStaff = user?.CanModerate == true };
            var ids = st.Tournaments.Select(t => t.Id).ToList();
            if (st.Final != null) ids.Add(st.Final.Id);
            vm.TeamCounts = await _db.ArenaEntries.Where(e => ids.Contains(e.TournamentId) && e.Status == ArenaEntryStatus.Registered)
                .GroupBy(e => e.TournamentId).Select(g => new { g.Key, C = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.C, ct);
            if (user != null)
            {
                vm.MySquadIds = (await _db.ArenaEntryPlayers.Where(p => p.UserId == user.Id && ids.Contains(p.TournamentId))
                    .Select(p => p.Entry.SquadId).Distinct().ToListAsync(ct)).ToHashSet();
                foreach (var sq in await _db.SquadMembers.Where(m => m.UserId == user.Id && m.Squad.GameId == st.Season.GameId).Select(m => m.SquadId).ToListAsync(ct))
                    vm.MySquadIds.Add(sq);
            }
            return View("~/Views/Arena/Season.cshtml", vm);
        }
    }
}
