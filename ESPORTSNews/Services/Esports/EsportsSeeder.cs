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

            var games = Catalog().ToList();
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

            // Turnuva ve maçlar artık başlangıç verisinde yok: hepsi gerçek veri kaynaklarından gelir.
            await db.SaveChangesAsync(ct);
        }

        /// <summary>
        /// E-sporda turnuvası olan oyunların güncel listesi. PandaScoreSlug dolu olan oyunların maç ve takım verisi
        /// PandaScore'dan çekilir (ücretsiz plan, 10 oyun ≈ saatte 380 istek).
        /// </summary>
        public static IEnumerable<Game> Catalog() => new[]
        {
            G(1, "cs2", "Counter-Strike 2", L.Key("Taktiksel Nişancı"), "counter-strike2.png", "counter strike cs2 cs go csgo", "csgo"),
            G(2, "valorant", "VALORANT", L.Key("Taktiksel Nişancı"), "valorant.png", "valo vct", "valorant"),
            G(3, "lol", "League of Legends", L.Key("MOBA"), "league-of-legends.png", "lol league lck lec lpl worlds", "lol"),
            G(4, "dota2", "Dota 2", L.Key("MOBA"), "dota2.png", "dota ti the international", "dota2"),
            G(5, "mlbb", "Mobile Legends: Bang Bang", L.Key("Mobil MOBA"), "mlbb.png", "mlbb mobile legends mpl", "mlbb"),
            G(6, "rainbow6", "Rainbow Six Siege", L.Key("Taktiksel Nişancı"), "rainbow6.png", "r6 rainbow 6 siege", "r6siege"),
            G(7, "rocket-league", "Rocket League", L.Key("Spor"), "rocket-league.png", "rl rlcs", "rl"),
            G(8, "overwatch", "Overwatch 2", L.Key("Kahraman Nişancı"), "overwatch.png", "ow ow2 owcs", "ow"),
            G(9, "call-of-duty", "Call of Duty", L.Key("Nişancı"), "call-of-duty.png", "cod cdl call of duty league", "codmw"),
            G(10, "ea-sports-fc", "EA SPORTS FC", L.Key("Spor"), "ea-sports-fc.png", "fifa fc eafc", "fifa"),
            G(11, "pubg-mobile", "PUBG MOBILE", L.Key("Battle Royale"), "pubg-mobile.png", "pubg mobile pubgm pmgc", null),
            G(12, "apex-legends", "Apex Legends", L.Key("Battle Royale"), "apex-legends.png", "apex algs", null),
        };

        /// <summary>Kataloğu mevcut veritabanına uygular: yeni oyunları ekler, mevcutları günceller, listeden
        /// çıkan ve hiç takımı/turnuvası olmayan oyunları siler.</summary>
        public static async Task SyncGameCatalogAsync(AppDbContext db, CancellationToken ct = default)
        {
            var catalog = Catalog().ToList();
            var existing = await db.Games.ToListAsync(ct);
            foreach (var g in catalog)
            {
                var game = existing.FirstOrDefault(e => e.Slug == g.Slug);
                if (game == null) { db.Games.Add(g); continue; }
                game.Name = g.Name;
                game.Genre = g.Genre;
                game.ImageUrl = g.ImageUrl;
                game.SearchAliases = g.SearchAliases;
                game.PandaScoreSlug = g.PandaScoreSlug;
                game.DisplayOrder = g.DisplayOrder;
            }

            var slugs = catalog.Select(g => g.Slug).ToHashSet();
            foreach (var old in existing.Where(e => !slugs.Contains(e.Slug)))
            {
                var used = await db.Teams.AnyAsync(t => t.GameId == old.Id, ct) || await db.Tournaments.AnyAsync(t => t.GameId == old.Id, ct);
                if (used) old.DisplayOrder = 100 + old.DisplayOrder; // veri varsa silme, listenin sonuna at
                else db.Games.Remove(old);
            }
            await db.SaveChangesAsync(ct);
        }

        /// <summary>
        /// Eski sürümlerin eklediği örnek turnuvaları ve maçları siler (2024 PGL Copenhagen, Worlds 2024).
        /// Hiçbir veri kaynağına bağlı olmayan turnuvalar örnek veridir; maçları cascade ile silinir.
        /// </summary>
        public static async Task<int> RemoveSampleDataAsync(AppDbContext db, CancellationToken ct = default)
        {
            var linked = db.ExternalIds.Where(x => x.EntityType == EntityType.Tournament).Select(x => x.EntityId);
            var samples = await db.Tournaments.Where(t => !linked.Contains(t.Id)).ToListAsync(ct);
            if (samples.Count == 0) return 0;
            db.Tournaments.RemoveRange(samples);
            await db.SaveChangesAsync(ct);
            return samples.Count;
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
