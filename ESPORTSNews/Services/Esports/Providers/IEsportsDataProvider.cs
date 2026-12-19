using ESPORTSNews.Models.Esports;

namespace ESPORTSNews.Services.Esports.Providers
{
    public enum MatchFeed
    {
        Live,
        Upcoming,
        Recent
    }

    /// <summary>
    /// E-spor veri kaynağı soyutlaması. PandaScore bugünkü uygulama; ileride GRID
    /// ya da ücretli bir sağlayıcı aynı arayüzle eklenebilir ve senkron servisi değişmez.
    /// </summary>
    public interface IEsportsDataProvider
    {
        DataProvider Provider { get; }

        /// <summary>API anahtarı vb. ayarlar mevcut mu? Değilse senkron bu sağlayıcıyı atlar.</summary>
        bool IsConfigured { get; }

        /// <summary>Bu sağlayıcının verdiği oyunu destekliyor mu?</summary>
        bool SupportsGame(Game game);

        Task<IReadOnlyList<ProviderMatch>> GetMatchesAsync(Game game, MatchFeed feed, CancellationToken ct);

        /// <summary>Takımları güncel kadrolarıyla (oyuncu/koç) getirir.</summary>
        Task<IReadOnlyList<ProviderTeam>> GetTeamsAsync(Game game, IReadOnlyCollection<string> externalTeamIds, CancellationToken ct);

        /// <summary>Devam eden ve yaklaşan turnuvalar (isteğe bağlı seviye filtresiyle, ör. "s", "a").</summary>
        Task<IReadOnlyList<ProviderTournament>> GetActiveTournamentsAsync(Game game, IReadOnlyCollection<string> tiers, CancellationToken ct);

        /// <summary>Turnuvaya katılan takımlar, kadrolarıyla.</summary>
        Task<IReadOnlyList<ProviderTeam>> GetTournamentTeamsAsync(string tournamentExternalId, CancellationToken ct);

        /// <summary>Takımı adıyla arar (kadrolarıyla).</summary>
        Task<IReadOnlyList<ProviderTeam>> SearchTeamsAsync(Game game, string name, CancellationToken ct);

        /// <summary>Turnuvanın eleme ağacı (Faz 11a-1): maçlar ve her maçın önceki maçları (kazanan ya da kaybeden gelir).</summary>
        Task<IReadOnlyList<ProviderBracketMatch>> GetTournamentBracketAsync(ProviderTournament tournament, CancellationToken ct);
    }

    // Sağlayıcıdan bağımsız ara modeller (DTO). Senkron servisi sadece bunları bilir.

    public record ProviderPerson(
        string ExternalId,
        string Nickname,
        string? FirstName,
        string? LastName,
        string? Nationality,
        string? ImageUrl,
        RosterRole Role,
        string? Position);

    public record ProviderTeam(
        string ExternalId,
        string Name,
        string? Acronym,
        string? Slug,
        string? Region,
        string? ImageUrl,
        IReadOnlyList<ProviderPerson>? Roster);

    public record ProviderTournament(
        string ExternalId,
        string Name,
        string? LeagueName,
        string? SerieName,
        string? Tier,
        string? Region,
        string? ImageUrl,
        DateTime? BeginAt,
        DateTime? EndAt);

    public record ProviderOpponent(ProviderTeam Team, int? Score);

    public record ProviderStream(StreamPlatform Platform, string Channel, string Url, string? Language, bool IsOfficial);

    public record ProviderMatch(
        string ExternalId,
        string? Name,
        MatchStatus Status,
        int? BestOf,
        DateTime? ScheduledAt,
        DateTime? BeginAt,
        DateTime? EndAt,
        string? WinnerExternalTeamId,
        ProviderTournament Tournament,
        IReadOnlyList<ProviderOpponent> Opponents,
        IReadOnlyList<ProviderStream> Streams);

    /// <summary>Ağaçtaki bir maçın önceki maçı: <paramref name="Loser"/> true ise o maçın kaybedeni gelir (çift eleme alt ağacı).</summary>
    public record ProviderPreviousMatch(string MatchExternalId, bool Loser);

    public record ProviderBracketMatch(ProviderMatch Match, IReadOnlyList<ProviderPreviousMatch> Previous);
}
