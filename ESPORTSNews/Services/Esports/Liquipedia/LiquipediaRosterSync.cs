using System.Text.Json;
using ESPORTSNews.Data;
using ESPORTSNews.Models.Esports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ESPORTSNews.Services.Esports.Liquipedia
{
    /// <summary>
    /// Takım kadrolarını (oyuncu, yedek, koç, analist, menajer) ve kadro geçmişini LiquipediaDB'den çeker.
    /// Liquipedia'dan kadrosu gelen takımlarda kadro için tek kaynak Liquipedia olur; PandaScore kadroyu ezmez.
    /// </summary>
    public class LiquipediaRosterSync
    {
        private const int TeamLookupBatch = 15;
        private const int SquadBatch = 8;
        private const string SquadFields = "pagename,id,link,name,nationality,position,role,type,status,joindate,leavedate";

        private readonly AppDbContext _db;
        private readonly LiquipediaClient _client;
        private readonly LiquipediaOptions _options;
        private readonly ILogger<LiquipediaRosterSync> _logger;

        public LiquipediaRosterSync(AppDbContext db, LiquipediaClient client, IOptions<LiquipediaOptions> options, ILogger<LiquipediaRosterSync> logger)
        {
            _db = db;
            _client = client;
            _options = options.Value;
            _logger = logger;
        }

        public static string PageUrl(string wiki, string page) => $"https://liquipedia.net/{wiki}/{Uri.EscapeDataString(page.Replace(' ', '_')).Replace("%2F", "/")}";

        /// <summary>Kadrosu yenilenme zamanı gelen takımları işler. Dönen değer: güncellenen takım sayısı.</summary>
        public async Task<int> RunAsync(CancellationToken ct = default)
        {
            if (!_client.IsConfigured) return 0;

            var games = await _db.Games.Where(g => _options.Wikis.Keys.Contains(g.Slug)).OrderBy(g => g.DisplayOrder).ToListAsync(ct);
            var budget = _options.MaxTeamsPerRun;
            var updated = 0;

            foreach (var game in games)
            {
                if (budget <= 0) break;
                var wiki = _options.Wikis[game.Slug];
                try
                {
                    var teams = await DueTeamsAsync(game.Id, budget, ct);
                    if (teams.Count == 0) continue;
                    budget -= teams.Count;

                    var pages = await ResolveTeamPagesAsync(wiki, teams, ct);
                    var count = await SyncSquadsAsync(wiki, teams, pages, ct);
                    updated += count;
                    _logger.LogInformation("Liquipedia: {Game} için {Count}/{Total} takımın kadrosu güncellendi.", game.Name, count, teams.Count);
                }
                catch (LiquipediaApiException ex)
                {
                    _logger.LogWarning("{Message}", ex.Message);
                    break;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "Liquipedia: {Game} kadro senkronu başarısız oldu.", game.Name);
                }
            }
            return updated;
        }

        /// <summary>Önce maçı olan (canlı, yaklaşan ya da son 60 gün) takımlar; yoksa oyunun tüm takımları.</summary>
        private async Task<List<Team>> DueTeamsAsync(int gameId, int take, CancellationToken ct)
        {
            var dueBefore = DateTime.UtcNow.AddHours(-Math.Max(1, _options.RosterRefreshHours));
            var since = DateTime.UtcNow.AddDays(-60);
            var baseQuery = _db.Teams.Where(t => t.GameId == gameId && (t.LiquipediaSyncedAt == null || t.LiquipediaSyncedAt < dueBefore));

            var active = await baseQuery
                .Where(t => t.MatchOpponents.Any(o => o.Match.Status == MatchStatus.Live || o.Match.Status == MatchStatus.Upcoming
                                                      || (o.Match.EndAt ?? o.Match.ScheduledAt) >= since))
                .OrderBy(t => t.LiquipediaSyncedAt).ThenBy(t => t.Name)
                .Take(take).ToListAsync(ct);
            if (active.Count > 0) return active;

            return await baseQuery.OrderBy(t => t.LiquipediaSyncedAt).ThenBy(t => t.Name).Take(take).ToListAsync(ct);
        }

        /// <summary>Takımların Liquipedia sayfa adlarını bulur (ExternalId'de kayıtlıysa onu kullanır).</summary>
        private async Task<Dictionary<int, string>> ResolveTeamPagesAsync(string wiki, List<Team> teams, CancellationToken ct)
        {
            var ids = teams.Select(t => t.Id).ToList();
            var known = await _db.ExternalIds
                .Where(x => x.Provider == DataProvider.Liquipedia && x.EntityType == EntityType.Team && ids.Contains(x.EntityId))
                .ToDictionaryAsync(x => x.EntityId, x => x.ExternalKey, ct);

            var missing = teams.Where(t => !known.ContainsKey(t.Id)).ToList();
            foreach (var batch in missing.Chunk(TeamLookupBatch))
            {
                var conditions = string.Join(" OR ", batch.SelectMany(t => Candidates(t.Name))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .SelectMany(n => new[] { LiquipediaClient.Cond("name", n), LiquipediaClient.Cond("pagename", n.Replace(' ', '_')) }));
                var rows = await _client.QueryAsync("team", wiki, conditions, "pagename,name,status,logourl", 200, ct: ct);

                foreach (var team in batch)
                {
                    var keys = Candidates(team.Name).Select(Normalize).ToHashSet();
                    var hit = rows
                        .Select(r => new { Row = r, Page = LiquipediaClient.Str(r, "pagename"), Name = LiquipediaClient.Str(r, "name") })
                        .Where(x => x.Page != null && (keys.Contains(Normalize(x.Name)) || keys.Contains(Normalize(x.Page!.Replace('_', ' ')))))
                        .OrderBy(x => LiquipediaClient.Str(x.Row, "status") == "disbanded" ? 1 : 0)
                        .FirstOrDefault();
                    if (hit == null) continue;

                    known[team.Id] = hit.Page!;
                    _db.ExternalIds.Add(new ExternalId { Provider = DataProvider.Liquipedia, EntityType = EntityType.Team, EntityId = team.Id, ExternalKey = hit.Page! });
                }
            }

            foreach (var t in missing.Where(t => !known.ContainsKey(t.Id)))
            {
                _logger.LogInformation("Liquipedia: \"{Team}\" takımının sayfası bulunamadı. ExternalIds tablosuna elle eklenebilir.", t.Name);
                t.LiquipediaSyncedAt = DateTime.UtcNow;
            }
            await _db.SaveChangesAsync(ct);
            return known;
        }

        /// <summary>"Team Vitality" ↔ "Vitality" gibi yaygın ad farklarını dener.</summary>
        private static IEnumerable<string> Candidates(string name)
        {
            yield return name;
            if (name.StartsWith("Team ", StringComparison.OrdinalIgnoreCase)) yield return name[5..];
            else yield return "Team " + name;
            foreach (var suffix in new[] { " Esports", " Gaming", " Clan" })
                if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) yield return name[..^suffix.Length];
        }

        private static string Normalize(string? s) => Slug.From(s);

        private async Task<int> SyncSquadsAsync(string wiki, List<Team> teams, Dictionary<int, string> pages, CancellationToken ct)
        {
            var updated = 0;
            var withPage = teams.Where(t => pages.ContainsKey(t.Id)).ToList();
            foreach (var batch in withPage.Chunk(SquadBatch))
            {
                var conditions = string.Join(" OR ", batch.Select(t => LiquipediaClient.Cond("pagename", pages[t.Id])));
                var rows = await _client.QueryAsync("squadplayer", wiki, conditions, SquadFields, 1000, "pagename ASC", ct);
                var byPage = rows.GroupBy(r => LiquipediaClient.Str(r, "pagename") ?? "", StringComparer.OrdinalIgnoreCase)
                                 .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

                foreach (var team in batch)
                {
                    team.LiquipediaSyncedAt = DateTime.UtcNow;
                    if (!byPage.TryGetValue(pages[team.Id], out var squad) || squad.Count == 0) continue;
                    await ReplaceRosterAsync(team, squad, ct);
                    team.RosterSyncedAt = DateTime.UtcNow;
                    updated++;
                }
                await _db.SaveChangesAsync(ct);
            }
            return updated;
        }

        private async Task ReplaceRosterAsync(Team team, List<JsonElement> squad, CancellationToken ct)
        {
            var existing = await _db.RosterMemberships.Include(r => r.Person).Where(r => r.TeamId == team.Id).ToListAsync(ct);

            var rows = squad
                .Select(r => new
                {
                    Key = LiquipediaClient.Str(r, "link") ?? LiquipediaClient.Str(r, "id"),
                    Nick = LiquipediaClient.Str(r, "id"),
                    Row = r
                })
                .Where(x => x.Key != null && x.Nick != null)
                .ToList();

            var keys = rows.Select(x => x.Key!).Distinct().ToList();
            var linked = await _db.ExternalIds
                .Where(x => x.Provider == DataProvider.Liquipedia && x.EntityType == EntityType.Person && keys.Contains(x.ExternalKey))
                .ToDictionaryAsync(x => x.ExternalKey, x => x.EntityId, ct);
            var linkedIds = linked.Values.ToList();
            var people = await _db.People.Where(p => linkedIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);

            _db.RosterMemberships.RemoveRange(existing);

            foreach (var x in rows)
            {
                Person? person = linked.TryGetValue(x.Key!, out var pid) ? people.GetValueOrDefault(pid) : null;
                if (person == null)
                {
                    // Aynı takımda aynı takma adla (ör. PandaScore'dan) gelmiş kişiyle birleştir.
                    person = existing.Select(r => r.Person).FirstOrDefault(p => string.Equals(p.Nickname, x.Nick, StringComparison.OrdinalIgnoreCase))
                             ?? _db.People.Local.FirstOrDefault(p => string.Equals(p.Nickname, x.Nick, StringComparison.OrdinalIgnoreCase)
                                                                     && _db.Entry(p).State == EntityState.Added);
                    if (person == null)
                    {
                        person = new Person { Nickname = x.Nick! };
                        _db.People.Add(person);
                    }
                    if (!linked.ContainsKey(x.Key!))
                    {
                        if (person.Id == 0) await _db.SaveChangesAsync(ct);
                        _db.ExternalIds.Add(new ExternalId { Provider = DataProvider.Liquipedia, EntityType = EntityType.Person, EntityId = person.Id, ExternalKey = x.Key! });
                        linked[x.Key!] = person.Id;
                        people[person.Id] = person;
                    }
                }

                person.Nickname = x.Nick!;
                var fullName = LiquipediaClient.Str(x.Row, "name");
                if (fullName != null && string.IsNullOrEmpty(person.FirstName) && string.IsNullOrEmpty(person.LastName))
                {
                    var parts = fullName.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                    person.FirstName = Trim(parts[0], 128);
                    person.LastName = parts.Length > 1 ? Trim(parts[1], 128) : null;
                }
                person.Nationality = Trim(LiquipediaClient.Str(x.Row, "nationality"), 64) ?? person.Nationality;
                person.UpdatedAt = DateTime.UtcNow;

                var type = LiquipediaClient.Str(x.Row, "type") ?? "player";
                var status = LiquipediaClient.Str(x.Row, "status") ?? "active";
                var roleText = LiquipediaClient.Str(x.Row, "role");
                var (role, position) = MapRole(type, status, roleText, LiquipediaClient.Str(x.Row, "position"));
                var start = LiquipediaClient.Date(x.Row, "joindate");
                var end = LiquipediaClient.Date(x.Row, "leavedate");
                if (status == "former") end ??= DateTime.UtcNow.Date;
                else end = null;

                _db.RosterMemberships.Add(new RosterMembership
                {
                    Team = team,
                    Person = person,
                    Role = role,
                    Position = Trim(position, 64),
                    StartDate = start,
                    EndDate = end,
                    Source = DataProvider.Liquipedia
                });
            }
        }

        public static (RosterRole Role, string? Position) MapRole(string type, string status, string? role, string? position)
        {
            var r = (role ?? "").ToLowerInvariant();
            if (type.Equals("staff", StringComparison.OrdinalIgnoreCase) || r.Contains("coach") || r.Contains("analyst") || r.Contains("manager"))
            {
                if (r.Contains("assistant")) return (RosterRole.AssistantCoach, role);
                if (r.Contains("coach")) return (RosterRole.Coach, r.Contains("head") ? role : null);
                if (r.Contains("analyst")) return (RosterRole.Analyst, null);
                return (RosterRole.Manager, string.IsNullOrEmpty(role) || r.Contains("manager") ? null : role);
            }
            var isSub = status.Equals("inactive", StringComparison.OrdinalIgnoreCase) || r.Contains("sub") || r.Contains("stand-in") || r.Contains("standin");
            var pos = position ?? (isSub || string.IsNullOrEmpty(role) ? null : role);
            if (r.Contains("stand-in") || r.Contains("standin")) pos = "Stand-in";
            return (isSub ? RosterRole.Substitute : RosterRole.Player, pos);
        }

        private static string? Trim(string? s, int max) => s == null ? null : s.Length <= max ? s : s[..max];
    }
}
