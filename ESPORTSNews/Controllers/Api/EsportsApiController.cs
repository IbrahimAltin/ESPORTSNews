using ESPORTSNews.Models.Esports;
using ESPORTSNews.Services.Esports;
using Microsoft.AspNetCore.Mvc;

namespace ESPORTSNews.Controllers.Api
{
    /// <summary>
    /// Oyun, takım, kadro, turnuva ve maç verisi için JSON API. Swagger: /swagger (Development).
    /// İzleyici sayıları Twitch ve Kick'ten yaklaşık dakikada bir toplanır.
    /// </summary>
    [ApiController]
    [Route("api/v1")]
    [Produces("application/json")]
    public class EsportsApiController : ControllerBase
    {
        private readonly EsportsQueryService _query;

        public EsportsApiController(EsportsQueryService query) => _query = query;

        [HttpGet("games")]
        public async Task<IActionResult> Games(CancellationToken ct)
        {
            var games = await _query.GetGamesAsync(ct);
            return Ok(games.Select(g => new
            {
                g.Game.Slug,
                g.Game.Name,
                g.Game.Genre,
                g.Game.ImageUrl,
                g.TeamCount,
                g.LiveMatchCount,
                g.UpcomingMatchCount,
                liveViewers = g.Viewers?.Total ?? 0,
                liveStreams = g.Viewers?.StreamCount ?? 0
            }));
        }

        /// <summary>Oyunda müsabakadaki takımlar ve güncel kadroları (oyuncu/koç).</summary>
        [HttpGet("games/{slug}/teams")]
        public async Task<IActionResult> GameTeams(string slug, CancellationToken ct)
        {
            var game = await _query.GetGameAsync(slug, ct);
            if (game == null) return NotFound();
            var teams = await _query.GetCompetingTeamsAsync(game.Id, ct);
            return Ok(teams.Select(t => TeamDto(t, includeRoster: true)));
        }

        [HttpGet("teams")]
        public async Task<IActionResult> Teams([FromQuery] string? game, [FromQuery] string? q,
            [FromQuery] int page = 1, [FromQuery] int pageSize = 48, CancellationToken ct = default)
        {
            var (items, total) = await _query.SearchTeamsAsync(new TeamFilter(game, q, page, pageSize), ct);
            return Ok(new { total, page, pageSize, items = items.Select(t => TeamDto(t, includeRoster: false)) });
        }

        [HttpGet("teams/{id:int}")]
        public async Task<IActionResult> Team(int id, CancellationToken ct)
        {
            var team = await _query.GetTeamAsync(id, ct);
            if (team == null) return NotFound();
            var matches = await _query.GetTeamMatchesAsync(id, 20, ct);
            return Ok(new
            {
                team = TeamDto(team, includeRoster: true),
                organization = team.Organization == null ? null : new
                {
                    team.Organization.Slug,
                    team.Organization.Name,
                    otherTeams = team.Organization.Teams.Where(t => t.Id != team.Id)
                        .Select(t => new { t.Id, t.Name, game = t.Game.Slug })
                },
                matches = matches.Select(MatchDto)
            });
        }

        /// <summary>Organizasyonun tüm oyunlardaki takımları ve kadroları.</summary>
        [HttpGet("organizations/{slug}")]
        public async Task<IActionResult> Organization(string slug, CancellationToken ct)
        {
            var org = await _query.GetOrganizationAsync(slug, ct);
            if (org == null) return NotFound();
            return Ok(new
            {
                org.Slug,
                org.Name,
                org.Country,
                org.LogoUrl,
                teams = org.Teams.OrderBy(t => t.Game.DisplayOrder).Select(t => TeamDto(t, includeRoster: true))
            });
        }

        [HttpGet("tournaments")]
        public async Task<IActionResult> Tournaments([FromQuery] string? game, [FromQuery] TournamentStatus? status,
            [FromQuery] string? q, CancellationToken ct)
        {
            var list = await _query.GetTournamentsAsync(new TournamentFilter(game, status, q), ct);
            return Ok(list.Select(t => new
            {
                t.Id,
                t.Name,
                t.DisplayName,
                t.LeagueName,
                t.SerieName,
                t.Tier,
                t.Region,
                game = t.Game.Slug,
                status = t.Status.ToString(),
                t.BeginAt,
                t.EndAt,
                matches = t.Matches.OrderBy(m => m.BeginAt ?? m.ScheduledAt).Select(MatchDto)
            }));
        }

        /// <summary>Şu an canlı maçlar, yayınları ve toplam izleyici sayıları.</summary>
        [HttpGet("live")]
        public async Task<IActionResult> Live([FromQuery] string? game, CancellationToken ct)
        {
            var matches = await _query.GetMatchesAsync(game, MatchStatus.Live, 100, ct);
            var items = matches.Select(MatchWithStreamsDto).ToList();
            var liveStreams = matches.SelectMany(m => m.Streams).Where(s => s.IsLive).ToList();
            return Ok(new
            {
                totalViewers = liveStreams.Sum(s => s.ViewerCount ?? 0),
                byPlatform = ByPlatform(liveStreams),
                matchCount = items.Count,
                matches = items.OrderByDescending(i => i.TotalViewers)
            });
        }

        /// <summary>Maçın yayınları (platform kırılımıyla).</summary>
        [HttpGet("matches/{id:int}/streams")]
        public async Task<IActionResult> MatchStreams(int id, CancellationToken ct)
        {
            var match = await _query.GetMatchAsync(id, ct);
            if (match == null) return NotFound();
            var live = match.Streams.Where(s => s.IsLive).ToList();
            return Ok(new
            {
                matchId = match.Id,
                status = match.Status.ToString(),
                totalViewers = live.Sum(s => s.ViewerCount ?? 0),
                byPlatform = ByPlatform(live),
                streams = match.Streams.OrderByDescending(s => s.IsLive).ThenByDescending(s => s.ViewerCount).Select(StreamDto)
            });
        }

        /// <summary>Oyunun anlık izleyici sayısı, en çok izlenen yayınlar ve son saatlerin izleyici geçmişi.</summary>
        [HttpGet("games/{slug}/viewers")]
        public async Task<IActionResult> GameViewers(string slug, [FromQuery] int hours = 24, [FromQuery] int top = 10, CancellationToken ct = default)
        {
            var game = await _query.GetGameAsync(slug, ct);
            if (game == null) return NotFound();
            var current = (await _query.GetCurrentViewersAsync(ct)).GetValueOrDefault(game.Id);
            var topStreams = await _query.GetTopStreamsAsync(game.Id, top, ct);
            var history = await _query.GetViewerHistoryAsync(game.Id, hours, ct);
            return Ok(new
            {
                game = game.Slug,
                totalViewers = current?.Total ?? 0,
                streamCount = current?.StreamCount ?? 0,
                byPlatform = current?.ByPlatform.ToDictionary(k => k.Key.ToString(), v => v.Value) ?? new Dictionary<string, int>(),
                capturedAt = current?.CapturedAt,
                topStreams = topStreams.Select(s => new
                {
                    stream = StreamDto(s),
                    match = s.Match == null ? null : new { s.Match.Id, s.Match.Name, status = s.Match.Status.ToString() }
                }),
                history = history.Select(p => new
                {
                    p.CapturedAt,
                    p.Total,
                    byPlatform = p.ByPlatform.ToDictionary(k => k.Key.ToString(), v => v.Value)
                })
            });
        }

        [HttpGet("matches")]
        public async Task<IActionResult> Matches([FromQuery] string? game, [FromQuery] MatchStatus? status,
            [FromQuery] int take = 50, CancellationToken ct = default)
        {
            var list = await _query.GetMatchesAsync(game, status, take, ct);
            return Ok(list.Select(MatchWithStreamsDto));
        }

        public record MatchWithStreams(object Match, object Tournament, int TotalViewers, object ByPlatform, IEnumerable<object> Streams);

        private static MatchWithStreams MatchWithStreamsDto(Match m)
        {
            var live = m.Streams.Where(s => s.IsLive).ToList();
            return new MatchWithStreams(
                MatchDto(m),
                new { m.Tournament.Id, m.Tournament.DisplayName, game = m.Tournament.Game.Slug },
                live.Sum(s => s.ViewerCount ?? 0),
                ByPlatform(live),
                m.Streams.OrderByDescending(s => s.IsLive).ThenByDescending(s => s.IsOfficial).ThenByDescending(s => s.ViewerCount)
                    .Select(StreamDto).ToList());
        }

        private static object StreamDto(LiveStream s) => new
        {
            platform = s.Platform.ToString(),
            s.Channel,
            s.DisplayName,
            s.Url,
            s.Language,
            s.Title,
            s.IsOfficial,
            s.IsLive,
            viewerCount = s.IsLive ? s.ViewerCount : null,
            linkSource = s.LinkSource.ToString(),
            s.ThumbnailUrl
        };

        private static Dictionary<string, int> ByPlatform(IEnumerable<LiveStream> streams) =>
            streams.GroupBy(s => s.Platform.ToString()).ToDictionary(g => g.Key, g => g.Sum(s => s.ViewerCount ?? 0));

        private static object TeamDto(Team t, bool includeRoster) => new
        {
            t.Id,
            t.Slug,
            t.Name,
            t.Acronym,
            t.Region,
            t.LogoUrl,
            game = t.Game?.Slug,
            organization = t.Organization?.Slug,
            players = includeRoster
                ? t.Roster.Where(r => r.IsCurrent && r.Role is RosterRole.Player or RosterRole.Substitute).Select(PersonDto)
                : null,
            staff = includeRoster
                ? t.Roster.Where(r => r.IsCurrent && r.Role is not (RosterRole.Player or RosterRole.Substitute)).Select(PersonDto)
                : null
        };

        private static object PersonDto(RosterMembership r) => new
        {
            r.Person.Id,
            r.Person.Nickname,
            r.Person.FullName,
            r.Person.Nationality,
            r.Person.ImageUrl,
            role = r.Role.ToString(),
            r.Position
        };

        private static object MatchDto(Match m) => new
        {
            m.Id,
            m.Name,
            status = m.Status.ToString(),
            m.BestOf,
            m.ScheduledAt,
            m.BeginAt,
            m.EndAt,
            m.WinnerTeamId,
            opponents = m.Opponents.OrderBy(o => o.Position).Select(o => new { o.TeamId, o.Team.Name, o.Team.LogoUrl, o.Score })
        };
    }
}
