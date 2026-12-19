using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using ESPORTSNews.Models.Esports;
using Microsoft.Extensions.Options;

namespace ESPORTSNews.Services.Esports.Providers
{
    public class PandaScoreOptions
    {
        public const string SectionName = "PandaScore";

        /// <summary>https://app.pandascore.co adresinden alınan token. user-secrets ile saklayın, koda yazmayın.</summary>
        public string? ApiKey { get; set; }

        public string BaseUrl { get; set; } = "https://api.pandascore.co/";

        /// <summary>Tek istekte alınacak kayıt sayısı (en fazla 100).</summary>
        public int PageSize { get; set; } = 100;
    }

    /// <summary>
    /// PandaScore REST API istemcisi. Ücretsiz plan: fikstür, sonuç, takım ve oyuncu bilgisi, 1.000 istek/saat.
    /// Belgeler: https://developers.pandascore.co
    /// </summary>
    public class PandaScoreProvider : IEsportsDataProvider
    {
        private readonly HttpClient _http;
        private readonly PandaScoreOptions _options;
        private readonly ILogger<PandaScoreProvider> _logger;

        public PandaScoreProvider(HttpClient http, IOptions<PandaScoreOptions> options, ILogger<PandaScoreProvider> logger)
        {
            _http = http;
            _options = options.Value;
            _logger = logger;

            _http.BaseAddress = new Uri(_options.BaseUrl);
            _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            if (!string.IsNullOrWhiteSpace(_options.ApiKey))
                _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
        }

        public DataProvider Provider => DataProvider.PandaScore;

        public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.ApiKey);

        public bool SupportsGame(Game game) => !string.IsNullOrWhiteSpace(game.PandaScoreSlug);

        public async Task<IReadOnlyList<ProviderMatch>> GetMatchesAsync(Game game, MatchFeed feed, CancellationToken ct)
        {
            var path = feed switch
            {
                MatchFeed.Live => $"{game.PandaScoreSlug}/matches/running?sort=begin_at",
                MatchFeed.Upcoming => $"{game.PandaScoreSlug}/matches/upcoming?sort=scheduled_at",
                _ => $"{game.PandaScoreSlug}/matches/past?sort=-end_at"
            };
            path += $"&page[size]={Math.Clamp(_options.PageSize, 1, 100)}";

            using var doc = await GetJsonAsync(path, ct);
            if (doc == null) return Array.Empty<ProviderMatch>();

            var result = new List<ProviderMatch>();
            foreach (var m in doc.RootElement.EnumerateArray())
            {
                var match = ParseMatch(m);
                if (match != null) result.Add(match);
            }
            return result;
        }

        public async Task<IReadOnlyList<ProviderTeam>> GetTeamsAsync(Game game, IReadOnlyCollection<string> externalTeamIds, CancellationToken ct)
        {
            var result = new List<ProviderTeam>();
            // filter[id] ile tek istekte 100 takıma kadar
            foreach (var chunk in externalTeamIds.Distinct().Chunk(100))
            {
                var path = $"{game.PandaScoreSlug}/teams?filter[id]={string.Join(',', chunk)}&page[size]=100";
                using var doc = await GetJsonAsync(path, ct);
                if (doc == null) continue;
                foreach (var t in doc.RootElement.EnumerateArray())
                {
                    var team = ParseTeam(t, includeRoster: true);
                    if (team != null) result.Add(team);
                }
            }
            return result;
        }

        public async Task<IReadOnlyList<ProviderTournament>> GetActiveTournamentsAsync(Game game, IReadOnlyCollection<string> tiers, CancellationToken ct)
        {
            var result = new List<ProviderTournament>();
            var tierFilter = tiers.Count > 0 ? $"&filter[tier]={string.Join(',', tiers)}" : "";
            foreach (var feed in new[] { "running", "upcoming" })
            {
                using var doc = await GetJsonAsync($"{game.PandaScoreSlug}/tournaments/{feed}?page[size]=100{tierFilter}", ct);
                if (doc == null) continue;
                foreach (var t in doc.RootElement.EnumerateArray())
                {
                    var pt = ParseTournament(t, t);
                    if (pt != null) result.Add(pt);
                }
            }
            return result;
        }

        public async Task<IReadOnlyList<ProviderTeam>> GetTournamentTeamsAsync(string tournamentExternalId, CancellationToken ct)
        {
            // Yanıt: { "type": "Team", "rosters": [ takım + players ] }
            using var doc = await GetJsonAsync($"tournaments/{tournamentExternalId}/rosters", ct, allowObject: true);
            var result = new List<ProviderTeam>();
            if (doc == null || doc.RootElement.ValueKind != JsonValueKind.Object) return result;
            if (Str(doc.RootElement, "type") is string type && type != "Team") return result;
            if (!doc.RootElement.TryGetProperty("rosters", out var rosters) || rosters.ValueKind != JsonValueKind.Array) return result;
            foreach (var r in rosters.EnumerateArray())
            {
                var team = ParseTeam(r, includeRoster: true);
                if (team != null) result.Add(team);
            }
            return result;
        }

        public async Task<IReadOnlyList<ProviderTeam>> SearchTeamsAsync(Game game, string name, CancellationToken ct)
        {
            using var doc = await GetJsonAsync($"{game.PandaScoreSlug}/teams?search[name]={Uri.EscapeDataString(name)}&page[size]=10", ct);
            var result = new List<ProviderTeam>();
            if (doc == null) return result;
            foreach (var t in doc.RootElement.EnumerateArray())
            {
                var team = ParseTeam(t, includeRoster: true);
                if (team != null) result.Add(team);
            }
            return result;
        }

        public async Task<IReadOnlyList<ProviderBracketMatch>> GetTournamentBracketAsync(ProviderTournament tournament, CancellationToken ct)
        {
            // Yanıt: maç dizisi; her maçta previous_matches: [{ match_id, type: "winner" | "loser" }].
            using var doc = await GetJsonAsync($"tournaments/{tournament.ExternalId}/brackets?page[size]=100", ct);
            var result = new List<ProviderBracketMatch>();
            if (doc == null) return result;
            foreach (var m in doc.RootElement.EnumerateArray())
            {
                var match = ParseMatch(m, tournament);
                if (match == null) continue;
                var prev = new List<ProviderPreviousMatch>();
                if (m.TryGetProperty("previous_matches", out var pm) && pm.ValueKind == JsonValueKind.Array)
                    foreach (var x in pm.EnumerateArray())
                    {
                        var mid = x.TryGetProperty("match_id", out var v) && v.ValueKind == JsonValueKind.Number ? v.GetRawText() : null;
                        if (mid != null) prev.Add(new ProviderPreviousMatch(mid, Str(x, "type") == "loser"));
                    }
                result.Add(new ProviderBracketMatch(match, prev));
            }
            return result;
        }

        private async Task<JsonDocument?> GetJsonAsync(string path, CancellationToken ct, bool allowObject = false)
        {
            using var response = await _http.GetAsync(path, ct);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                _logger.LogWarning("PandaScore rate limit aşıldı ({Path}). Bu tur atlanıyor.", path);
                return null;
            }
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                _logger.LogError("PandaScore isteği reddedildi ({Status}). API anahtarını ve planınızı kontrol edin: {Path}", response.StatusCode, path);
                return null;
            }
            response.EnsureSuccessStatusCode();

            if (response.Headers.TryGetValues("X-Rate-Limit-Remaining", out var remaining))
                _logger.LogDebug("PandaScore kalan istek: {Remaining}", remaining.FirstOrDefault());

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            if (doc.RootElement.ValueKind != JsonValueKind.Array && !(allowObject && doc.RootElement.ValueKind == JsonValueKind.Object))
            {
                doc.Dispose();
                return null;
            }
            return doc;
        }

        // ---- JSON eşleme ----

        private static ProviderMatch? ParseMatch(JsonElement m, ProviderTournament? fallback = null)
        {
            var id = Id(m);
            if (id == null) return null;
            ProviderTournament? tournament;
            if (m.TryGetProperty("tournament", out var t) && t.ValueKind == JsonValueKind.Object)
                tournament = ParseTournament(t, m) ?? fallback;
            else tournament = fallback;
            if (tournament == null) return null;

            var scores = new Dictionary<string, int?>();
            if (m.TryGetProperty("results", out var results) && results.ValueKind == JsonValueKind.Array)
            {
                foreach (var r in results.EnumerateArray())
                {
                    var teamId = r.TryGetProperty("team_id", out var tid) && tid.ValueKind == JsonValueKind.Number ? tid.GetRawText() : null;
                    if (teamId != null) scores[teamId] = Int(r, "score");
                }
            }

            var opponents = new List<ProviderOpponent>();
            var individual = false;
            if (m.TryGetProperty("opponents", out var opps) && opps.ValueKind == JsonValueKind.Array)
            {
                foreach (var o in opps.EnumerateArray())
                {
                    if (Str(o, "type") is string type && type != "Team") { individual = true; continue; } // Bireysel maçlar (ör. EA FC) kapsam dışı
                    if (!o.TryGetProperty("opponent", out var team) || team.ValueKind != JsonValueKind.Object) continue;
                    var pt = ParseTeam(team, includeRoster: false);
                    if (pt != null) opponents.Add(new ProviderOpponent(pt, scores.GetValueOrDefault(pt.ExternalId)));
                }
            }

            // Oyuncu-oyuncu maçlarını (ör. EA SPORTS FC 1v1) takım maçı gibi "TBD vs TBD" göstermemek için atla.
            if (individual && opponents.Count == 0) return null;

            var streams = new List<ProviderStream>();
            if (m.TryGetProperty("streams_list", out var sl) && sl.ValueKind == JsonValueKind.Array)
            {
                foreach (var s in sl.EnumerateArray())
                {
                    var url = Str(s, "raw_url");
                    if (string.IsNullOrWhiteSpace(url)) continue;
                    var (platform, channel) = ParseStreamUrl(url);
                    streams.Add(new ProviderStream(platform, channel, url, Str(s, "language"), Bool(s, "official")));
                }
            }

            string? winner = m.TryGetProperty("winner_id", out var w) && w.ValueKind == JsonValueKind.Number ? w.GetRawText() : null;

            return new ProviderMatch(
                id,
                Str(m, "name"),
                MapStatus(Str(m, "status")),
                Int(m, "number_of_games"),
                Date(m, "scheduled_at"),
                Date(m, "begin_at"),
                Date(m, "end_at"),
                winner,
                tournament,
                opponents,
                streams);
        }

        /// <summary>Turnuva nesnesini okur. Lig ve seri bilgisi maç ya da turnuva nesnesinin kendisinden gelir.</summary>
        private static ProviderTournament? ParseTournament(JsonElement t, JsonElement m)
        {
            if (Id(t) == null) return null;
            string? leagueName = null, leagueImage = null, serieName = null;
            if (m.TryGetProperty("league", out var league) && league.ValueKind == JsonValueKind.Object)
            {
                leagueName = Str(league, "name");
                leagueImage = Str(league, "image_url");
            }
            if (m.TryGetProperty("serie", out var serie) && serie.ValueKind == JsonValueKind.Object)
                serieName = Str(serie, "full_name") ?? Str(serie, "name");

            return new ProviderTournament(
                Id(t)!,
                Str(t, "name") ?? "Turnuva",
                leagueName,
                serieName,
                Str(t, "tier"),
                Str(t, "region"),
                leagueImage,
                Date(t, "begin_at"),
                Date(t, "end_at"));

        }

        private static ProviderTeam? ParseTeam(JsonElement t, bool includeRoster)
        {
            var id = Id(t);
            var name = Str(t, "name");
            if (id == null || string.IsNullOrWhiteSpace(name)) return null;

            List<ProviderPerson>? roster = null;
            if (includeRoster && t.TryGetProperty("players", out var players) && players.ValueKind == JsonValueKind.Array)
            {
                roster = new List<ProviderPerson>();
                foreach (var p in players.EnumerateArray())
                {
                    var pid = Id(p);
                    var nick = Str(p, "name");
                    if (pid == null || string.IsNullOrWhiteSpace(nick)) continue;
                    roster.Add(new ProviderPerson(
                        pid, nick, Str(p, "first_name"), Str(p, "last_name"), Str(p, "nationality"),
                        Str(p, "image_url"), RosterRole.Player, Str(p, "role")));
                }
            }

            return new ProviderTeam(id, name, Str(t, "acronym"), Str(t, "slug"), Str(t, "location"), Str(t, "image_url"), roster);
        }

        private static MatchStatus MapStatus(string? status) => status switch
        {
            "running" => MatchStatus.Live,
            "finished" => MatchStatus.Finished,
            "canceled" => MatchStatus.Canceled,
            "postponed" => MatchStatus.Postponed,
            _ => MatchStatus.Upcoming
        };

        internal static (StreamPlatform platform, string channel) ParseStreamUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return (StreamPlatform.Other, url);
            var host = uri.Host.ToLowerInvariant();
            var first = uri.AbsolutePath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? host;
            if (host.EndsWith("twitch.tv")) return (StreamPlatform.Twitch, first.ToLowerInvariant());
            if (host.EndsWith("kick.com")) return (StreamPlatform.Kick, first.ToLowerInvariant());
            if (host.EndsWith("youtube.com") || host.EndsWith("youtu.be")) return (StreamPlatform.YouTube, first);
            return (StreamPlatform.Other, host + uri.AbsolutePath);
        }

        private static string? Id(JsonElement e) =>
            e.TryGetProperty("id", out var v) && v.ValueKind == JsonValueKind.Number ? v.GetRawText() : null;

        private static string? Str(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        private static int? Int(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : null;

        private static bool Bool(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

        private static DateTime? Date(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && v.TryGetDateTime(out var d)
                ? d.ToUniversalTime() : null;
    }
}
