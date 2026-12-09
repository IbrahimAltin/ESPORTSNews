using ESPORTSNews.Data;
using ESPORTSNews.Models.Community;
using ESPORTSNews.Services.Security;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Live
{
    /// <summary>Oturumdaki kullanıcının özeti.</summary>
    public record SessionUser(int Id, string Username, UserRole Role, DateTime? MutedUntil)
    {
        public bool CanPost => Role >= UserRole.Moderator;
        public bool CanModerate => Role >= UserRole.Admin;
        public bool IsSuperAdmin => Role == UserRole.SuperAdmin;
        public bool IsMuted => MutedUntil != null && MutedUntil > DateTime.UtcNow;
    }

    /// <summary>Oturumdaki kullanıcıyı (Session "Username") istek başına bir kez çözer.</summary>
    public class CurrentUser
    {
        private readonly IHttpContextAccessor _http;
        private readonly AppDbContext _db;
        private readonly RoleSecurity _roles;
        private bool _loaded;
        private SessionUser? _user;

        public CurrentUser(IHttpContextAccessor http, AppDbContext db, RoleSecurity roles)
        {
            _http = http;
            _db = db;
            _roles = roles;
        }

        public string? Username => _http.HttpContext?.Session.GetString("Username");

        public bool IsSignedIn => !string.IsNullOrEmpty(Username);

        public async Task<SessionUser?> GetAsync(CancellationToken ct = default)
        {
            if (_loaded) return _user;
            _loaded = true;
            var name = Username;
            if (string.IsNullOrEmpty(name)) return null;
            var row = await _db.Users.AsNoTracking().Where(u => u.Username == name)
                .Select(u => new { u.Id, u.Username, u.Role, u.RoleSignature, u.MutedUntil })
                .FirstOrDefaultAsync(ct);
            // Rol yalnızca imzası tutuyorsa geçerlidir; veritabanında elle yazılmış rol yetki vermez.
            _user = row == null ? null
                : new SessionUser(row.Id, row.Username, _roles.Effective(row.Id, row.Username, row.Role, row.RoleSignature), row.MutedUntil);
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
