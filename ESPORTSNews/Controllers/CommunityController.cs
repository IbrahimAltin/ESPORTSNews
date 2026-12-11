using ESPORTSNews.Data;
using ESPORTSNews.Models.Community;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Services.Community;
using ESPORTSNews.Services.Live;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Controllers
{
    /// <summary>
    /// Topluluk (Faz 5). Herkes okur; üyeler katılır, takip eder, yorum yazar, beğenir ve oy verir;
    /// yalnızca Editör (ve üstü) konu açar; Moderatör gizler, kilitler, sabitler.
    /// </summary>
    [Route("Community")]
    public class CommunityController : Controller
    {
        private readonly CommunityService _community;
        private readonly CurrentUser _current;
        private readonly AppDbContext _db;

        public CommunityController(CommunityService community, CurrentUser current, AppDbContext db)
        {
            _community = community;
            _current = current;
            _db = db;
        }

        // GET /Community?sort=active&feed=joined&q=&page=1
        [HttpGet("")]
        public async Task<IActionResult> Index(PostSort sort = PostSort.Active, string? feed = null, string? q = null, int page = 1, CancellationToken ct = default)
        {
            ViewData["Title"] = L.T("Topluluk");
            var user = await _current.GetAsync(ct);
            var vm = await BuildListAsync(null, user, sort, feed, q, page, ct);
            return View("Index", vm);
        }

        // GET /Community/cs2
        [HttpGet("{slug}")]
        public async Task<IActionResult> Show(string slug, PostSort sort = PostSort.Active, int page = 1, CancellationToken ct = default)
        {
            var community = await _community.GetCommunityAsync(slug, ct);
            if (community == null) return NotFound();
            ViewData["Title"] = L.T("{0} topluluğu", community.Name);
            var user = await _current.GetAsync(ct);
            var vm = await BuildListAsync(community, user, sort, null, null, page, ct);
            return View("Index", vm);
        }

        private async Task<CommunityIndexViewModel> BuildListAsync(Models.Community.Community? current, SessionUser? user, PostSort sort,
            string? feed, string? q, int page, CancellationToken ct)
        {
            var communities = await _community.GetCommunitiesAsync(ct);
            var joined = await _community.GetJoinedCommunityIdsAsync(user?.Id, ct);
            IReadOnlyCollection<int>? ids = current != null ? new[] { current.Id } : feed == "joined" && user != null ? joined : null;
            var (posts, total) = await _community.GetPostsAsync(ids, sort, page, user?.CanModerate == true, ct, q);
            return new CommunityIndexViewModel
            {
                Communities = communities,
                Stats = await _community.GetCommunityStatsAsync(ct),
                Joined = joined,
                Current = current,
                Posts = posts,
                Total = total,
                Page = Math.Max(1, page),
                PageSize = _community.Options.PostsPageSize,
                Sort = sort,
                Feed = current == null ? feed : null,
                Query = q,
                User = user
            };
        }

        // GET /Community/Post/12/konu-basligi
        [HttpGet("Post/{id:int}/{slug?}")]
        public async Task<IActionResult> Post(int id, string? slug, CancellationToken ct)
        {
            var post = await _community.GetPostAsync(id, ct);
            var user = await _current.GetAsync(ct);
            if (post == null || (post.IsHidden && user?.CanModerate != true)) return NotFound();
            ViewData["Title"] = post.Title;
            var state = await _community.GetUserStateAsync(id, user?.Id, ct);
            return View(new PostDetailsViewModel
            {
                Post = post,
                Comments = await _community.GetCommentsAsync(id, ct),
                User = user,
                Following = state.Following,
                Liked = state.Liked,
                LikedComments = state.LikedComments,
                MyVotes = state.Votes,
                IsMember = user != null && await _db.CommunityMembers.AnyAsync(m => m.CommunityId == post.CommunityId && m.UserId == user.Id, ct),
                Error = TempData["CommunityError"] as string
            });
        }

        // ---------- Editör: konu aç / düzenle ----------

        [HttpGet("New")]
        public async Task<IActionResult> New(string? community, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            if (!user.CanPost) return Forbidden();
            ViewData["Title"] = L.T("Yeni konu");
            var vm = new PostEditViewModel();
            await FillEditListsAsync(vm, ct);
            vm.CommunityId = vm.Communities.FirstOrDefault(c => c.Slug == community)?.Id ?? vm.Communities.FirstOrDefault()?.Id ?? 0;
            return View("Edit", vm);
        }

        [HttpGet("Edit/{id:int}")]
        public async Task<IActionResult> Edit(int id, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            var post = await _community.GetPostAsync(id, ct);
            if (post == null) return NotFound();
            if (!(user.CanModerate || (user.CanPost && post.AuthorId == user.Id))) return Forbidden();
            ViewData["Title"] = L.T("Konuyu düzenle");
            var poll = post.Polls.FirstOrDefault();
            var vm = new PostEditViewModel
            {
                Id = post.Id, CommunityId = post.CommunityId, Title = post.Title, Body = post.Body,
                TeamId = post.TeamId, TournamentId = post.TournamentId, MatchId = post.MatchId,
                HasPoll = poll != null, PollQuestion = poll?.Question,
                PollOptions = poll == null ? null : string.Join("\n", poll.Options.OrderBy(o => o.DisplayOrder).Select(o => o.Text)),
                PollClosesAt = poll?.ClosesAt
            };
            await FillEditListsAsync(vm, ct);
            return View(vm);
        }

        [HttpPost("Save")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(PostEditViewModel input, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            if (!user.CanPost) return Forbidden();

            Post? existing = null;
            if (input.Id != null)
            {
                existing = await _db.Posts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == input.Id, ct);
                if (existing == null) return NotFound();
                if (!(user.CanModerate || existing.AuthorId == user.Id)) return Forbidden();
            }

            input.Title = (input.Title ?? "").Trim();
            input.Body = (input.Body ?? "").Trim();
            string? error = null;
            if (input.Title.Length < 5 || input.Title.Length > 200) error = L.T("Başlık 5 ile 200 karakter arasında olmalı.");
            else if (input.Body.Length < 10 || input.Body.Length > 20000) error = L.T("İçerik 10 ile 20.000 karakter arasında olmalı.");
            else if (!await _db.Communities.AnyAsync(c => c.Id == input.CommunityId, ct)) error = L.T("Topluluk seçin.");
            var options = (input.PollOptions ?? "").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
            if (error == null && !string.IsNullOrWhiteSpace(input.PollQuestion) && options.Count < 2) error = L.T("Anket için en az iki seçenek yazın (her satıra bir seçenek).");
            if (error != null)
            {
                input.Error = error;
                await FillEditListsAsync(input, ct);
                return View("Edit", input);
            }

            DateTime? closes = input.PollClosesAt == null ? null
                : TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(input.PollClosesAt.Value, DateTimeKind.Unspecified), Istanbul);
            var data = new CommunityService.PostInput(input.CommunityId, input.Title, input.Body, input.TeamId, input.TournamentId,
                input.MatchId, input.PollQuestion, options, closes);

            if (existing == null)
            {
                var post = await _community.CreatePostAsync(user, data, ct);
                return LocalRedirect(Request.PathBase + CommunityService.PostUrl(post));
            }
            await _community.UpdatePostAsync(existing.Id, data, ct);
            return Redirect($"{Request.PathBase}/Community/Post/{existing.Id}");
        }

        private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

        private async Task FillEditListsAsync(PostEditViewModel vm, CancellationToken ct)
        {
            vm.Communities = await _community.GetCommunitiesAsync(ct);
            var teams = await _db.Teams.AsNoTracking().Include(t => t.Game).OrderBy(t => t.Name).Take(500)
                .Select(t => new { t.Id, t.Name, Game = t.Game.Name }).ToListAsync(ct);
            vm.Teams = teams.Select(t => (t.Id, $"{t.Name} ({t.Game})")).ToList();
            var tournaments = await _db.Tournaments.AsNoTracking().Include(t => t.Game)
                .Where(t => t.Status != TournamentStatus.Finished || t.Id == vm.TournamentId)
                .OrderBy(t => t.BeginAt).Take(300).ToListAsync(ct);
            vm.Tournaments = tournaments.Select(t => (t.Id, $"{t.Game.Name}: {t.DisplayName}")).ToList();
            var matches = await _db.Matches.AsNoTracking().Include(m => m.Opponents).ThenInclude(o => o.Team)
                .Where(m => m.Status != MatchStatus.Finished || m.Id == vm.MatchId)
                .OrderBy(m => m.ScheduledAt).Take(200).ToListAsync(ct);
            vm.Matches = matches.Select(m => (m.Id,
                $"{string.Join(" vs ", m.Opponents.OrderBy(o => o.Position).Select(o => o.Team.Acronym ?? o.Team.Name))} · " +
                (m.ScheduledAt == null ? "tarih yok" : TimeZoneInfo.ConvertTimeFromUtc(m.ScheduledAt.Value, Istanbul).ToString("dd.MM HH:mm")))).ToList();
        }

        [HttpPost("Delete/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            var post = await _db.Posts.AsNoTracking().Include(p => p.Community).FirstOrDefaultAsync(p => p.Id == id, ct);
            if (post == null) return NotFound();
            if (user == null || !(user.CanModerate || (user.CanPost && post.AuthorId == user.Id))) return Forbidden();
            await _community.DeletePostAsync(id, ct);
            return Redirect($"{Request.PathBase}/Community/{post.Community.Slug}");
        }

        // ---------- Üye işlemleri ----------

        [HttpPost("Join/{communityId:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Join(int communityId, string? returnUrl, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            if (await _db.Communities.AnyAsync(c => c.Id == communityId, ct))
                await _community.ToggleMembershipAsync(communityId, user.Id, ct);
            return Back(returnUrl);
        }

        [HttpPost("Follow/{postId:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Follow(int postId, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            if (await _db.Posts.AnyAsync(p => p.Id == postId, ct)) await _community.ToggleFollowAsync(postId, user.Id, ct);
            return Redirect($"{Request.PathBase}/Community/Post/{postId}");
        }

        [HttpPost("Like/{postId:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Like(int postId, string? returnUrl, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            var count = await _db.Posts.AnyAsync(p => p.Id == postId, ct) ? await _community.TogglePostLikeAsync(postId, user.Id, ct) : 0;
            if (IsAjax) return Json(new { count });
            return Back(returnUrl ?? $"/Community/Post/{postId}");
        }

        [HttpPost("LikeComment/{commentId:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LikeComment(int commentId, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            var c = await _db.Comments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == commentId, ct);
            if (c == null) return NotFound();
            var count = await _community.ToggleCommentLikeAsync(commentId, user.Id, ct);
            if (IsAjax) return Json(new { count });
            return Redirect($"{Request.PathBase}/Community/Post/{c.PostId}#yorum-{commentId}");
        }

        [HttpPost("Comment")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Comment(int postId, int? parentId, string body, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            var (comment, error) = await _community.AddCommentAsync(user, postId, parentId, body, ct);
            if (error != null)
            {
                TempData["CommunityError"] = error;
                return Redirect($"{Request.PathBase}/Community/Post/{postId}#yorum-yaz");
            }
            // Topluluk katkısı sadakat puanı kazandırır (günlük üst sınırlı, Faz 8).
            await HttpContext.RequestServices.GetRequiredService<ESPORTSNews.Services.Pickem.PickemService>()
                .AwardCommentAsync(user.Id, comment!.Id, ct);
            return Redirect($"{Request.PathBase}/Community/Post/{postId}#yorum-{comment.Id}");
        }

        [HttpPost("EditComment/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditComment(int id, string body, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            var c = await _db.Comments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
            if (c == null) return NotFound();
            if (!await _community.EditCommentAsync(id, user, body, ct)) TempData["CommunityError"] = L.T("Yorum düzenlenemedi.");
            return Redirect($"{Request.PathBase}/Community/Post/{c.PostId}#yorum-{id}");
        }

        [HttpPost("DeleteComment/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteComment(int id, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            var postId = await _community.DeleteCommentAsync(id, user, ct);
            return postId == null ? Forbidden() : Redirect($"{Request.PathBase}/Community/Post/{postId}#yorum-{id}");
        }

        [HttpPost("Vote")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Vote(int pollId, int optionId, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            var postId = await _db.Polls.Where(p => p.Id == pollId).Select(p => (int?)p.PostId).FirstOrDefaultAsync(ct);
            if (postId == null) return NotFound();
            var error = await _community.VoteAsync(pollId, optionId, user.Id, ct);
            if (error != null) TempData["CommunityError"] = error;
            return Redirect($"{Request.PathBase}/Community/Post/{postId}#anket-{pollId}");
        }

        [HttpPost("Report")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Report(ReportTarget target, int id, string? reason, int postId, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user == null) return RedirectToAction("Login", "Account");
            var error = await _community.ReportAsync(user.Id, target, id, string.IsNullOrWhiteSpace(reason) ? L.T("Uygunsuz içerik") : reason, ct);
            TempData["CommunityError"] = error ?? L.T("Bildirimin için teşekkürler, moderatörler inceleyecek.");
            return Redirect($"{Request.PathBase}/Community/Post/{postId}" + (target == ReportTarget.Comment ? $"#yorum-{id}" : ""));
        }

        // ---------- Moderatör ----------

        [HttpPost("Moderate/{postId:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Moderate(int postId, string action, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user?.CanModerate != true) return Forbidden();
            if (!await _db.Posts.AnyAsync(p => p.Id == postId, ct)) return NotFound();
            switch (action)
            {
                case "hide": await _community.SetPostFlagsAsync(postId, true, null, null, ct); break;
                case "unhide": await _community.SetPostFlagsAsync(postId, false, null, null, ct); break;
                case "lock": await _community.SetPostFlagsAsync(postId, null, true, null, ct); break;
                case "unlock": await _community.SetPostFlagsAsync(postId, null, false, null, ct); break;
                case "pin": await _community.SetPostFlagsAsync(postId, null, null, true, ct); break;
                case "unpin": await _community.SetPostFlagsAsync(postId, null, null, false, ct); break;
            }
            return Redirect($"{Request.PathBase}/Community/Post/{postId}");
        }

        [HttpPost("ModerateComment/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ModerateComment(int id, bool hide, CancellationToken ct)
        {
            var user = await _current.GetAsync(ct);
            if (user?.CanModerate != true) return Forbidden();
            var postId = await _community.SetCommentHiddenAsync(id, hide, ct);
            return postId == null ? NotFound() : Redirect($"{Request.PathBase}/Community/Post/{postId}#yorum-{id}");
        }

        private bool IsAjax => Request.Headers.XRequestedWith == "XMLHttpRequest";

        private IActionResult Back(string? returnUrl) => Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : Redirect(Request.PathBase + "/Community");

        private IActionResult Forbidden() => StatusCode(403, L.T("Bu işlem için yetkin yok."));
    }
}
