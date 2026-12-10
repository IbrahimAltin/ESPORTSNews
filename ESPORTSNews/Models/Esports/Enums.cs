namespace ESPORTSNews.Models.Esports
{
    public enum RosterRole
    {
        Player = 0,
        Substitute = 1,
        Coach = 2,
        AssistantCoach = 3,
        Analyst = 4,
        Manager = 5
    }

    public enum MatchStatus
    {
        Upcoming = 0,
        Live = 1,
        Finished = 2,
        Canceled = 3,
        Postponed = 4
    }

    public enum TournamentStatus
    {
        Upcoming = 0,
        Running = 1,
        Finished = 2
    }

    public enum StreamPlatform
    {
        Twitch = 0,
        Kick = 1,
        YouTube = 2,
        Other = 9
    }

    /// <summary>Yayının bir maça nasıl bağlandığı.</summary>
    public enum StreamLinkSource
    {
        None = 0,
        /// <summary>Veri sağlayıcının (PandaScore) verdiği resmi/kayıtlı yayın.</summary>
        Provider = 1,
        /// <summary>Yayın başlığında iki takımın adı geçtiği için otomatik eşleştirildi (düşük güven).</summary>
        TitleMatch = 2
    }

    /// <summary>Harici veri sağlayıcıları. ExternalId tablosunda kullanılır.</summary>
    public enum DataProvider
    {
        Seed = 0,
        PandaScore = 1,
        // 2: eskiden Liquipedia, kullanılmıyor
        Twitch = 3,
        Kick = 4
    }

    public enum EntityType
    {
        Game = 0,
        Organization = 1,
        Team = 2,
        Person = 3,
        Tournament = 4,
        Match = 5
    }
}
