using ESPORTSNews.Data;
using ESPORTSNews.Models.Esports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace ESPORTSNews.Services.Layout
{
    public record SidebarTeam(int Id, string Name, string? Acronym, string? LogoUrl);

    public record SidebarLiveMatch(int Id, string GameSlug, string GameName, SidebarTeam? A, SidebarTeam? B,
        int? ScoreA, int? ScoreB, int Viewers, string Tournament);

    public record SidebarTeamItem(SidebarTeam Team, string GameName, int Wins, bool IsLive);

    public record SidebarGameItem(string Slug, string Name, string? ImageUrl, int LiveMatches, int Viewers);

    public record SidebarTournamentItem(int Id, string Name, string GameSlug, string GameName, string? Tier,
        string? ImageUrl, string Query, TournamentStatus Status, int LiveMatches, DateTime? BeginAt);

    /// <summary>Topluluk turnuvası (Arena) kenar çubuğu öğesi; State: 0 kayıt açık, 1 kayıt kapandı, 2 devam ediyor, 3 canlı maç var.</summary>
    public record SidebarArenaItem(int Id, string Title, string Slug, string GameName, string? GameImage, int State, int Teams, DateTime StartsAt);

    public class SidebarModel
    {
        public List<SidebarArenaItem> Arena { get; init; } = new();
        public int ArenaTotal { get; init; }
        public List<SidebarLiveMatch> Live { get; init; } = new();
        public int LiveTotal { get; init; }
        public List<SidebarTeamItem> Teams { get; init; } = new();
        public List<SidebarGameItem> Games { get; init; } = new();
        public List<SidebarTournamentItem> Tournaments { get; init; } = new();
    }

    /// <summary>
    /// Sol kenar çubuğu verisi (Faz 9b). Her sayfada gösterildiği için 30 sn önbelleğe alınır;
    /// canlı veri değiştiğinde istemci /Sidebar ucundan yeniden çeker.
    /// </summary>
    public class SidebarService
    {
        public const int LiveLimit = 8;
        public const int TopCount = 3;
        private const string CacheKey = "sidebar:v1";
        private static readonly string[] TierOrder = { "s", "a", "b", "c", "d" };

        private readonly AppDbContext _db;
        private readonly IMemoryCache _cache;

        public SidebarService(AppDbContext db, IMemoryCache cache)
        {
            _db = db;
            _cache = cache;
        }

        public static int TierRank(string? tier)
        {
            var i = Array.IndexOf(TierOrder, tier?.Trim().ToLowerInvariant());
            return i < 0 ? TierOrder.Length : i;
        }

        private static int TierWeight(string? tier) => TierRank(tier) switch { 0 => 5, 1 => 3, 2 => 2, _ => 1 };

        public void Invalidate() => _cache.Remove(CacheKey);

        public async Task<SidebarModel> GetAsync(CancellationToken ct = default)
        {
            if (_cache.TryGetValue(CacheKey, out SidebarModel? cached) && cached != null) return cached;
            var model = await BuildAsync(ct);
            _cache.Set(CacheKey, model, TimeSpan.FromSeconds(30));
            return model;
        }

        private static SidebarTeam? ToTeam(Team? t) => t == null ? null : new SidebarTeam(t.Id, t.Name, t.Acronym, t.LogoUrl);

        private async Task<SidebarModel> BuildAsync(CancellationToken ct)
        {
            // Canlı maçlar: izleyicisi en çok olan ve üst seviye turnuvadakiler önce.
            var liveRaw = await _db.Matches.AsNoTracking()
                .Where(m => m.Status == MatchStatus.Live)
                .Select(m => new
                {
                    m.Id,
                    GameSlug = m.Tournament.Game.Slug,
                    GameName = m.Tournament.Game.Name,
                    m.Tournament.Tier,
                    Tournament = m.Tournament.LeagueName ?? m.Tournament.Name,
                    Opponents = m.Opponents.OrderBy(o => o.Position).Select(o => new { o.Team, o.Score }).ToList(),
                    Viewers = m.Streams.Where(s => s.IsLive).Sum(s => (int?)s.ViewerCount) ?? 0
                })
                .ToListAsync(ct);

            var live = liveRaw
                .OrderByDescending(m => m.Viewers).ThenBy(m => TierRank(m.Tier)).ThenBy(m => m.Id)
                .Select(m => new SidebarLiveMatch(m.Id, m.GameSlug, m.GameName,
                    ToTeam(m.Opponents.ElementAtOrDefault(0)?.Team), ToTeam(m.Opponents.ElementAtOrDefault(1)?.Team),
                    m.Opponents.ElementAtOrDefault(0)?.Score, m.Opponents.ElementAtOrDefault(1)?.Score,
                    m.Viewers, m.Tournament))
                .ToList();

            var liveTeamIds = liveRaw.SelectMany(m => m.Opponents).Where(o => o.Team != null).Select(o => o.Team.Id).ToHashSet();

            // Takımlar: son 90 gündeki galibiyetler, turnuva seviyesine göre ağırlıklı (S=5, A=3, B=2, diğer=1).
            var since = DateTime.UtcNow.AddDays(-90);
            var wins = await _db.Matches.AsNoTracking()
                .Where(m => m.Status == MatchStatus.Finished && m.WinnerTeamId != null
                            && (m.EndAt ?? m.BeginAt ?? m.ScheduledAt) >= since)
                .Select(m => new { TeamId = m.WinnerTeamId!.Value, m.Tournament.Tier })
                .ToListAsync(ct);
            var scores = wins.GroupBy(w => w.TeamId)
                .Select(g => new { TeamId = g.Key, Score = g.Sum(w => TierWeight(w.Tier)), Wins = g.Count() })
                .OrderByDescending(x => x.Score).ThenByDescending(x => x.Wins)
                .Take(TopCount * 3).ToList();
            var ids = scores.Select(s => s.TeamId).ToList();
            var teamRows = await _db.Teams.AsNoTracking().Include(t => t.Game)
                .Where(t => ids.Contains(t.Id)).ToListAsync(ct);
            var teams = scores
                .Select(s => (s, t: teamRows.FirstOrDefault(t => t.Id == s.TeamId)))
                .Where(x => x.t != null)
                .Select(x => new SidebarTeamItem(ToTeam(x.t)!, x.t!.Game.Name, x.s.Wins, liveTeamIds.Contains(x.t.Id)))
                .Take(TopCount).ToList();
            if (teams.Count < TopCount)
            {
                // Henüz yeterli maç sonucu yoksa logosu olan takımlarla tamamla.
                var have = teams.Select(t => t.Team.Id).ToList();
                var fill = await _db.Teams.AsNoTracking().Include(t => t.Game)
                    .Where(t => !have.Contains(t.Id) && t.LogoUrl != null)
                    .OrderBy(t => t.Game.DisplayOrder).ThenBy(t => t.Name)
                    .Take(TopCount - teams.Count).ToListAsync(ct);
                teams.AddRange(fill.Select(t => new SidebarTeamItem(ToTeam(t)!, t.Game.Name, 0, liveTeamIds.Contains(t.Id))));
            }

            // Oyunlar: anlık izleyici ve canlı maç sayısına göre.
            var gameRows = await _db.Games.AsNoTracking()
                .Select(g => new { g.Id, g.Slug, g.Name, g.ImageUrl, g.DisplayOrder })
                .ToListAsync(ct);
            var viewersByGame = await _db.Streams.AsNoTracking()
                .Where(s => s.IsLive && s.GameId != null)
                .GroupBy(s => s.GameId!.Value)
                .Select(g => new { GameId = g.Key, Viewers = g.Sum(s => (int?)s.ViewerCount) ?? 0 })
                .ToDictionaryAsync(x => x.GameId, x => x.Viewers, ct);
            var liveByGame = live.GroupBy(m => m.GameSlug).ToDictionary(g => g.Key, g => g.Count());
            var games = gameRows
                .Select(g => new SidebarGameItem(g.Slug, g.Name, g.ImageUrl,
                    liveByGame.GetValueOrDefault(g.Slug), viewersByGame.GetValueOrDefault(g.Id)))
                .OrderByDescending(g => g.Viewers).ThenByDescending(g => g.LiveMatches)
                .ThenBy(g => gameRows.First(r => r.Slug == g.Slug).DisplayOrder)
                .Take(TopCount).ToList();

            // Turnuvalar: devam edenler (canlı maçı olan ve S/A önce), sonra en yakın başlayacaklar.
            var tourRows = await _db.Tournaments.AsNoTracking()
                .Where(t => t.Status == TournamentStatus.Running || t.Status == TournamentStatus.Upcoming)
                .Select(t => new
                {
                    t.Id, t.Name, t.LeagueName, t.SerieName, t.Tier, t.ImageUrl, t.Status, t.BeginAt,
                    GameSlug = t.Game.Slug, GameName = t.Game.Name,
                    Live = t.Matches.Count(m => m.Status == MatchStatus.Live)
                })
                .ToListAsync(ct);
            var tournaments = tourRows
                .OrderBy(t => t.Status == TournamentStatus.Running ? 0 : 1)
                .ThenByDescending(t => t.Live > 0)
                .ThenBy(t => TierRank(t.Tier))
                .ThenBy(t => t.BeginAt ?? DateTime.MaxValue)
                // Aynı ligin birden fazla aşaması varsa yalnızca birini göster.
                .DistinctBy(t => (t.GameSlug, t.LeagueName ?? t.Name))
                .Take(TopCount)
                .Select(t => new SidebarTournamentItem(t.Id, t.LeagueName ?? t.Name, t.GameSlug, t.GameName, t.Tier,
                    t.ImageUrl, t.LeagueName ?? t.Name, t.Status, t.Live, t.BeginAt))
                .ToList();

            // Topluluk turnuvaları (Faz 10d): yalnızca etkin olanlar; bölüm hiç etkin turnuva yoksa gizlenir.
            var arenaRows = await _db.ArenaTournaments.AsNoTracking()
                .Where(t => t.Status == ESPORTSNews.Models.Arena.ArenaTournamentStatus.Registration
                            || t.Status == ESPORTSNews.Models.Arena.ArenaTournamentStatus.RegistrationClosed
                            || t.Status == ESPORTSNews.Models.Arena.ArenaTournamentStatus.Running)
                .Select(t => new
                {
                    t.Id, t.Title, t.Slug, t.Status, t.StartsAt, GameName = t.Game.Name, GameImage = t.Game.ImageUrl,
                    Teams = t.Entries.Count(e => e.Status == ESPORTSNews.Models.Arena.ArenaEntryStatus.Registered),
                    Live = t.Matches.Any(m => !m.IsBye && (m.Status == ESPORTSNews.Models.Arena.ArenaMatchStatus.Ready
                                                           || m.Status == ESPORTSNews.Models.Arena.ArenaMatchStatus.Reported))
                })
                .ToListAsync(ct);
            var arena = arenaRows
                .Select(t => new SidebarArenaItem(t.Id, t.Title, t.Slug, t.GameName, t.GameImage,
                    t.Status == ESPORTSNews.Models.Arena.ArenaTournamentStatus.Running ? (t.Live ? 3 : 2)
                    : t.Status == ESPORTSNews.Models.Arena.ArenaTournamentStatus.RegistrationClosed ? 1 : 0, t.Teams, t.StartsAt))
                .OrderByDescending(t => t.State).ThenBy(t => t.StartsAt).ToList();

            return new SidebarModel
            {
                Arena = arena.Take(TopCount).ToList(),
                ArenaTotal = arena.Count,
                Live = live.Take(LiveLimit).ToList(),
                LiveTotal = live.Count,
                Teams = teams,
                Games = games,
                Tournaments = tournaments
            };
        }
    }
}
