using ESPORTSNews.Data;
using ESPORTSNews.Models.Esports;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Esports
{
    /// <summary>
    /// Veritabanı boşsa sitenin önceki statik sayfalarındaki oyun, takım ve turnuvaları ekler.
    /// Böylece PandaScore anahtarı olmadan da sayfalar dolu görünür. Senkron çalışınca aynı isimli
    /// takımlar PandaScore kayıtlarına bağlanır.
    /// </summary>
    public static class EsportsSeeder
    {
        public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
        {
            if (await db.Games.AnyAsync(ct)) return;

            // PandaScoreSlug sadece ilk fazdaki oyunlarda dolu: ücretsiz planda istek limitini korumak için.
            var games = new List<Game>
            {
                G(1, "cs2", "Counter-Strike 2", "Taktiksel Nişancı", "counter-strike2.png", "counter strike cs2 cs go csgo", "csgo"),
                G(2, "valorant", "VALORANT", "Taktiksel Nişancı", "valorant.png", "valo vct", "valorant"),
                G(3, "lol", "League of Legends", "MOBA", "league-of-legends.png", "lol league", "lol"),
                G(4, "dota2", "Dota 2", "MOBA", "dota2.png", "dota", null),
                G(5, "pubg-mobile", "PUBG MOBILE", "Battle Royale", "pubg-mobile.png", "pubg mobile pubgm", null),
                G(6, "pubg", "PUBG", "Battle Royale", "pubg.png", "playerunknown's battlegrounds", null),
                G(7, "cod-warzone", "COD Warzone", "Battle Royale", "cod-warzone.png", "call of duty cod", null),
                G(8, "rainbow6", "Rainbow Six Siege", "Taktiksel Nişancı", "rainbow6.png", "r6 rainbow 6 siege", null),
                G(9, "rocket-league", "Rocket League", "Spor", "rocket-league.png", "rl", null),
                G(10, "apex-legends", "Apex Legends", "Battle Royale", "apex-legends.png", "apex", null),
                G(11, "fortnite", "Fortnite", "Battle Royale", "fortnite.png", "fn", null),
                G(12, "fc25", "EA SPORTS FC 25", "Spor", "fc25.png", "fifa fc 25", null),
            };
            db.Games.AddRange(games);

            var cs2 = games[0];
            var lol = games[2];

            Team T(Game game, string name, string slug, string image, string? aliases = null)
            {
                var team = new Team
                {
                    Game = game,
                    Name = name,
                    Slug = slug,
                    LogoUrl = $"/images/teams/{(game == cs2 ? "cs2" : "lol")}/{image}",
                    SearchAliases = aliases,
                    Organization = new Organization { Name = name, Slug = slug, LogoUrl = $"/images/teams/{(game == cs2 ? "cs2" : "lol")}/{image}" }
                };
                db.Teams.Add(team);
                return team;
            }

            var ef = T(cs2, "Eternal Fire", "eternal-fire", "eternalfire.png", "ef");
            var c9 = T(cs2, "Cloud9", "cloud9", "cloud9.png", "c9 cloud 9");
            var faze = T(cs2, "FaZe Clan", "faze-clan", "faze.png", "faze");
            var g2 = T(cs2, "G2 Esports", "g2-esports", "g2.png", "g2");
            var mouz = T(cs2, "MOUZ", "mouz", "mouz.png", "mousesports");
            var navi = T(cs2, "Natus Vincere", "natus-vincere", "navi.png", "navi");
            var pain = T(cs2, "paiN Gaming", "pain-gaming", "pain.png", "pain");
            var spirit = T(cs2, "Team Spirit", "team-spirit", "teamspirit.png", "spirit");

            var fly = T(lol, "FlyQuest", "flyquest", "fly.png", "fly");
            var geng = T(lol, "Gen.G", "gen-g", "geng.png", "geng gen g");
            var t1 = T(lol, "T1", "t1", "t1.png", "skt");
            var tes = T(lol, "Top Esports", "top-esports", "tes.png", "tes");
            var blg = T(lol, "Bilibili Gaming", "bilibili-gaming", "blg.png", "blg");
            var hle = T(lol, "Hanwha Life Esports", "hanwha-life-esports", "hle.png", "hle");
            var lng = T(lol, "LNG Esports", "lng-esports", "lng.png", "lng");
            var wbg = T(lol, "Weibo Gaming", "weibo-gaming", "wbg.png", "wbg");

            var copenhagen = new Tournament
            {
                Game = cs2, Name = "PGL CS2 Major Copenhagen 2024", LeagueName = "PGL", SerieName = "Copenhagen 2024",
                Tier = "s", Status = TournamentStatus.Finished,
                BeginAt = new DateTime(2024, 3, 17, 0, 0, 0, DateTimeKind.Utc), EndAt = new DateTime(2024, 3, 31, 0, 0, 0, DateTimeKind.Utc)
            };
            var worlds = new Tournament
            {
                Game = lol, Name = "2024 World Championship", LeagueName = "Worlds", SerieName = "2024",
                Tier = "s", Status = TournamentStatus.Finished,
                BeginAt = new DateTime(2024, 9, 25, 0, 0, 0, DateTimeKind.Utc), EndAt = new DateTime(2024, 11, 2, 0, 0, 0, DateTimeKind.Utc)
            };
            db.Tournaments.AddRange(copenhagen, worlds);

            void M(Tournament t, Team a, Team b)
            {
                var match = new Match { Tournament = t, Status = MatchStatus.Finished, Name = $"{a.Name} vs {b.Name}" };
                match.Opponents.Add(new MatchOpponent { Team = a, Position = 0 });
                match.Opponents.Add(new MatchOpponent { Team = b, Position = 1 });
                db.Matches.Add(match);
            }

            M(copenhagen, ef, c9); M(copenhagen, faze, g2); M(copenhagen, mouz, navi); M(copenhagen, pain, spirit);
            M(worlds, fly, geng); M(worlds, t1, tes); M(worlds, blg, hle); M(worlds, lng, wbg);

            await db.SaveChangesAsync(ct);
        }

        private static Game G(int order, string slug, string name, string genre, string image, string aliases, string? pandaScoreSlug) => new()
        {
            DisplayOrder = order,
            Slug = slug,
            Name = name,
            Genre = genre,
            ImageUrl = $"/images/games/{image}",
            SearchAliases = aliases,
            PandaScoreSlug = pandaScoreSlug
        };
    }
}
