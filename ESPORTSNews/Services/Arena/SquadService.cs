using System.Security.Cryptography;
using System.Text.RegularExpressions;
using ESPORTSNews.Data;
using ESPORTSNews.Models;
using ESPORTSNews.Models.Arena;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Services.I18n;
using ESPORTSNews.Services.Live;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Arena
{
    /// <summary>Bir oyunda takım kadrosu kuralı: asıl oyuncu ve yedek sayısı.</summary>
    public record SquadRule(int Starters, int Substitutes)
    {
        public int MaxMembers => Starters + Substitutes;
    }

    /// <summary>
    /// Site takımları (Faz 10a): kurma, davet (kullanıcı adı ya da e-posta), katılma isteği, kabul/ret,
    /// ayrılma, çıkarma, kaptanlık devri, dağıtma; oyun hesapları ve takım bul ilanları.
    /// Hata durumunda kullanıcıya gösterilecek (çevrilmiş) metni, başarıda null döner.
    /// </summary>
    public partial class SquadService
    {
        public const int MaxSquadsPerGame = 3;
        public const int MaxOpenLfgPosts = 3;
        public static readonly TimeSpan InviteLifetime = TimeSpan.FromDays(7);
        public static readonly TimeSpan LfgLifetime = TimeSpan.FromDays(14);

        // Oyuna göre kadro: asıl + yedek. Listede olmayan oyun 5+2 sayılır.
        private static readonly Dictionary<string, SquadRule> Rules = new(StringComparer.OrdinalIgnoreCase)
        {
            ["cs2"] = new(5, 2),
            ["valorant"] = new(5, 2),
            ["lol"] = new(5, 2),
            ["dota2"] = new(5, 2),
            ["rainbow6"] = new(5, 2),
            ["mlbb"] = new(5, 2),
            ["overwatch"] = new(5, 2),
            ["rocket-league"] = new(3, 1),
            ["apex-legends"] = new(3, 1),
            ["pubg-mobile"] = new(4, 1),
            ["call-of-duty"] = new(4, 1),
            // EA SPORTS FC: 2v2 ve Pro Clubs için (Pro Clubs 11 kişi), 1v1 turnuvalar bireysel kayıtla.
            ["ea-sports-fc"] = new(11, 4),
        };

        public static SquadRule RuleFor(string? gameSlug) =>
            gameSlug != null && Rules.TryGetValue(gameSlug, out var r) ? r : new SquadRule(5, 2);

        private readonly AppDbContext _db;
        private readonly LiveNotifier _notifier;
        private readonly ILogger<SquadService> _logger;

        public SquadService(AppDbContext db, LiveNotifier notifier, ILogger<SquadService> logger)
        {
            _db = db;
            _notifier = notifier;
            _logger = logger;
        }

        // ---------- Doğrulama ----------

        [GeneratedRegex(@"^[\p{L}\p{N}][\p{L}\p{N} ._\-]{1,30}[\p{L}\p{N}._\-]$")]
        private static partial Regex NameRegex();

        [GeneratedRegex(@"^[\p{L}\p{N}]{2,6}$")]
        private static partial Regex TagRegex();

        public static string Clean(string? s) => Regex.Replace((s ?? "").Trim(), @"\s+", " ");

        public static string? ValidateInGameName(string? ign)
        {
            var v = (ign ?? "").Trim();
            if (v.Length < 2 || v.Length > 64) return L.T("Oyun içi ad 2-64 karakter olmalı.");
            if (v.Any(char.IsControl)) return L.T("Oyun içi adda geçersiz karakter var.");
            return null;
        }

        private static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();

        // ---------- Sorgular ----------

        public IQueryable<Squad> Active() => _db.Squads.Where(s => s.DisbandedAt == null && !s.IsSolo);

        public Task<Squad?> LoadAsync(int id, CancellationToken ct) =>
            _db.Squads.Include(s => s.Game).Include(s => s.Captain)
                .Include(s => s.Members).ThenInclude(m => m.User)
                .Include(s => s.Invites).ThenInclude(i => i.User)
                .AsSplitQuery()
                .FirstOrDefaultAsync(s => s.Id == id, ct);

        public Task<List<Squad>> MySquadsAsync(int userId, CancellationToken ct) =>
            Active().Where(s => s.Members.Any(m => m.UserId == userId))
                .Include(s => s.Game).Include(s => s.Members).ThenInclude(m => m.User)
                .OrderBy(s => s.Game.DisplayOrder).ThenBy(s => s.Name).AsSplitQuery().ToListAsync(ct);

        /// <summary>Kullanıcıya gelen bekleyen davetler (kullanıcı adıyla ya da e-postasıyla).</summary>
        public async Task<List<SquadInvite>> PendingForUserAsync(int userId, CancellationToken ct)
        {
            var email = await _db.Users.Where(u => u.Id == userId).Select(u => u.Email).FirstOrDefaultAsync(ct);
            var now = DateTime.UtcNow;
            return await _db.SquadInvites.AsNoTracking()
                .Where(i => i.Kind == InviteKind.Invite && i.Status == InviteStatus.Pending && i.ExpiresAt > now
                            && i.Squad.DisbandedAt == null
                            && (i.UserId == userId || (i.UserId == null && email != null && i.Email == email)))
                .Include(i => i.Squad).ThenInclude(s => s.Game)
                .Include(i => i.Squad).ThenInclude(s => s.Captain)
                .Include(i => i.Squad).ThenInclude(s => s.Members)
                .OrderByDescending(i => i.CreatedAt).AsSplitQuery().ToListAsync(ct);
        }

        public Task<int> PendingCountAsync(int userId, CancellationToken ct) =>
            _db.SquadInvites.CountAsync(i => i.Kind == InviteKind.Invite && i.Status == InviteStatus.Pending
                && i.ExpiresAt > DateTime.UtcNow && i.Squad.DisbandedAt == null
                && (i.UserId == userId || (i.UserId == null && i.Email != null && _db.Users.Any(u => u.Id == userId && u.Email == i.Email))), ct);

        public Task<string?> InGameNameAsync(int userId, int gameId, CancellationToken ct) =>
            _db.GameAccounts.Where(a => a.UserId == userId && a.GameId == gameId).Select(a => (string?)a.InGameName).FirstOrDefaultAsync(ct);

        // ---------- Takım ----------

        public async Task<(string? Error, Squad? Squad)> CreateAsync(int userId, int gameId, string? name, string? tag,
            string? description, string? inGameName, CancellationToken ct)
        {
            name = Clean(name);
            tag = Clean(tag).Replace(" ", "").ToUpperInvariant();
            description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
            var game = await _db.Games.FirstOrDefaultAsync(g => g.Id == gameId, ct);
            if (game == null) return (L.T("Bir oyun seç."), null);
            if (!NameRegex().IsMatch(name)) return (L.T("Takım adı 3-32 karakter olmalı; harf, rakam, boşluk, nokta, tire ve alt çizgi kullanılabilir."), null);
            if (!TagRegex().IsMatch(tag)) return (L.T("Kısa etiket 2-6 harf ya da rakam olmalı (ör. ESN)."), null);
            if (description?.Length > 300) return (L.T("Açıklama en fazla 300 karakter olabilir."), null);
            var ignError = ValidateInGameName(inGameName);
            if (ignError != null) return (ignError, null);
            if (await Active().AnyAsync(s => s.GameId == gameId && s.Name == name, ct))
                return (L.T("Bu oyunda bu adla bir takım zaten var."), null);
            if (await Active().CountAsync(s => s.GameId == gameId && s.Members.Any(m => m.UserId == userId), ct) >= MaxSquadsPerGame)
                return (L.T("Bir oyunda en fazla {0} takımda olabilirsin.", MaxSquadsPerGame), null);

            var squad = new Squad { GameId = gameId, Name = name, Tag = tag, Description = description, CaptainId = userId };
            squad.Members.Add(new SquadMember { UserId = userId, Role = SquadRole.Captain, InGameName = inGameName!.Trim() });
            _db.Squads.Add(squad);
            await SaveAccountInternalAsync(userId, gameId, inGameName!, ct);
            await _db.SaveChangesAsync(ct);
            _logger.LogInformation("Arena: takım kuruldu #{Id} {Name} ({Game})", squad.Id, squad.Name, game.Slug);
            return (null, squad);
        }

        public async Task<string?> UpdateAsync(int userId, int squadId, string? tag, string? description, CancellationToken ct)
        {
            var squad = await Active().FirstOrDefaultAsync(s => s.Id == squadId, ct);
            if (squad == null) return L.T("Takım bulunamadı.");
            if (squad.CaptainId != userId) return L.T("Bunu yalnızca kaptan yapabilir.");
            tag = Clean(tag).Replace(" ", "").ToUpperInvariant();
            if (!TagRegex().IsMatch(tag)) return L.T("Kısa etiket 2-6 harf ya da rakam olmalı (ör. ESN).");
            description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
            if (description?.Length > 300) return L.T("Açıklama en fazla 300 karakter olabilir.");
            squad.Tag = tag;
            squad.Description = description;
            await _db.SaveChangesAsync(ct);
            return null;
        }

        public async Task<string?> SetInGameNameAsync(int userId, int squadId, string? ign, CancellationToken ct)
        {
            var err = ValidateInGameName(ign);
            if (err != null) return err;
            var m = await _db.SquadMembers.Include(x => x.Squad)
                .FirstOrDefaultAsync(x => x.SquadId == squadId && x.UserId == userId && x.Squad.DisbandedAt == null, ct);
            if (m == null) return L.T("Bu takımda değilsin.");
            m.InGameName = ign!.Trim();
            await SaveAccountInternalAsync(userId, m.Squad.GameId, ign!, ct);
            await _db.SaveChangesAsync(ct);
            return null;
        }

        /// <summary>Kaptan bir üyeyi kullanıcı adıyla ya da e-postayla davet eder.</summary>
        public async Task<(string? Error, SquadInvite? Invite)> InviteAsync(int captainId, int squadId, string? identifier, CancellationToken ct)
        {
            identifier = (identifier ?? "").Trim();
            var squad = await LoadAsync(squadId, ct);
            if (squad == null || squad.DisbandedAt != null) return (L.T("Takım bulunamadı."), null);
            if (squad.CaptainId != captainId) return (L.T("Bunu yalnızca kaptan yapabilir."), null);
            if (identifier.Length == 0) return (L.T("Kullanıcı adı ya da e-posta yaz."), null);

            var now = DateTime.UtcNow;
            var rule = RuleFor(squad.Game.Slug);
            var pending = squad.Invites.Count(i => i.Status == InviteStatus.Pending && i.ExpiresAt > now && i.Kind == InviteKind.Invite);
            if (squad.Members.Count + pending >= rule.MaxMembers)
                return (L.T("Takım dolu: bu oyunda en fazla {0} kişi (asıl {1} + yedek {2}). Bekleyen davetler de sayılır.", rule.MaxMembers, rule.Starters, rule.Substitutes), null);

            var invite = new SquadInvite { SquadId = squad.Id, Kind = InviteKind.Invite, CreatedById = captainId, Token = NewToken(), ExpiresAt = now + InviteLifetime };
            User? target;
            if (identifier.Contains('@'))
            {
                var email = identifier.ToLowerInvariant();
                if (email.Length > 256 || !Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$")) return (L.T("Geçerli bir e-posta adresi yaz."), null);
                target = await _db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);
                invite.Email = email;
                // E-posta üzerinden davet: adresin kayıtlı olup olmadığını kaptana göstermeyiz.
            }
            else
            {
                target = await _db.Users.FirstOrDefaultAsync(u => u.Username == identifier, ct);
                if (target == null) return (L.T("Bu kullanıcı adıyla bir üye bulunamadı."), null);
            }

            if (target != null)
            {
                if (target.Id == captainId) return (L.T("Kendini davet edemezsin."), null);
                if (squad.Members.Any(m => m.UserId == target.Id)) return (L.T("{0} zaten takımda.", target.Username), null);
                if (squad.Invites.Any(i => i.Status == InviteStatus.Pending && i.ExpiresAt > now && i.Kind == InviteKind.Invite && i.UserId == target.Id))
                    return (invite.Email != null ? null : L.T("Bu üyeye zaten bekleyen bir davet var."), null);
                invite.UserId = target.Id;
            }
            else if (squad.Invites.Any(i => i.Status == InviteStatus.Pending && i.ExpiresAt > now && i.Email == invite.Email))
                return (null, null);

            _db.SquadInvites.Add(invite);
            Notification? n = null;
            if (target != null)
            {
                n = new Notification
                {
                    UserId = target.Id, Type = NotificationType.SquadInvite,
                    Title = L.For(target.PreferredLanguage, "{0} seni takımına davet etti: {1}", squad.Captain.Username, squad.Name),
                    Body = L.For(target.PreferredLanguage, "{0} · daveti 7 gün içinde kabul edebilirsin.", squad.Game.Name),
                    Url = "/Arena/Davetler"
                };
                _db.Notifications.Add(n);
            }
            await _db.SaveChangesAsync(ct);
            if (n != null) await PushAsync(n, ct);
            return (null, invite);
        }

        /// <summary>
        /// Davet bağlantısı açıldı. E-postayla yapılmış (kimseye bağlanmamış) davet, bağlantıyı açan üyeye bağlanır;
        /// kullanıcı adıyla yapılmış davet yalnızca o üyeye aittir. Davetin kimliğini döner.
        /// </summary>
        public async Task<(string? Error, int? InviteId)> ClaimAsync(int userId, string token, CancellationToken ct)
        {
            var inv = await _db.SquadInvites.Include(i => i.Squad).FirstOrDefaultAsync(i => i.Token == token && i.Kind == InviteKind.Invite, ct);
            if (inv == null) return (L.T("Davet bulunamadı."), null);
            if (inv.Status != InviteStatus.Pending) return (L.T("Bu davet artık geçerli değil."), null);
            if (inv.ExpiresAt <= DateTime.UtcNow || inv.Squad.DisbandedAt != null) return (L.T("Bu davetin süresi doldu."), null);
            if (inv.UserId == null)
            {
                if (await _db.SquadMembers.AnyAsync(m => m.SquadId == inv.SquadId && m.UserId == userId, ct)) return (L.T("Zaten bu takımdasın."), null);
                inv.UserId = userId;
                await _db.SaveChangesAsync(ct);
            }
            else if (inv.UserId != userId) return (L.T("Bu davet başka bir üyeye gönderilmiş."), null);
            return (null, inv.Id);
        }

        public async Task<string?> CancelInviteAsync(int captainId, int inviteId, CancellationToken ct)
        {
            var inv = await _db.SquadInvites.Include(i => i.Squad).FirstOrDefaultAsync(i => i.Id == inviteId, ct);
            if (inv == null || inv.Status != InviteStatus.Pending) return L.T("Davet bulunamadı.");
            if (inv.Squad.CaptainId != captainId) return L.T("Bunu yalnızca kaptan yapabilir.");
            inv.Status = InviteStatus.Cancelled;
            inv.RespondedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return null;
        }

        /// <summary>Davet edilen kişi daveti kabul eder (oyun içi adıyla) ya da reddeder.</summary>
        public async Task<string?> RespondAsync(int userId, int inviteId, bool accept, string? inGameName, CancellationToken ct)
        {
            var user = await _db.Users.FirstAsync(u => u.Id == userId, ct);
            var inv = await _db.SquadInvites.Include(i => i.Squad).ThenInclude(s => s.Game)
                .Include(i => i.Squad).ThenInclude(s => s.Members)
                .Include(i => i.Squad).ThenInclude(s => s.Captain)
                .FirstOrDefaultAsync(i => i.Id == inviteId, ct);
            if (inv == null || inv.Kind != InviteKind.Invite || (inv.UserId != userId && !(inv.UserId == null && inv.Email != null && inv.Email == user.Email)))
                return L.T("Davet bulunamadı.");
            if (inv.Status != InviteStatus.Pending) return L.T("Bu davet artık geçerli değil.");
            if (inv.ExpiresAt <= DateTime.UtcNow || inv.Squad.DisbandedAt != null) return L.T("Bu davetin süresi doldu.");

            inv.UserId = userId;
            inv.RespondedAt = DateTime.UtcNow;
            if (!accept)
            {
                inv.Status = InviteStatus.Declined;
                await _db.SaveChangesAsync(ct);
                await NotifyAsync(inv.Squad.Captain, NotificationType.Squad, L.Key("{0} takım davetini reddetti: {1}"), $"/Arena/Takim/{inv.SquadId}", ct, user.Username, inv.Squad.Name);
                return null;
            }

            var err = ValidateInGameName(inGameName) ?? await CanJoinAsync(userId, inv.Squad, ct);
            if (err != null) return err;
            inv.Status = InviteStatus.Accepted;
            inv.Squad.Members.Add(new SquadMember { UserId = userId, Role = SquadRole.Player, InGameName = inGameName!.Trim() });
            await SaveAccountInternalAsync(userId, inv.Squad.GameId, inGameName!, ct);
            await _db.SaveChangesAsync(ct);
            await NotifyAsync(inv.Squad.Captain, NotificationType.Squad, L.Key("{0} takımına katıldı: {1}"), $"/Arena/Takim/{inv.SquadId}", ct, user.Username, inv.Squad.Name);
            return null;
        }

        /// <summary>Oyuncu bir takıma katılmak ister (takım bul panosundan); kaptan onaylar.</summary>
        public async Task<string?> RequestJoinAsync(int userId, int squadId, string? inGameName, string? message, CancellationToken ct)
        {
            var squad = await LoadAsync(squadId, ct);
            if (squad == null || squad.DisbandedAt != null) return L.T("Takım bulunamadı.");
            var err = ValidateInGameName(inGameName) ?? await CanJoinAsync(userId, squad, ct);
            if (err != null) return err;
            message = string.IsNullOrWhiteSpace(message) ? null : message.Trim();
            if (message?.Length > 300) return L.T("Not en fazla 300 karakter olabilir.");
            var now = DateTime.UtcNow;
            if (squad.Invites.Any(i => i.UserId == userId && i.Status == InviteStatus.Pending && i.ExpiresAt > now))
                return L.T("Bu takıma zaten bekleyen bir isteğin ya da davetin var.");
            var user = await _db.Users.FirstAsync(u => u.Id == userId, ct);
            _db.SquadInvites.Add(new SquadInvite
            {
                SquadId = squad.Id, Kind = InviteKind.JoinRequest, UserId = userId, CreatedById = userId, Token = NewToken(),
                InGameName = inGameName!.Trim(), Message = message, ExpiresAt = now + InviteLifetime
            });
            await _db.SaveChangesAsync(ct);
            await NotifyAsync(squad.Captain, NotificationType.Squad, L.Key("{0} takımına katılmak istiyor: {1}"), $"/Arena/Takim/{squad.Id}", ct, user.Username, squad.Name);
            return null;
        }

        public async Task<string?> ReviewRequestAsync(int captainId, int inviteId, bool accept, CancellationToken ct)
        {
            var inv = await _db.SquadInvites.Include(i => i.User)
                .Include(i => i.Squad).ThenInclude(s => s.Game)
                .Include(i => i.Squad).ThenInclude(s => s.Members)
                .FirstOrDefaultAsync(i => i.Id == inviteId, ct);
            if (inv == null || inv.Kind != InviteKind.JoinRequest || inv.Status != InviteStatus.Pending || inv.User == null) return L.T("İstek bulunamadı.");
            if (inv.Squad.CaptainId != captainId) return L.T("Bunu yalnızca kaptan yapabilir.");
            inv.RespondedAt = DateTime.UtcNow;
            if (accept)
            {
                var err = await CanJoinAsync(inv.User.Id, inv.Squad, ct);
                if (err != null) return err;
                inv.Status = InviteStatus.Accepted;
                inv.Squad.Members.Add(new SquadMember { UserId = inv.User.Id, Role = SquadRole.Player, InGameName = inv.InGameName ?? inv.User.Username });
                if (inv.InGameName != null) await SaveAccountInternalAsync(inv.User.Id, inv.Squad.GameId, inv.InGameName, ct);
            }
            else inv.Status = InviteStatus.Declined;
            await _db.SaveChangesAsync(ct);
            await NotifyAsync(inv.User, NotificationType.Squad,
                accept ? L.Key("Katılma isteğin kabul edildi: {0}") : L.Key("Katılma isteğin bu sefer kabul edilmedi: {0}"), $"/Arena/Takim/{inv.SquadId}", ct, inv.Squad.Name);
            return null;
        }

        private async Task<string?> CanJoinAsync(int userId, Squad squad, CancellationToken ct)
        {
            if (squad.Members.Any(m => m.UserId == userId)) return L.T("Zaten bu takımdasın.");
            var rule = RuleFor(squad.Game.Slug);
            if (squad.Members.Count >= rule.MaxMembers) return L.T("Takım dolu.");
            if (await Active().CountAsync(s => s.GameId == squad.GameId && s.Members.Any(m => m.UserId == userId), ct) >= MaxSquadsPerGame)
                return L.T("Bir oyunda en fazla {0} takımda olabilirsin.", MaxSquadsPerGame);
            return null;
        }

        public async Task<string?> LeaveAsync(int userId, int squadId, CancellationToken ct)
        {
            var squad = await LoadAsync(squadId, ct);
            if (squad == null || squad.DisbandedAt != null) return L.T("Takım bulunamadı.");
            var me = squad.Members.FirstOrDefault(m => m.UserId == userId);
            if (me == null) return L.T("Bu takımda değilsin.");
            if (squad.CaptainId == userId)
            {
                if (squad.Members.Count > 1) return L.T("Kaptan ayrılmadan önce kaptanlığı başka bir oyuncuya devretmeli ya da takımı dağıtmalı.");
                return await DisbandAsync(userId, squadId, ct);
            }
            _db.SquadMembers.Remove(me);
            await _db.SaveChangesAsync(ct);
            await NotifyAsync(squad.Captain, NotificationType.Squad, L.Key("{0} takımdan ayrıldı: {1}"), $"/Arena/Takim/{squad.Id}", ct, me.User.Username, squad.Name);
            return null;
        }

        public async Task<string?> KickAsync(int captainId, int squadId, int memberUserId, CancellationToken ct)
        {
            var squad = await LoadAsync(squadId, ct);
            if (squad == null || squad.DisbandedAt != null) return L.T("Takım bulunamadı.");
            if (squad.CaptainId != captainId) return L.T("Bunu yalnızca kaptan yapabilir.");
            if (memberUserId == captainId) return L.T("Kaptan kendini çıkaramaz.");
            var m = squad.Members.FirstOrDefault(x => x.UserId == memberUserId);
            if (m == null) return L.T("Bu oyuncu takımda değil.");
            _db.SquadMembers.Remove(m);
            await _db.SaveChangesAsync(ct);
            await NotifyAsync(m.User, NotificationType.Squad, L.Key("{0} takımından çıkarıldın."), "/Arena/Takimlarim", ct, squad.Name);
            return null;
        }

        public async Task<string?> TransferCaptainAsync(int captainId, int squadId, int newCaptainUserId, CancellationToken ct)
        {
            var squad = await LoadAsync(squadId, ct);
            if (squad == null || squad.DisbandedAt != null) return L.T("Takım bulunamadı.");
            if (squad.CaptainId != captainId) return L.T("Bunu yalnızca kaptan yapabilir.");
            var next = squad.Members.FirstOrDefault(x => x.UserId == newCaptainUserId);
            if (next == null || next.UserId == captainId) return L.T("Bu oyuncu takımda değil.");
            foreach (var m in squad.Members) m.Role = m.UserId == next.UserId ? SquadRole.Captain : SquadRole.Player;
            squad.CaptainId = next.UserId;
            await _db.SaveChangesAsync(ct);
            await NotifyAsync(next.User, NotificationType.Squad, L.Key("Artık {0} takımının kaptanısın."), $"/Arena/Takim/{squad.Id}", ct, squad.Name);
            return null;
        }

        public async Task<string?> DisbandAsync(int captainId, int squadId, CancellationToken ct)
        {
            var squad = await LoadAsync(squadId, ct);
            if (squad == null || squad.DisbandedAt != null) return L.T("Takım bulunamadı.");
            if (squad.CaptainId != captainId) return L.T("Bunu yalnızca kaptan yapabilir.");
            var now = DateTime.UtcNow;
            squad.DisbandedAt = now;
            foreach (var i in squad.Invites.Where(i => i.Status == InviteStatus.Pending)) { i.Status = InviteStatus.Cancelled; i.RespondedAt = now; }
            foreach (var p in await _db.LfgPosts.Where(p => p.SquadId == squad.Id && p.ClosedAt == null).ToListAsync(ct)) p.ClosedAt = now;
            var others = squad.Members.Where(m => m.UserId != captainId).Select(m => m.User).ToList();
            await _db.SaveChangesAsync(ct);
            foreach (var u in others)
                await NotifyAsync(u, NotificationType.Squad, L.Key("{0} takımı dağıtıldı."), "/Arena/Takimlarim", ct, squad.Name);
            return null;
        }

        // ---------- Oyun hesapları ----------

        public async Task<string?> SaveAccountAsync(int userId, int gameId, string? inGameName, CancellationToken ct)
        {
            if (!await _db.Games.AnyAsync(g => g.Id == gameId, ct)) return L.T("Bir oyun seç.");
            if (string.IsNullOrWhiteSpace(inGameName))
            {
                var row = await _db.GameAccounts.FirstOrDefaultAsync(a => a.UserId == userId && a.GameId == gameId, ct);
                if (row != null) { _db.GameAccounts.Remove(row); await _db.SaveChangesAsync(ct); }
                return null;
            }
            var err = ValidateInGameName(inGameName);
            if (err != null) return err;
            await SaveAccountInternalAsync(userId, gameId, inGameName, ct);
            await _db.SaveChangesAsync(ct);
            return null;
        }

        private async Task SaveAccountInternalAsync(int userId, int gameId, string inGameName, CancellationToken ct)
        {
            var v = inGameName.Trim();
            var row = _db.GameAccounts.Local.FirstOrDefault(a => a.UserId == userId && a.GameId == gameId)
                      ?? await _db.GameAccounts.FirstOrDefaultAsync(a => a.UserId == userId && a.GameId == gameId, ct);
            if (row == null) _db.GameAccounts.Add(new GameAccount { UserId = userId, GameId = gameId, InGameName = v });
            else { row.InGameName = v; row.UpdatedAt = DateTime.UtcNow; }
        }

        // ---------- Takım bul ilanları ----------

        public IQueryable<LfgPost> OpenPosts() =>
            _db.LfgPosts.Where(p => p.ClosedAt == null && p.ExpiresAt > DateTime.UtcNow
                                    && (p.SquadId == null || p.Squad!.DisbandedAt == null));

        public async Task<string?> CreatePostAsync(int userId, LfgKind kind, int gameId, int? squadId, string? inGameName,
            string? role, string? rank, string? availability, string? message, CancellationToken ct)
        {
            message = (message ?? "").Trim();
            if (message.Length < 10 || message.Length > 500) return L.T("İlan metni 10-500 karakter olmalı.");
            static string? Opt(string? s, int max) => string.IsNullOrWhiteSpace(s) ? null : s.Trim()[..Math.Min(s.Trim().Length, max)];
            if (await OpenPosts().CountAsync(p => p.UserId == userId, ct) >= MaxOpenLfgPosts)
                return L.T("Aynı anda en fazla {0} açık ilanın olabilir. Eskilerden birini kapat.", MaxOpenLfgPosts);

            var post = new LfgPost
            {
                Kind = kind, UserId = userId, Role = Opt(role, 64), Rank = Opt(rank, 64), Availability = Opt(availability, 80),
                Message = message, ExpiresAt = DateTime.UtcNow + LfgLifetime
            };
            if (kind == LfgKind.SquadLookingForPlayer)
            {
                var squad = await Active().Include(s => s.Game).Include(s => s.Members).FirstOrDefaultAsync(s => s.Id == squadId, ct);
                if (squad == null) return L.T("Bir takım seç.");
                if (squad.CaptainId != userId) return L.T("Takım adına ilanı yalnızca kaptan verebilir.");
                if (squad.Members.Count >= RuleFor(squad.Game.Slug).MaxMembers) return L.T("Takım dolu.");
                post.SquadId = squad.Id;
                post.GameId = squad.GameId;
            }
            else
            {
                if (!await _db.Games.AnyAsync(g => g.Id == gameId, ct)) return L.T("Bir oyun seç.");
                var err = ValidateInGameName(inGameName);
                if (err != null) return err;
                post.GameId = gameId;
                post.InGameName = inGameName!.Trim();
                await SaveAccountInternalAsync(userId, gameId, inGameName!, ct);
            }
            _db.LfgPosts.Add(post);
            await _db.SaveChangesAsync(ct);
            return null;
        }

        public async Task<string?> ClosePostAsync(int userId, int postId, bool isStaff, CancellationToken ct)
        {
            var p = await _db.LfgPosts.FirstOrDefaultAsync(x => x.Id == postId, ct);
            if (p == null || p.ClosedAt != null) return L.T("İlan bulunamadı.");
            if (p.UserId != userId && !isStaff) return L.T("Bu ilanı yalnızca sahibi kapatabilir.");
            p.ClosedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return null;
        }

        // ---------- Bildirim ----------

        private async Task NotifyAsync(User to, NotificationType type, string key, string url, CancellationToken ct, params object[] args)
        {
            var n = new Notification { UserId = to.Id, Type = type, Title = L.For(to.PreferredLanguage, key, args), Url = url };
            _db.Notifications.Add(n);
            await _db.SaveChangesAsync(ct);
            await PushAsync(n, ct);
        }

        private async Task PushAsync(Notification n, CancellationToken ct)
        {
            try
            {
                var unread = await _db.Notifications.CountAsync(x => x.UserId == n.UserId && x.ReadAt == null, ct);
                await _notifier.NotifyUserAsync(n.UserId, new { n.Id, n.Title, n.Body, n.Url, type = n.Type.ToString(), unread }, ct);
            }
            catch (Exception ex) { _logger.LogDebug(ex, "Arena bildirimi gönderilemedi."); }
        }
    }
}
