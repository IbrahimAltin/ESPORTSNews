using ESPORTSNews.Data;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Live
{
    /// <summary>Oturumdaki kullanıcıyı (Session "Username") istek başına bir kez çözer.</summary>
    public class CurrentUser
    {
        private readonly IHttpContextAccessor _http;
        private readonly AppDbContext _db;
        private bool _loaded;
        private int? _id;

        public CurrentUser(IHttpContextAccessor http, AppDbContext db)
        {
            _http = http;
            _db = db;
        }

        public string? Username => _http.HttpContext?.Session.GetString("Username");

        public bool IsSignedIn => !string.IsNullOrEmpty(Username);

        public async Task<int?> GetIdAsync(CancellationToken ct = default)
        {
            if (_loaded) return _id;
            _loaded = true;
            var name = Username;
            if (string.IsNullOrEmpty(name)) return null;
            _id = await _db.Users.Where(u => u.Username == name).Select(u => (int?)u.Id).FirstOrDefaultAsync(ct);
            return _id;
        }

        public async Task<int> UnreadCountAsync(CancellationToken ct = default)
        {
            var id = await GetIdAsync(ct);
            return id == null ? 0 : await _db.Notifications.CountAsync(n => n.UserId == id && n.ReadAt == null, ct);
        }
    }
}
