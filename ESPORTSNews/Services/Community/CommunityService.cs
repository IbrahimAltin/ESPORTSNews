using ESPORTSNews.Data;
using ESPORTSNews.Models.Community;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Services.Live;
using Microsoft.EntityFrameworkCore;
using ESPORTSNews.Services.Esports;
using Microsoft.Extensions.Options;
using CommunityEntity = ESPORTSNews.Models.Community.Community;

namespace ESPORTSNews.Services.Community
{
    public enum PostSort { Active, New, Top }

    public record PostListItem(Post Post, string Excerpt);

    /// <summary>Topluluk işlemleri (Faz 5): konular, yorumlar, üyelik, takip, beğeni, anket, rapor ve bildirimler.</summary>
    public class CommunityService
    {
        private readonly AppDbContext _db;
        private readonly LiveNotifier _notifier;
        private readonly ContentFormatter _format;
        private readonly CommunityOptions _options;

        public CommunityService(AppDbContext db, LiveNotifier notifier, ContentFormatter format, IOptions<CommunityOptions> options)
        {
            _db = db;
            _notifier = notifier;
            _format = format;
            _options = options.Value;
        }

        public CommunityOptions Options => _options;

        // ---------- Okuma ----------

        public Task<List<CommunityEntity>> GetCommunitiesAsync(CancellationToken ct) =>
            _db.Communities.AsNoTracking().Include(c => c.Game).OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name).ToListAsync(ct);

        public Task<CommunityEntity?> GetCommunityAsync(string slug, CancellationToken ct) =>
            _db.Communities.AsNoTracking().Include(c => c.Game).FirstOrDefaultAsync(c => c.Slug == slug, ct);

        public async Task<Dictionary<int, (int Members, int Posts)>> GetCommunityStatsAsync(CancellationToken ct)
        {
            var members = await _db.CommunityMembers.GroupBy(m => m.CommunityId).Select(g => new { g.Key, C = g.Count() }).ToListAsync(ct);
            var posts = await _db.Posts.Where(p => !p.IsHidden).GroupBy(p => p.CommunityId).Select(g => new { g.Key, C = g.Count() }).ToListAsync(ct);
            var ids = members.Select(m => m.Key).Union(posts.Select(p => p.Key));
            return ids.ToDictionary(id => id, id => (members.FirstOrDefault(m => m.Key == id)?.C ?? 0, posts.FirstOrDefault(p => p.Key == id)?.C ?? 0));
        }

        public async Task<HashSet<int>> GetJoinedCommunityIdsAsync(int? userId, CancellationToken ct) =>
            userId == null ? new() : (await _db.CommunityMembers.Where(m => m.UserId == userId).Select(m => m.CommunityId).ToListAsync(ct)).ToHashSet();

        /// <summary>Konu listesi. communityIds boşsa tümü; yetkililer gizli konuları da görür.</summary>
        public async Task<(List<PostListItem> Items, int Total)> GetPostsAsync(IReadOnlyCollection<int>? communityIds, PostSort sort,
            int page, bool includeHidden, CancellationToken ct, string? query = null)
        {
            var q = _db.Posts.AsNoTracking().Include(p => p.Community).Include(p => p.Author).Include(p => p.Polls).AsQueryable();
            if (communityIds != null) q = q.Where(p => communityIds.Contains(p.CommunityId));
            if (!includeHidden) q = q.Where(p => !p.IsHidden);
            if (!string.IsNullOrWhiteSpace(query)) q = q.Where(p => p.Title.Contains(query) || p.Body.Contains(query));

            var total = await q.CountAsync(ct);
            q = sort switch
            {
                PostSort.New => q.OrderByDescending(p => p.IsPinned && communityIds != null).ThenByDescending(p => p.CreatedAt),
                PostSort.Top => q.OrderByDescending(p => p.LikeCount * 2 + p.CommentCount).ThenByDescending(p => p.CreatedAt),
                _ => q.OrderByDescending(p => p.IsPinned && communityIds != null).ThenByDescending(p => p.LastActivityAt)
            };
            var size = _options.PostsPageSize;
            var list = await q.Skip((Math.Max(1, page) - 1) * size).Take(size).AsSplitQuery().ToListAsync(ct);
            return (list.Select(p => new PostListItem(p, ContentFormatter.Excerpt(p.Body))).ToList(), total);
        }

        public Task<Post?> GetPostAsync(int id, CancellationToken ct) =>
            _db.Posts.AsNoTracking()
                .Include(p => p.Community).ThenInclude(c => c.Game)
                .Include(p => p.Author)
                .Include(p => p.Team)
                .Include(p => p.Tournament)
                .Include(p => p.Match!).ThenInclude(m => m.Opponents).ThenInclude(o => o.Team)
                .Include(p => p.Polls).ThenInclude(pl => pl.Options)
                .Include(p => p.Polls).ThenInclude(pl => pl.Votes)
                .AsSplitQuery()
                .FirstOrDefaultAsync(p => p.Id == id, ct);

        public Task<List<Comment>> GetCommentsAsync(int postId, CancellationToken ct) =>
            _db.Comments.AsNoTracking().Include(c => c.Author)
                .Where(c => c.PostId == postId)
                .OrderBy(c => c.CreatedAt)
                .Take(_options.CommentsPageSize * 3)
                .ToListAsync(ct);

        public async Task<(bool Following, bool Liked, HashSet<int> LikedComments, Dictionary<int, int> Votes)> GetUserStateAsync(
            int postId, int? userId, CancellationToken ct)
        {
            if (userId == null) return (false, false, new(), new());
            var following = await _db.PostFollows.AnyAsync(f => f.PostId == postId && f.UserId == userId, ct);
            var liked = await _db.PostLikes.AnyAsync(l => l.PostId == postId && l.UserId == userId, ct);
            var likedComments = (await _db.CommentLikes.Where(l => l.UserId == userId && l.Comment.PostId == postId)
                .Select(l => l.CommentId).ToListAsync(ct)).ToHashSet();
            var votes = await _db.PollVotes.Where(v => v.UserId == userId && v.Poll.PostId == postId)
                .ToDictionaryAsync(v => v.PollId, v => v.OptionId, ct);
            return (following, liked, likedComments, votes);
        }

        // ---------- Üyelik, takip, beğeni ----------

        public async Task<bool> ToggleMembershipAsync(int communityId, int userId, CancellationToken ct)
        {
            var m = await _db.CommunityMembers.FirstOrDefaultAsync(x => x.CommunityId == communityId && x.UserId == userId, ct);
            if (m != null) _db.CommunityMembers.Remove(m);
            else _db.CommunityMembers.Add(new CommunityMember { CommunityId = communityId, UserId = userId });
            await _db.SaveChangesAsync(ct);
            return m == null;
        }

        public async Task<bool> ToggleFollowAsync(int postId, int userId, CancellationToken ct)
        {
            var f = await _db.PostFollows.FirstOrDefaultAsync(x => x.PostId == postId && x.UserId == userId, ct);
            if (f != null) _db.PostFollows.Remove(f);
            else _db.PostFollows.Add(new PostFollow { PostId = postId, UserId = userId });
            await _db.SaveChangesAsync(ct);
            return f == null;
        }

        public async Task<int> TogglePostLikeAsync(int postId, int userId, CancellationToken ct)
        {
            var l = await _db.PostLikes.FirstOrDefaultAsync(x => x.PostId == postId && x.UserId == userId, ct);
            if (l != null) _db.PostLikes.Remove(l);
            else _db.PostLikes.Add(new PostLike { PostId = postId, UserId = userId });
            await _db.SaveChangesAsync(ct);
            var count = await _db.PostLikes.CountAsync(x => x.PostId == postId, ct);
            await _db.Posts.Where(p => p.Id == postId).ExecuteUpdateAsync(u => u.SetProperty(p => p.LikeCount, count), ct);
            return count;
        }

        public async Task<int> ToggleCommentLikeAsync(int commentId, int userId, CancellationToken ct)
        {
            var l = await _db.CommentLikes.FirstOrDefaultAsync(x => x.CommentId == commentId && x.UserId == userId, ct);
            if (l != null) _db.CommentLikes.Remove(l);
            else _db.CommentLikes.Add(new CommentLike { CommentId = commentId, UserId = userId });
            await _db.SaveChangesAsync(ct);
            var count = await _db.CommentLikes.CountAsync(x => x.CommentId == commentId, ct);
            await _db.Comments.Where(c => c.Id == commentId).ExecuteUpdateAsync(u => u.SetProperty(c => c.LikeCount, count), ct);
            return count;
        }

        // ---------- Konular (editör) ----------

        public record PostInput(int CommunityId, string Title, string Body, int? TeamId, int? TournamentId, int? MatchId,
            string? PollQuestion, List<string>? PollOptions, DateTime? PollClosesAt);

        public async Task<Post> CreatePostAsync(SessionUser author, PostInput input, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var post = new Post
            {
                CommunityId = input.CommunityId,
                AuthorId = author.Id,
                Title = _format.Clean(input.Title),
                Body = _format.Clean(input.Body),
                TeamId = input.TeamId,
                TournamentId = input.TournamentId,
                MatchId = input.MatchId,
                CreatedAt = now,
                LastActivityAt = now
            };
            _db.Posts.Add(post);
            AddPoll(post, input);
            // Yazar kendi konusunu otomatik takip eder.
            _db.PostFollows.Add(new PostFollow { Post = post, UserId = author.Id });
            await _db.SaveChangesAsync(ct);

            // Topluluk üyelerine bildirim.
            var community = await _db.Communities.AsNoTracking().FirstAsync(c => c.Id == post.CommunityId, ct);
            var members = await _db.CommunityMembers.Where(m => m.CommunityId == post.CommunityId && m.UserId != author.Id)
                .Select(m => m.UserId).ToListAsync(ct);
            await NotifyAsync(members, NotificationType.NewPost, _ => $"{community.Name}: {Short(post.Title, 120)}",
                lang => L.For(lang, "{0} yeni bir konu açtı", author.Username), PostUrl(post), post.Id, ct);
            return post;
        }

        public async Task UpdatePostAsync(int postId, PostInput input, CancellationToken ct)
        {
            var post = await _db.Posts.Include(p => p.Polls).ThenInclude(p => p.Votes).FirstAsync(p => p.Id == postId, ct);
            post.CommunityId = input.CommunityId;
            post.Title = _format.Clean(input.Title);
            post.Body = _format.Clean(input.Body);
            post.TeamId = input.TeamId;
            post.TournamentId = input.TournamentId;
            post.MatchId = input.MatchId;
            post.UpdatedAt = DateTime.UtcNow;
            // Henüz oy almamış bir anket yoksa ve yeni anket girildiyse ekle; oy almış anketler korunur.
            if (!post.Polls.Any()) AddPoll(post, input);
            await _db.SaveChangesAsync(ct);
        }

        private void AddPoll(Post post, PostInput input)
        {
            var options = (input.PollOptions ?? new()).Select(o => _format.Clean(o)).Where(o => o.Length > 0).Distinct().Take(10).ToList();
            if (string.IsNullOrWhiteSpace(input.PollQuestion) || options.Count < 2) return;
            var poll = new Poll
            {
                Post = post,
                Question = _format.Clean(input.PollQuestion),
                ClosesAt = input.PollClosesAt?.ToUniversalTime()
            };
            for (var i = 0; i < options.Count; i++) poll.Options.Add(new PollOption { Text = Short(options[i], 120), DisplayOrder = i });
            _db.Polls.Add(poll);
        }

        public async Task DeletePostAsync(int postId, CancellationToken ct)
        {
            // Bağlı kayıtlar: yorum beğenileri ve yanıt ilişkisi cascade olmadığı için önce elle silinir.
            await _db.CommentLikes.Where(l => l.Comment.PostId == postId).ExecuteDeleteAsync(ct);
            await _db.Comments.Where(c => c.PostId == postId && c.ParentId != null).ExecuteDeleteAsync(ct);
            await _db.Comments.Where(c => c.PostId == postId).ExecuteDeleteAsync(ct);
            await _db.PollVotes.Where(v => v.Poll.PostId == postId).ExecuteDeleteAsync(ct);
            await _db.Reports.Where(r => r.TargetType == ReportTarget.Post && r.TargetId == postId).ExecuteDeleteAsync(ct);
            await _db.Posts.Where(p => p.Id == postId).ExecuteDeleteAsync(ct);
        }

        // ---------- Yorumlar ----------

        /// <summary>Yorum ekler. Hata varsa açıklamasını döner.</summary>
        public async Task<(Comment? Comment, string? Error)> AddCommentAsync(SessionUser user, int postId, int? parentId, string body, CancellationToken ct)
        {
            if (user.IsMuted) return (null, L.T("Hesabın geçici olarak yorum yazamıyor."));
            body = _format.Clean(body);
            if (body.Length < 2) return (null, L.T("Yorum çok kısa."));
            if (body.Length > 4000) return (null, "Yorum en fazla 4000 karakter olabilir.");

            var post = await _db.Posts.FirstOrDefaultAsync(p => p.Id == postId, ct);
            if (post == null || (post.IsHidden && !user.CanModerate)) return (null, L.T("Konu bulunamadı."));
            if (post.IsLocked && !user.CanModerate) return (null, L.T("Bu konu yoruma kapatıldı."));

            var since = DateTime.UtcNow.AddMinutes(-1);
            if (!user.CanModerate && await _db.Comments.CountAsync(c => c.AuthorId == user.Id && c.CreatedAt >= since, ct) >= _options.MaxCommentsPerMinute)
                return (null, L.T("Çok hızlı yorum yazıyorsun, biraz bekleyip tekrar dene."));

            Comment? parent = null;
            if (parentId != null)
            {
                parent = await _db.Comments.FirstOrDefaultAsync(c => c.Id == parentId && c.PostId == postId, ct);
                if (parent == null) return (null, L.T("Yanıtlanan yorum bulunamadı."));
                // Tek seviye yanıt: yanıta yanıt, ana yoruma bağlanır.
                if (parent.ParentId != null) parent = await _db.Comments.FirstAsync(c => c.Id == parent.ParentId, ct);
            }

            var comment = new Comment { PostId = postId, AuthorId = user.Id, ParentId = parent?.Id, Body = body };
            _db.Comments.Add(comment);
            post.CommentCount += 1;
            post.LastActivityAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            var url = PostUrl(post) + $"#yorum-{comment.Id}";
            var notified = new HashSet<int> { user.Id };
            if (parent != null && notified.Add(parent.AuthorId))
                await NotifyAsync(new[] { parent.AuthorId }, NotificationType.Reply, lang => L.For(lang, "{0} yorumuna yanıt verdi", user.Username),
                    _ => Short(post.Title, 120), url, post.Id, ct);
            var followers = await _db.PostFollows.Where(f => f.PostId == postId).Select(f => f.UserId).ToListAsync(ct);
            await NotifyAsync(followers.Where(notified.Add).ToList(), NotificationType.NewComment, lang => L.For(lang, "Yeni yorum: {0}", Short(post.Title, 120)),
                _ => $"{user.Username}: {Short(ContentFormatter.Excerpt(body, 100), 100)}", url, post.Id, ct);
            return (comment, null);
        }

        public async Task<bool> EditCommentAsync(int commentId, SessionUser user, string body, CancellationToken ct)
        {
            var c = await _db.Comments.FirstOrDefaultAsync(x => x.Id == commentId, ct);
            if (c == null || c.AuthorId != user.Id || c.IsDeleted) return false;
            body = _format.Clean(body);
            if (body.Length < 2 || body.Length > 4000) return false;
            c.Body = body;
            c.EditedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return true;
        }

        /// <summary>Yazar ya da moderatör siler; yanıtlar korunur, metin gizlenir.</summary>
        public async Task<int?> DeleteCommentAsync(int commentId, SessionUser user, CancellationToken ct)
        {
            var c = await _db.Comments.FirstOrDefaultAsync(x => x.Id == commentId, ct);
            if (c == null || (c.AuthorId != user.Id && !user.CanModerate)) return null;
            c.IsDeleted = true;
            c.Body = "";
            await _db.SaveChangesAsync(ct);
            return c.PostId;
        }

        // ---------- Anket ----------

        public async Task<string?> VoteAsync(int pollId, int optionId, int userId, CancellationToken ct)
        {
            var poll = await _db.Polls.Include(p => p.Options).FirstOrDefaultAsync(p => p.Id == pollId, ct);
            if (poll == null || poll.Options.All(o => o.Id != optionId)) return L.T("Anket bulunamadı.");
            if (!poll.IsOpen(DateTime.UtcNow)) return L.T("Bu anket oylamaya kapandı.");
            var vote = await _db.PollVotes.FirstOrDefaultAsync(v => v.PollId == pollId && v.UserId == userId, ct);
            if (vote == null) _db.PollVotes.Add(new PollVote { PollId = pollId, OptionId = optionId, UserId = userId });
            else { vote.OptionId = optionId; vote.CreatedAt = DateTime.UtcNow; }
            await _db.SaveChangesAsync(ct);
            return null;
        }

        // ---------- Rapor ve moderasyon ----------

        public async Task<string?> ReportAsync(int userId, ReportTarget target, int targetId, string reason, CancellationToken ct)
        {
            var since = DateTime.UtcNow.AddDays(-1);
            if (await _db.Reports.CountAsync(r => r.ReporterId == userId && r.CreatedAt >= since, ct) >= _options.MaxReportsPerDay)
                return L.T("Bugün için rapor sınırına ulaştın.");
            if (await _db.Reports.AnyAsync(r => r.ReporterId == userId && r.TargetType == target && r.TargetId == targetId && r.ResolvedAt == null, ct))
                return null;
            _db.Reports.Add(new Report { ReporterId = userId, TargetType = target, TargetId = targetId, Reason = Short(_format.Clean(reason), 300) });
            await _db.SaveChangesAsync(ct);
            return null;
        }

        public async Task SetPostFlagsAsync(int postId, bool? hidden, bool? locked, bool? pinned, CancellationToken ct)
        {
            var post = await _db.Posts.FirstAsync(p => p.Id == postId, ct);
            if (hidden != null) post.IsHidden = hidden.Value;
            if (locked != null) post.IsLocked = locked.Value;
            if (pinned != null) post.IsPinned = pinned.Value;
            await _db.SaveChangesAsync(ct);
        }

        public async Task<int?> SetCommentHiddenAsync(int commentId, bool hidden, CancellationToken ct)
        {
            var c = await _db.Comments.FirstOrDefaultAsync(x => x.Id == commentId, ct);
            if (c == null) return null;
            c.IsHidden = hidden;
            await _db.SaveChangesAsync(ct);
            return c.PostId;
        }

        // ---------- Bildirim ----------

        /// <summary>Başlık ve metin, alıcının site diliyle (User.PreferredLanguage) yazılır.</summary>
        private async Task NotifyAsync(IReadOnlyCollection<int> userIds, NotificationType type, Func<string?, string> title, Func<string?, string?> body, string url, int postId, CancellationToken ct)
        {
            if (userIds.Count == 0) return;
            var ids = userIds.Distinct().ToList();
            var langs = await _db.Users.Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.PreferredLanguage, ct);
            var list = ids.Select(id =>
            {
                var lang = langs.GetValueOrDefault(id);
                var b = body(lang);
                return new Notification
                {
                    UserId = id, Type = type, Title = Short(title(lang), 200), Body = b == null ? null : Short(b, 400), Url = url, PostId = postId
                };
            }).ToList();
            _db.Notifications.AddRange(list);
            await _db.SaveChangesAsync(ct);
            var unread = await _db.Notifications.Where(n => userIds.Contains(n.UserId) && n.ReadAt == null)
                .GroupBy(n => n.UserId).Select(g => new { g.Key, C = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.C, ct);
            foreach (var n in list)
                await _notifier.NotifyUserAsync(n.UserId, new { n.Id, n.Title, n.Body, n.Url, type = n.Type.ToString(), unread = unread.GetValueOrDefault(n.UserId) }, ct);
        }

        public static string PostUrl(Post p) => $"/Community/Post/{p.Id}/{Slug.From(p.Title)}";

        private static string Short(string s, int max) => s.Length <= max ? s : s[..(max - 1)].TrimEnd() + "…";
    }
}
