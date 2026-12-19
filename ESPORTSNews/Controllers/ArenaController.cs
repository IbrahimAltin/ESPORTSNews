using ESPORTSNews.Data;
using ESPORTSNews.Models.Arena;
using ESPORTSNews.Services.Arena;
using ESPORTSNews.Services.Live;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Controllers
{
    /// <summary>
    /// Arena (Faz 10): topluluk turnuvalarının evi. Faz 10a: site takımları, davetler, oyun hesapları ve takım bul panosu.
    /// </summary>
    [Route("Arena")]
    public class ArenaController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CurrentUser _current;
        private readonly SquadService _squads;
        private readonly SeasonService _seasons;

        public ArenaController(AppDbContext db, CurrentUser current, SquadService squads, SeasonService seasons)
        {
            _seasons = seasons;
            _db = db;
            _current = current;
            _squads = squads;
        }

        private IActionResult ToLogin() =>
            Redirect($"{Request.PathBase}/Account/Login?returnUrl={Uri.EscapeDataString(Request.PathBase + Request.Path + Request.QueryString)}");

        private IActionResult Back(string path, string? error, string? ok = null)
        {
            if (error != null) TempData["ArenaError"] = error;
            else if (ok != null) TempData["ArenaMessage"] = ok;
            return Redirect(Request.PathBase + path);
        }

        private Task<List<Models.Esports.Game>> GamesAsync(CancellationToken ct) =>
            _db.Games.AsNoTracking().OrderBy(g => g.DisplayOrder).ThenBy(g => g.Name).ToListAsync(ct);

        private async Task<Dictionary<int, string>> AccountsAsync(int userId, CancellationToken ct) =>
            await _db.GameAccounts.AsNoTracking().Where(a => a.UserId == userId).ToDictionaryAsync(a => a.GameId, a => a.InGameName, ct);

        // GET /Arena
        [HttpGet("")]
        public async Task<IActionResult> Index(CancellationToken ct)
        {
            ViewData["Title"] = "Arena";
            var user = await _current.GetAsync(ct);
            var vm = new ArenaHubViewModel { SignedIn = user != null };
            if (user != null)
            {
                vm.MySquads = await _squads.MySquadsAsync(user.Id, ct);
                vm.PendingInvites = await _squads.PendingCountAsync(user.Id, ct);
            }
            vm.LatestPosts = await _squads.OpenPosts().Include(p => p.User).Include(p => p.Game).Include(p => p.Squad)
                .OrderByDescending(p => p.CreatedAt).Take(6).AsNoTracking().ToListAsync(ct);
            vm.NewestSquads = await _squads.Active().Include(s => s.Game).Include(s => s.Members)
                .OrderByDescending(s => s.CreatedAt).Take(6).AsNoTracking().AsSplitQuery().ToListAsync(ct);
            vm.SquadCount = await _squads.Active().CountAsync(ct);
            vm.ActiveTournaments = await _db.ArenaTournaments.AsNoTracking().Include(t => t.Game)
                .Where(t => t.Status == ArenaTournamentStatus.Registration || t.Status == ArenaTournamentStatus.RegistrationClosed || t.Status == ArenaTournamentStatus.Running)
                .OrderBy(t => t.Status == ArenaTournamentStatus.Running ? 0 : 1).ThenBy(t => t.StartsAt).Take(3).ToListAsync(ct);
            var tids = vm.ActiveTournaments.Select(t => t.Id).ToList();
            vm.TournamentTeamCounts = await _db.ArenaEntries.Where(e => tids.Contains(e.TournamentId) && e.Status == ArenaEntryStatus.Registered)
                .GroupBy(e => e.TournamentId).Select(g => new { g.Key, C = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.C, ct);
            vm.Seasons = await ArenaSeasonController.CardsAsync(_seasons, (await _seasons.CurrentAsync(ct)).Take(3), ct);
            vm.PlayerCount = await _db.SquadMembers.Where(m => m.Squad.DisbandedAt == null).Select(m => m.UserId).Distinct().CountAsync(ct);
            vm.OpenPostCount = await _squads.OpenPosts().CountAsync(ct);
            return View(vm);
        }

        // GET /Arena/Takimlarim
        [HttpGet("Takimlarim")]
        public async Task<IActionResult> MySquads(CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            ViewData["Title"] = L.T("Takımlarım");
            return View(new MySquadsViewModel
            {
                Squads = await _squads.MySquadsAsync(user.Id, ct),
                Invites = await _squads.PendingForUserAsync(user.Id, ct)
            });
        }

        // GET /Arena/Davetler
        [HttpGet("Davetler")]
        public IActionResult Invites() => Redirect(Request.PathBase + "/Arena/Takimlarim#davetler");

        // GET /Arena/Davet/{token}: paylaşılan davet bağlantısı
        [HttpGet("Davet/{token}")]
        public async Task<IActionResult> InviteLink(string token, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var (error, _) = await _squads.ClaimAsync(user.Id, token, ct);
            return Back("/Arena/Takimlarim#davetler", error);
        }

        // POST /Arena/Davetler/{id}/Yanit
        [HttpPost("Davetler/{id:int}/Yanit")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Respond(int id, bool accept, string? inGameName, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var error = await _squads.RespondAsync(user.Id, id, accept, inGameName, ct);
            if (error == null && accept)
            {
                var squadId = await _db.SquadInvites.Where(i => i.Id == id).Select(i => i.SquadId).FirstAsync(ct);
                return Back($"/Arena/Takim/{squadId}", null, L.T("Takıma katıldın."));
            }
            return Back("/Arena/Takimlarim#davetler", error, accept ? null : L.T("Davet reddedildi."));
        }

        // GET /Arena/Takim/Yeni
        [HttpGet("Takim/Yeni")]
        public async Task<IActionResult> New(string? game, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            ViewData["Title"] = L.T("Takım kur");
            var games = await GamesAsync(ct);
            var accounts = await AccountsAsync(user.Id, ct);
            var gameId = games.FirstOrDefault(g => g.Slug == game)?.Id ?? 0;
            return View(new SquadFormViewModel
            {
                Games = games, MyAccounts = accounts, GameId = gameId,
                InGameName = gameId != 0 && accounts.TryGetValue(gameId, out var ign) ? ign : null
            });
        }

        // POST /Arena/Takim/Yeni
        [HttpPost("Takim/Yeni")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(SquadFormViewModel form, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var (error, squad) = await _squads.CreateAsync(user.Id, form.GameId, form.Name, form.Tag, form.Description, form.InGameName, ct);
            if (error == null) return Back($"/Arena/Takim/{squad!.Id}", null, L.T("Takımın kuruldu. Şimdi takım arkadaşlarını davet et."));
            ViewData["Title"] = L.T("Takım kur");
            form.Error = error;
            form.Games = await GamesAsync(ct);
            form.MyAccounts = await AccountsAsync(user.Id, ct);
            return View("New", form);
        }

        // GET /Arena/Takim/{id}
        [HttpGet("Takim/{id:int}")]
        public async Task<IActionResult> Squad(int id, CancellationToken ct)
        {
            var squad = await _squads.LoadAsync(id, ct);
            if (squad == null || squad.DisbandedAt != null || squad.IsSolo) return NotFound();
            var user = await _current.GetAsync(ct);
            ViewData["Title"] = squad.Name;
            var now = DateTime.UtcNow;
            var pending = squad.Invites.Where(i => i.Status == InviteStatus.Pending && i.ExpiresAt > now).OrderBy(i => i.CreatedAt).ToList();
            var vm = new SquadDetailViewModel
            {
                Squad = squad, Rule = SquadService.RuleFor(squad.Game.Slug), MeId = user?.Id,
                IsCaptain = user != null && squad.CaptainId == user.Id,
                IsMember = user != null && squad.Members.Any(m => m.UserId == user.Id),
                MyPending = user == null ? null : pending.FirstOrDefault(i => i.UserId == user.Id),
                InviteLink = TempData["ArenaInviteLink"] as string
            };
            if (vm.IsCaptain)
            {
                vm.PendingInvites = pending.Where(i => i.Kind == InviteKind.Invite).ToList();
                vm.PendingRequests = pending.Where(i => i.Kind == InviteKind.JoinRequest).ToList();
            }
            if (user != null) vm.MyInGameName = await _squads.InGameNameAsync(user.Id, squad.GameId, ct);
            vm.Entries = await _db.ArenaEntries.AsNoTracking().Include(e => e.Tournament)
                .Where(e => e.SquadId == id && e.Tournament.Status != ArenaTournamentStatus.Draft
                    && (e.Status == ArenaEntryStatus.Registered || e.Tournament.Status >= ArenaTournamentStatus.Running))
                .OrderByDescending(e => e.Tournament.StartsAt).Take(20).ToListAsync(ct);
            return View(vm);
        }

        // POST /Arena/Takim/{id}/Davet
        [HttpPost("Takim/{id:int}/Davet")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Invite(int id, string? identifier, string? returnUrl, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var (error, invite) = await _squads.InviteAsync(user.Id, id, identifier, ct);
            var back = Url.IsLocalUrl(returnUrl) && returnUrl!.StartsWith("/Arena/") ? returnUrl : $"/Arena/Takim/{id}";
            if (error == null && invite?.Email != null)
                TempData["ArenaInviteLink"] = $"{Request.Scheme}://{Request.Host}{Request.PathBase}/Arena/Davet/{invite.Token}";
            return Back(back, error, invite?.Email != null
                ? L.T("Davet oluşturuldu. E-posta gönderimi yakında; şimdilik aşağıdaki davet bağlantısını takım arkadaşına gönder.")
                : L.T("Davet gönderildi."));
        }

        // POST /Arena/Takim/{id}/DavetIptal
        [HttpPost("Takim/{id:int}/DavetIptal")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelInvite(int id, int inviteId, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            return Back($"/Arena/Takim/{id}", await _squads.CancelInviteAsync(user.Id, inviteId, ct), L.T("Davet geri çekildi."));
        }

        // POST /Arena/Takim/{id}/Istek: katılma isteği
        [HttpPost("Takim/{id:int}/Istek")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RequestJoin(int id, string? inGameName, string? message, string? returnUrl, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var back = Url.IsLocalUrl(returnUrl) && returnUrl!.StartsWith("/Arena/") ? returnUrl : $"/Arena/Takim/{id}";
            return Back(back, await _squads.RequestJoinAsync(user.Id, id, inGameName, message, ct), L.T("Katılma isteğin kaptana iletildi."));
        }

        // POST /Arena/Takim/{id}/IstekYanit
        [HttpPost("Takim/{id:int}/IstekYanit")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReviewRequest(int id, int inviteId, bool accept, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            return Back($"/Arena/Takim/{id}", await _squads.ReviewRequestAsync(user.Id, inviteId, accept, ct),
                accept ? L.T("Oyuncu takıma eklendi.") : L.T("İstek reddedildi."));
        }

        [HttpPost("Takim/{id:int}/Duzenle")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, string? tag, string? description, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            return Back($"/Arena/Takim/{id}", await _squads.UpdateAsync(user.Id, id, tag, description, ct), L.T("Takım bilgileri kaydedildi."));
        }

        [HttpPost("Takim/{id:int}/OyunIciAd")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetInGameName(int id, string? inGameName, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            return Back($"/Arena/Takim/{id}", await _squads.SetInGameNameAsync(user.Id, id, inGameName, ct), L.T("Oyun içi adın kaydedildi."));
        }

        [HttpPost("Takim/{id:int}/Cikar")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Kick(int id, int userId, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            return Back($"/Arena/Takim/{id}", await _squads.KickAsync(user.Id, id, userId, ct), L.T("Oyuncu takımdan çıkarıldı."));
        }

        [HttpPost("Takim/{id:int}/Kaptan")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Transfer(int id, int userId, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            return Back($"/Arena/Takim/{id}", await _squads.TransferCaptainAsync(user.Id, id, userId, ct), L.T("Kaptanlık devredildi."));
        }

        [HttpPost("Takim/{id:int}/Ayril")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Leave(int id, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var error = await _squads.LeaveAsync(user.Id, id, ct);
            return error == null ? Back("/Arena/Takimlarim", null, L.T("Takımdan ayrıldın.")) : Back($"/Arena/Takim/{id}", error);
        }

        [HttpPost("Takim/{id:int}/Dagit")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Disband(int id, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var error = await _squads.DisbandAsync(user.Id, id, ct);
            return error == null ? Back("/Arena/Takimlarim", null, L.T("Takım dağıtıldı.")) : Back($"/Arena/Takim/{id}", error);
        }

        // GET /Arena/Hesaplarim
        [HttpGet("Hesaplarim")]
        public async Task<IActionResult> Accounts(CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            ViewData["Title"] = L.T("Oyun hesaplarım");
            return View(new GameAccountsViewModel { Games = await GamesAsync(ct), Accounts = await AccountsAsync(user.Id, ct) });
        }

        [HttpPost("Hesaplarim")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveAccount(int gameId, string? inGameName, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var error = await _squads.SaveAccountAsync(user.Id, gameId, inGameName, ct);
            return Back("/Arena/Hesaplarim", error, string.IsNullOrWhiteSpace(inGameName) ? L.T("Oyun hesabı kaldırıldı.") : L.T("Oyun hesabı kaydedildi."));
        }

        // GET /Arena/TakimBul?game=cs2&kind=0
        [HttpGet("TakimBul")]
        public async Task<IActionResult> Lfg(string? game, LfgKind? kind, CancellationToken ct)
        {
            ViewData["Title"] = L.T("Takım bul");
            var user = await _current.GetAsync(ct);
            var q = _squads.OpenPosts();
            if (!string.IsNullOrEmpty(game)) q = q.Where(p => p.Game.Slug == game);
            if (kind != null) q = q.Where(p => p.Kind == kind);
            var vm = new LfgBoardViewModel
            {
                Game = game, Kind = kind, Games = await GamesAsync(ct), MeId = user?.Id, IsStaff = user?.CanModerate == true,
                Error = TempData["LfgError"] as string,
                Posts = await q.Include(p => p.User).Include(p => p.Game).Include(p => p.Squad!).ThenInclude(s => s.Members)
                    .OrderByDescending(p => p.CreatedAt).Take(60).AsNoTracking().AsSplitQuery().ToListAsync(ct)
            };
            if (user != null)
            {
                vm.MyCaptainSquads = await _squads.Active().Where(s => s.CaptainId == user.Id).Include(s => s.Game).Include(s => s.Members)
                    .OrderBy(s => s.Name).AsNoTracking().ToListAsync(ct);
                vm.MyAccounts = await AccountsAsync(user.Id, ct);
                vm.MySquadIds = (await _db.SquadMembers.Where(m => m.UserId == user.Id).Select(m => m.SquadId).ToListAsync(ct)).ToHashSet();
                vm.RequestedSquadIds = (await _db.SquadInvites.Where(i => i.UserId == user.Id && i.Status == InviteStatus.Pending && i.ExpiresAt > DateTime.UtcNow)
                    .Select(i => i.SquadId).ToListAsync(ct)).ToHashSet();
            }
            return View(vm);
        }

        [HttpPost("TakimBul/Yeni")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreatePost(LfgKind kind, int gameId, int? squadId, string? inGameName, string? role,
            string? rank, string? availability, string? message, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var error = await _squads.CreatePostAsync(user.Id, kind, gameId, squadId, inGameName, role, rank, availability, message, ct);
            if (error != null) { TempData["LfgError"] = error; return Redirect(Request.PathBase + "/Arena/TakimBul#ilan-ver"); }
            return Back("/Arena/TakimBul", null, L.T("İlanın yayında. 14 gün sonra kendiliğinden kapanır."));
        }

        // POST /Arena/TakimBul/{id}/Davet: kaptan, takım arayan oyuncuyu takımına davet eder
        [HttpPost("TakimBul/{id:int}/Davet")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> InviteFromPost(int id, int squadId, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            var username = await _squads.OpenPosts().Where(p => p.Id == id && p.Kind == LfgKind.PlayerLookingForTeam)
                .Select(p => p.User.Username).FirstOrDefaultAsync(ct);
            if (username == null) return Back("/Arena/TakimBul", L.T("İlan bulunamadı."));
            var (error, _) = await _squads.InviteAsync(user.Id, squadId, username, ct);
            return Back("/Arena/TakimBul", error, L.T("{0} adlı oyuncuya davet gönderildi.", username));
        }

        [HttpPost("TakimBul/{id:int}/Kapat")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ClosePost(int id, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return ToLogin();
            return Back("/Arena/TakimBul", await _squads.ClosePostAsync(user.Id, id, user.CanModerate, ct), L.T("İlan kapatıldı."));
        }
    }
}
