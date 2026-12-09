using ESPORTSNews.Data;
using ESPORTSNews.Models.Community;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Live
{
    /// <summary>Oturumdaki kullanıcının özeti.</summary>
    public record SessionUser(int Id, string Username, UserRole Role, DateTime? MutedUntil)
    {
        public bool IsEditor => Role >= UserRole.Editor;
        public bool IsModerator => Role >= UserRole.Moderator;
        public bool IsAdmin => Role == UserRole.Admin;
        public bool IsMuted => MutedUntil != null && MutedUntil > DateTime.UtcNow;
    }

    /// <summary>Oturumdaki kullanıcıyı (Session "Username") istek başına bir kez çözer.</summary>
    public class CurrentUser
    {
        private readonly IHttpContextAccessor _http;
        private readonly AppDbContext _db;
        private bool _loaded;
        private SessionUser? _user;

        public CurrentUser(IHttpContextAccessor http, AppDbContext db)
        {
            _http = http;
            _db = db;
        }

        public string? Username => _http.HttpContext?.Session.GetString("Username");

        public bool IsSignedIn => !string.IsNullOrEmpty(Username);

        public async Task<SessionUser?> GetAsync(CancellationToken ct = default)
        {
            if (_loaded) return _user;
            _loaded = true;
            var name = Username;
            if (string.IsNullOrEmpty(name)) return null;
            _user = await _db.Users.AsNoTracking().Where(u => u.Username == name)
                .Select(u => new SessionUser(u.Id, u.Username, u.Role, u.MutedUntil))
                .FirstOrDefaultAsync(ct);
            return _user;
        }

        public async Task<int?> GetIdAsync(CancellationToken ct = default) => (await GetAsync(ct))?.Id;

        public async Task<int> UnreadCountAsync(CancellationToken ct = default)
        {
            var id = await GetIdAsync(ct);
            return id == null ? 0 : await _db.Notifications.CountAsync(n => n.UserId == id && n.ReadAt == null, ct);
        }
    }
}
