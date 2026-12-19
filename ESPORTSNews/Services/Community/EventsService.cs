using ESPORTSNews.Data;
using ESPORTSNews.Models.Arena;
using ESPORTSNews.Models.Community;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Models.Pickem;
using ESPORTSNews.Services.Arena;
using ESPORTSNews.Services.I18n;
using ESPORTSNews.Services.Pickem;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace ESPORTSNews.Services.Community
{
    /// <summary>Etkinlik kartı (öne çıkanlar, kenar çubuğu).</summary>
    public class EventCard
    {
        public FeaturedKind Kind { get; set; }
        public int? FeaturedId { get; set; }
        public string Icon { get; set; } = "✨";
        public string KindName { get; set; } = "";
        public string Title { get; set; } = "";
        public string? Subtitle { get; set; }
        public string Url { get; set; } = "/Etkinlikler";
        public bool External { get; set; }
        public string? State { get; set; }
        public bool IsLive { get; set; }
        /// <summary>Geri sayım hedefi (UTC) ve etiketi.</summary>
        public DateTime? CountdownTo { get; set; }
        public string? CountdownLabel { get; set; }
        public List<string> Meta { get; set; } = new();
        public string Button { get; set; } = "";
        public string? ImageUrl { get; set; }
        public string? Game { get; set; }
    }

    /// <summary>Etkinlikler sayfasındaki etkinlik türü kartı.</summary>
    public record EventSection(string Key, string Icon, string Name, string Description, string Url, string Status, bool Live);

    /// <summary>"Yaklaşan" takvimindeki satır.</summary>
    public record EventCalendarItem(DateTime At, string Icon, string Title, string Label, string Url);

    /// <summary>Üyenin etkinliklerdeki durumu.</summary>
    public record EventMine(string Icon, string Label, string Value, string Url);

    /// <summary>Yönetimde seçilebilir etkinlik.</summary>
    public record EventCandidate(FeaturedKind Kind, int? RefId, string Label);

    /// <summary>
    /// Etkinlikler merkezi (Faz 11a-5): öne çıkan etkinlikleri çözer, etkinlik türlerinin canlı durumunu, yaklaşan takvimi ve
    /// üyenin katılımını toplar. Etkinliklerin kendisi kendi servislerinde kalır; burası yalnızca okur.
    /// </summary>
    public class EventsService
    {
        public const int MaxFeatured = 3;
        private const string FeaturedCacheKey = "events:featured";
        private const string SidebarCacheKey = "events:sidebar";

        private readonly AppDbContext _db;
        private readonly QuizService _quiz;
        private readonly BracketService _brackets;
        private readonly ClipService _clips;
        private readonly SeasonService _seasons;
        private readonly PickemService _pickem;
        private readonly WatchPartyService _watch;
        private readonly IMemoryCache _cache;

        public EventsService(AppDbContext db, QuizService quiz, BracketService brackets, ClipService clips, SeasonService seasons,
            PickemService pickem, WatchPartyService watch, IMemoryCache cache)
        {
            _watch = watch;
            _db = db;
            _quiz = quiz;
            _brackets = brackets;
            _clips = clips;
            _seasons = seasons;
            _pickem = pickem;
            _cache = cache;
        }

        public void InvalidateFeatured()
        {
            _cache.Remove(FeaturedCacheKey);
            _cache.Remove(SidebarCacheKey);
        }

        public static string KindName(FeaturedKind k) => k switch
        {
            FeaturedKind.Quiz => L.T("Quiz gecesi"),
            FeaturedKind.ArenaTournament => L.T("Topluluk turnuvası"),
            FeaturedKind.Season => L.T("Aylık sezon"),
            FeaturedKind.Bracket => L.T("Ağaç tahmini"),
            FeaturedKind.ClipWeek => L.T("Haftanın klibi"),
            FeaturedKind.Pickem => L.T("Tahmin Ligi"),
            FeaturedKind.WatchParty => L.T("Ortak yayın"),
            _ => L.T("Duyuru")
        };

        public static string KindIcon(FeaturedKind k) => k switch
        {
            FeaturedKind.Quiz => "🧠",
            FeaturedKind.ArenaTournament => "🏆",
            FeaturedKind.Season => "📅",
            FeaturedKind.Bracket => "🌳",
            FeaturedKind.ClipWeek => "🎬",
            FeaturedKind.Pickem => "🎯",
            FeaturedKind.WatchParty => "📺",
            _ => "📣"
        };

        /// <summary>Özel duyurunun bağlantısı yalnızca site içi yol ya da https olabilir.</summary>
        public static bool SafeUrl(string? url, out bool external)
        {
            external = false;
            if (string.IsNullOrWhiteSpace(url)) return false;
            if (url.StartsWith('/') && !url.StartsWith("//") && !url.Contains('\\')) return true;
            if (Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps) { external = true; return true; }
            return false;
        }

        // ---------- Öne çıkanlar ----------

        /// <summary>Gösterilecek öne çıkanlar (en fazla 3). Biten ya da süresi dolan etkinlikler atlanır. Kısa süre önbellekte.</summary>
        public async Task<List<EventCard>> FeaturedAsync(CancellationToken ct)
        {
            if (_cache.TryGetValue(FeaturedCacheKey, out List<EventCard>? hit) && hit != null) return hit;
            var now = DateTime.UtcNow;
            var rows = await _db.FeaturedEvents.AsNoTracking()
                .Where(f => f.IsActive && (f.ShowFrom == null || f.ShowFrom <= now) && (f.ShowUntil == null || f.ShowUntil > now))
                .OrderBy(f => f.SortOrder).ThenBy(f => f.Id).Take(12).ToListAsync(ct);
            var cards = new List<EventCard>();
            foreach (var f in rows)
            {
                var c = await CardAsync(f, now, ct);
                if (c != null) cards.Add(c);
                if (cards.Count >= MaxFeatured) break;
            }
            _cache.Set(FeaturedCacheKey, cards, TimeSpan.FromSeconds(20));
            return cards;
        }

        /// <summary>Kaydı karta çevirir; hedef etkinlik bitti, silindi ya da yayında değilse null.</summary>
        public async Task<EventCard?> CardAsync(FeaturedEvent f, DateTime now, CancellationToken ct)
        {
            var c = f.Kind == FeaturedKind.Custom ? await CustomAsync(f) : f.Kind switch
            {
                FeaturedKind.Quiz when f.RefId != null => await QuizCardAsync(f.RefId.Value, now, ct),
                FeaturedKind.ArenaTournament when f.RefId != null => await ArenaCardAsync(f.RefId.Value, ct),
                FeaturedKind.Season when f.RefId != null => await SeasonCardAsync(f.RefId.Value, ct),
                FeaturedKind.Bracket when f.RefId != null => await BracketCardAsync(f.RefId.Value, ct),
                FeaturedKind.ClipWeek => await ClipCardAsync(ct),
                FeaturedKind.Pickem => await PickemCardAsync(now, ct),
                FeaturedKind.WatchParty when f.RefId != null => await WatchCardAsync(f.RefId.Value, now, ct),
                _ => null
            };
            if (c == null) return null;
            c.FeaturedId = f.Id;
            if (!string.IsNullOrWhiteSpace(f.Title)) c.Title = f.Title;
            if (!string.IsNullOrWhiteSpace(f.Subtitle)) c.Subtitle = f.Subtitle;
            return c;
        }

        private static Task<EventCard?> CustomAsync(FeaturedEvent f)
        {
            if (string.IsNullOrWhiteSpace(f.Title) || !SafeUrl(f.Url, out var external)) return Task.FromResult<EventCard?>(null);
            return Task.FromResult<EventCard?>(new EventCard
            {
                Kind = FeaturedKind.Custom, Icon = KindIcon(FeaturedKind.Custom), KindName = KindName(FeaturedKind.Custom),
                Title = f.Title!, Url = f.Url!, External = external, Button = L.T("Detaylar"), CountdownTo = f.ShowUntil,
                CountdownLabel = f.ShowUntil != null ? L.T("Bitmesine") : null
            });
        }

        private async Task<EventCard?> QuizCardAsync(int id, DateTime now, CancellationToken ct)
        {
            var q = await _db.QuizNights.AsNoTracking().Include(x => x.Game).FirstOrDefaultAsync(x => x.Id == id, ct);
            if (q == null) return null;
            var count = await _db.QuizQuestions.CountAsync(x => x.QuizNightId == id, ct);
            var state = QuizService.StateOf(q, count, now);
            if (state is not (QuizState.Upcoming or QuizState.Live)) return null;
            var live = state == QuizState.Live;
            var c = new EventCard
            {
                Kind = FeaturedKind.Quiz, Icon = KindIcon(FeaturedKind.Quiz), KindName = KindName(FeaturedKind.Quiz), Title = q.Title,
                Subtitle = q.Description, Url = QuizService.Url(q), IsLive = live, State = QuizService.StateName(state),
                CountdownTo = live ? null : q.StartsAt, CountdownLabel = live ? null : L.T("Başlamasına"),
                Button = live ? L.T("Hemen katıl") : L.T("Hatırlat"), ImageUrl = q.Game?.ImageUrl, Game = q.Game?.Name
            };
            c.Meta.Add(TournamentService.When(q.StartsAt));
            c.Meta.Add(L.T("{0} soru", count));
            if (q.FirstPoints > 0) c.Meta.Add(L.T("birinciye +{0} puan", q.FirstPoints));
            return c;
        }

        private async Task<EventCard?> WatchCardAsync(int id, DateTime now, CancellationToken ct)
        {
            var p = await _db.WatchParties.AsNoTracking().Include(x => x.Game).FirstOrDefaultAsync(x => x.Id == id, ct);
            if (p == null) return null;
            var state = WatchPartyService.StateOf(p, now);
            if (state is not (WatchState.Upcoming or WatchState.Live)) return null;
            var live = state == WatchState.Live;
            var c = new EventCard
            {
                Kind = FeaturedKind.WatchParty, Icon = KindIcon(FeaturedKind.WatchParty), KindName = KindName(FeaturedKind.WatchParty), Title = p.Title,
                Subtitle = p.Description, Url = WatchPartyService.Url(p), IsLive = live, State = WatchPartyService.StateName(state),
                CountdownTo = live ? p.EndsAt : p.StartsAt, CountdownLabel = live ? L.T("Bitmesine") : L.T("Başlamasına"),
                Button = live ? L.T("Birlikte izle") : L.T("Hatırlat"), ImageUrl = p.CoverUrl ?? p.Game?.ImageUrl, Game = p.Game?.Name
            };
            c.Meta.Add("🎙 " + WatchPartyService.Streamer(p));
            c.Meta.Add(WatchPartyService.PlatformName(p.Platform));
            c.Meta.Add(TournamentService.When(p.StartsAt));
            return c;
        }

        private async Task<EventCard?> ArenaCardAsync(int id, CancellationToken ct)
        {
            var t = await _db.ArenaTournaments.AsNoTracking().Include(x => x.Game).FirstOrDefaultAsync(x => x.Id == id, ct);
            if (t == null || t.Status is ArenaTournamentStatus.Draft or ArenaTournamentStatus.Finished or ArenaTournamentStatus.Cancelled) return null;
            var teams = await _db.ArenaEntries.CountAsync(e => e.TournamentId == id && e.Status == ArenaEntryStatus.Registered, ct);
            var running = t.Status == ArenaTournamentStatus.Running;
            var c = new EventCard
            {
                Kind = FeaturedKind.ArenaTournament, Icon = KindIcon(FeaturedKind.ArenaTournament), KindName = KindName(FeaturedKind.ArenaTournament),
                Title = t.Title, Url = $"/Arena/Turnuva/{t.Id}/{t.Slug}", IsLive = running, State = TournamentService.StatusName(t.Status),
                ImageUrl = t.Game.ImageUrl, Game = t.Game.Name,
                Button = t.Status == ArenaTournamentStatus.Registration ? L.T("Kayıt ol") : running ? L.T("İzle") : L.T("Detaylar")
            };
            if (!running)
            {
                var regClose = t.Status == ArenaTournamentStatus.Registration ? t.RegistrationClosesAt : null;
                c.CountdownTo = regClose ?? t.StartsAt;
                c.CountdownLabel = regClose != null ? L.T("Kayıt kapanışına") : L.T("Başlamasına");
            }
            c.Meta.Add(TournamentService.When(t.StartsAt));
            c.Meta.Add(t.MaxTeams > 0 ? L.T("{0}/{1} takım", teams, t.MaxTeams) : L.T("{0} takım", teams));
            if (!string.IsNullOrWhiteSpace(t.PrizeText)) c.Meta.Add("🎁 " + t.PrizeText);
            return c;
        }

        private async Task<EventCard?> SeasonCardAsync(int id, CancellationToken ct)
        {
            var s = (await _seasons.ListAsync(false, ct)).FirstOrDefault(x => x.Season.Id == id);
            if (s.Season == null || s.State == ArenaSeasonState.Done) return null;
            var c = new EventCard
            {
                Kind = FeaturedKind.Season, Icon = KindIcon(FeaturedKind.Season), KindName = KindName(FeaturedKind.Season),
                Title = s.Season.Name, Subtitle = s.Season.Description, Url = SeasonService.SeasonUrl(s.Season),
                IsLive = s.State is ArenaSeasonState.Active or ArenaSeasonState.Final, State = SeasonService.StateName(s.State),
                ImageUrl = s.Season.Game.ImageUrl, Game = s.Season.Game.Name, Button = L.T("Sıralamayı gör")
            };
            if (s.State == ArenaSeasonState.Upcoming) { c.CountdownTo = s.Season.StartsAt; c.CountdownLabel = L.T("Başlamasına"); }
            else if (s.State == ArenaSeasonState.Active) { c.CountdownTo = s.Season.EndsAt; c.CountdownLabel = L.T("Bitmesine"); }
            c.Meta.Add(TournamentService.WhenShort(s.Season.StartsAt) + " – " + TournamentService.WhenShort(s.Season.EndsAt));
            c.Meta.Add(L.T("İlk {0} takım finale", s.Season.FinalTeams));
            return c;
        }

        private async Task<EventCard?> BracketCardAsync(int tournamentId, CancellationToken ct)
        {
            var b = await _brackets.LoadAsync(tournamentId, ct);
            if (b == null || b.Finished || !(b.Ready || b.Locked)) return null;
            var players = await _db.BracketPicks.Where(p => p.TournamentId == tournamentId).Select(p => p.UserId).Distinct().CountAsync(ct);
            var c = new EventCard
            {
                Kind = FeaturedKind.Bracket, Icon = KindIcon(FeaturedKind.Bracket), KindName = KindName(FeaturedKind.Bracket),
                Title = b.Tournament.DisplayName, Url = $"/Tahmin/Agac/{tournamentId}", IsLive = b.Locked,
                State = b.Locked ? L.T("Kilitlendi, sonuçlar geliyor") : L.T("Tahmine açık"),
                ImageUrl = b.Tournament.Game?.ImageUrl, Game = b.Tournament.Game?.Name,
                Button = b.Locked ? L.T("Sıralamayı gör") : L.T("Ağacı doldur"),
                CountdownTo = b.Locked ? null : b.LocksAt, CountdownLabel = b.Locked ? null : L.T("Kilitlenmesine")
            };
            c.Meta.Add(L.T("En fazla {0} puan", b.MaxPoints));
            c.Meta.Add(L.T("{0} katılımcı", players));
            return c;
        }

        private async Task<EventCard?> ClipCardAsync(CancellationToken ct)
        {
            if (!_clips.Options.Enabled) return null;
            var week = ClipService.CurrentWeek;
            var clips = await _clips.Visible().CountAsync(c => c.WeekStart == week, ct);
            var c = new EventCard
            {
                Kind = FeaturedKind.ClipWeek, Icon = KindIcon(FeaturedKind.ClipWeek), KindName = KindName(FeaturedKind.ClipWeek),
                Title = L.T("Haftanın klibi"), Subtitle = L.T("Oyun kliplerini paylaş, haftanın en iyisini topluluk seçsin. Kazanana sadakat puanı."),
                Url = "/Klipler", IsLive = true, State = L.T("Oylama sürüyor"), Button = L.T("Klipleri izle"),
                CountdownTo = ClipService.WeekEnd(week), CountdownLabel = L.T("Oylamanın bitmesine")
            };
            c.Meta.Add(ClipService.WeekLabel(week));
            c.Meta.Add(L.T("{0} klip", clips));
            c.Meta.Add(L.T("İlk üç: +{0}, +{1}, +{2}", _clips.Options.FirstPoints, _clips.Options.SecondPoints, _clips.Options.ThirdPoints));
            return c;
        }

        private async Task<EventCard?> PickemCardAsync(DateTime now, CancellationToken ct)
        {
            var open = await _pickem.OpenMatchesQuery(now, null).CountAsync(ct);
            var next = await _pickem.OpenMatchesQuery(now, null).Select(m => (DateTime?)m.ScheduledAt).FirstOrDefaultAsync(ct);
            var c = new EventCard
            {
                Kind = FeaturedKind.Pickem, Icon = KindIcon(FeaturedKind.Pickem), KindName = KindName(FeaturedKind.Pickem),
                Title = L.T("Tahmin Ligi"), Subtitle = L.T("Maç başlamadan kazananı ve skoru tahmin et, puan topla, liderlik tablosuna çık."),
                Url = "/Tahmin", State = open > 0 ? L.T("Tahmine açık") : null, Button = L.T("Tahmin yap"),
                CountdownTo = next, CountdownLabel = next != null ? L.T("Sıradaki maça") : null
            };
            c.Meta.Add(L.T("{0} maç tahmine açık", open));
            return c;
        }

        // ---------- Yönetim ----------

        /// <summary>Öne çıkarılabilecek etkinlikler (yönetim seçim listesi, Türkçe).</summary>
        public async Task<List<EventCandidate>> CandidatesAsync(CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var list = new List<EventCandidate>
            {
                new(FeaturedKind.ClipWeek, null, "🎬 Haftanın klibi (her hafta o haftanın oylaması)"),
                new(FeaturedKind.Pickem, null, "🎯 Tahmin Ligi (maç tahmini)")
            };
            var quizzes = await _db.QuizNights.AsNoTracking().Where(q => q.CancelledAt == null && q.SettledAt == null)
                .OrderBy(q => q.StartsAt).Take(30).Select(q => new { q.Id, q.Title, q.StartsAt, q.IsPublished }).ToListAsync(ct);
            list.AddRange(quizzes.Select(q => new EventCandidate(FeaturedKind.Quiz, q.Id,
                $"🧠 Quiz: {q.Title} · {TournamentService.WhenShort(q.StartsAt)}{(q.IsPublished ? "" : " (taslak)")}")));
            var arena = await _db.ArenaTournaments.AsNoTracking()
                .Where(t => t.Status != ArenaTournamentStatus.Finished && t.Status != ArenaTournamentStatus.Cancelled)
                .OrderBy(t => t.StartsAt).Take(30).Select(t => new { t.Id, t.Title, t.StartsAt, t.Status }).ToListAsync(ct);
            list.AddRange(arena.Select(t => new EventCandidate(FeaturedKind.ArenaTournament, t.Id,
                $"🏆 Turnuva: {t.Title} · {TournamentService.WhenShort(t.StartsAt)} · {TournamentService.StatusName(t.Status)}")));
            foreach (var s in (await _seasons.ListAsync(true, ct)).Where(x => x.State != ArenaSeasonState.Done).Take(20))
                list.Add(new EventCandidate(FeaturedKind.Season, s.Season.Id,
                    $"📅 Sezon: {s.Season.Name} · {SeasonService.StateName(s.State)}{(s.Season.IsPublished ? "" : " (taslak)")}"));
            var parties = await _db.WatchParties.AsNoTracking().Where(p => p.CancelledAt == null && p.SettledAt == null && p.EndsAt > now)
                .OrderBy(p => p.StartsAt).Take(30).ToListAsync(ct);
            list.AddRange(parties.Select(p => new EventCandidate(FeaturedKind.WatchParty, p.Id,
                $"📺 Ortak yayın: {p.Title} · {TournamentService.WhenShort(p.StartsAt)}{(p.IsPublished ? "" : " (taslak)")}")));
            foreach (var b in (await _brackets.ListAsync(ct)).Where(b => !b.Finished).Take(20))
                list.Add(new EventCandidate(FeaturedKind.Bracket, b.Tournament.Id,
                    $"🌳 Ağaç tahmini: {b.Tournament.DisplayName}{(b.Locked ? " (kilitli)" : "")}"));
            return list;
        }

        // ---------- Etkinlikler sayfası ----------

        public async Task<List<EventSection>> SectionsAsync(CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var sections = new List<EventSection>();

            var open = await _pickem.OpenMatchesQuery(now, null).CountAsync(ct);
            sections.Add(new("pickem", "🎯", L.T("Maç tahmini"),
                L.T("Maç başlamadan kazananı ve skoru tahmin et, puan topla, liderlik tablosuna çık."), "/Tahmin",
                open > 0 ? L.T("{0} maç tahmine açık", open) : L.T("Şu an tahmine açık maç yok"), false));

            var brackets = await _brackets.ListAsync(ct);
            var openB = brackets.Where(b => b.Ready && !b.Locked).ToList();
            var nextLock = openB.Where(b => b.LocksAt != null).Select(b => b.LocksAt!.Value).DefaultIfEmpty().Min();
            sections.Add(new("bracket", "🌳", L.T("Ağaç tahmini"),
                L.T("Büyük turnuvaların eleme ağacını şampiyona kadar doldur; her tur bir öncekinin iki katı puan."), "/Tahmin/Agac",
                openB.Count > 0 ? L.T("{0} ağaç açık · ilk kilit {1}", openB.Count, TournamentService.WhenShort(nextLock))
                    : brackets.Any(b => b.Locked && !b.Finished) ? L.T("Ağaçlar kilitli, sonuçlar geliyor") : L.T("Şu an açık ağaç yok"),
                brackets.Any(b => b.Locked && !b.Finished)));

            var week = ClipService.CurrentWeek;
            var clips = await _clips.Visible().CountAsync(c => c.WeekStart == week, ct);
            sections.Add(new("clips", "🎬", L.T("Haftanın klibi"),
                L.T("Oyun kliplerini paylaş, haftanın en iyisini topluluk seçsin. Kazanana sadakat puanı."), "/Klipler",
                L.T("Bu hafta {0} klip · oylama {1} biter", clips, TournamentService.WhenShort(ClipService.WeekEnd(week))), false));

            var nq = await _quiz.NextAsync(ct);
            sections.Add(new("quiz", "🧠", L.T("Quiz geceleri"),
                L.T("Canlı e-spor bilgi yarışması: süreli sorular, anlık sıralama, ilk üçe sadakat puanı."), "/Quiz",
                nq == null ? L.T("Planlanmış quiz yok")
                    : nq.Value.State == QuizState.Live ? L.T("Şu an canlı: {0}", nq.Value.Quiz.Title)
                    : L.T("Sıradaki: {0}, {1}", nq.Value.Quiz.Title, TournamentService.When(nq.Value.Quiz.StartsAt)),
                nq?.State == QuizState.Live));

            var nw = await _watch.NextAsync(ct);
            var nwLive = nw != null && WatchPartyService.StateOf(nw, now) == WatchState.Live;
            sections.Add(new("watch", "📺", L.T("Ortak yayınlar"),
                L.T("Büyük maçları yayıncılarla birlikte izle: canlı sohbet, mini tahminler ve katılım puanı."), "/OrtakYayin",
                nw == null ? L.T("Planlanmış ortak yayın yok")
                    : nwLive ? L.T("Şu an canlı: {0}", nw.Title)
                    : L.T("Sıradaki: {0}, {1}", nw.Title, TournamentService.When(nw.StartsAt)),
                nwLive));

            var seasons = await _seasons.CurrentAsync(ct);
            sections.Add(new("seasons", "📅", L.T("Aylık sezonlar"),
                L.T("Topluluk turnuvalarından sezon puanı topla; ayın sonunda ilk takımlar sezon finalinde."), "/Arena/Sezonlar",
                seasons.Count > 0 ? L.T("{0} sezon sürüyor", seasons.Count) : L.T("Şu an süren sezon yok"), false));

            var arena = await _db.ArenaTournaments.AsNoTracking()
                .Where(t => t.Status == ArenaTournamentStatus.Registration || t.Status == ArenaTournamentStatus.RegistrationClosed || t.Status == ArenaTournamentStatus.Running)
                .GroupBy(t => t.Status).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
            var reg = arena.Where(a => a.Key == ArenaTournamentStatus.Registration).Sum(a => a.N);
            var run = arena.Where(a => a.Key == ArenaTournamentStatus.Running).Sum(a => a.N);
            sections.Add(new("arena", "🏆", L.T("Topluluk turnuvaları"),
                L.T("Takımını kur, Arena turnuvalarına katıl; galibiyet ve şampiyonluk sadakat puanı getirir."), "/Arena/Turnuvalar",
                reg + run == 0 ? L.T("Şu an açık turnuva yok") : L.T("{0} kayıt açık · {1} devam ediyor", reg, run), run > 0));
            return sections;
        }

        /// <summary>Önümüzdeki 14 günün etkinlik takvimi.</summary>
        public async Task<List<EventCalendarItem>> CalendarAsync(CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var until = now.AddDays(14);
            var items = new List<EventCalendarItem>();

            var quizzes = await _db.QuizNights.AsNoTracking()
                .Where(q => q.IsPublished && q.CancelledAt == null && q.StartsAt > now && q.StartsAt < until).Take(10).ToListAsync(ct);
            items.AddRange(quizzes.Select(q => new EventCalendarItem(q.StartsAt, "🧠", q.Title, L.T("Quiz başlıyor"), QuizService.Url(q))));

            var parties = await _db.WatchParties.AsNoTracking()
                .Where(p => p.IsPublished && p.CancelledAt == null && p.StartsAt > now && p.StartsAt < until).Take(10).ToListAsync(ct);
            items.AddRange(parties.Select(p => new EventCalendarItem(p.StartsAt, "📺", p.Title, L.T("Ortak yayın başlıyor"), WatchPartyService.Url(p))));

            var arena = await _db.ArenaTournaments.AsNoTracking()
                .Where(t => (t.Status == ArenaTournamentStatus.Registration || t.Status == ArenaTournamentStatus.RegistrationClosed)
                            && t.StartsAt < until).Take(20).ToListAsync(ct);
            foreach (var t in arena)
            {
                var url = $"/Arena/Turnuva/{t.Id}/{t.Slug}";
                if (t.Status == ArenaTournamentStatus.Registration && t.RegistrationClosesAt > now)
                    items.Add(new(t.RegistrationClosesAt.Value, "📝", t.Title, L.T("Kayıt kapanıyor"), url));
                if (t.StartsAt > now) items.Add(new(t.StartsAt, "🏆", t.Title, L.T("Turnuva başlıyor"), url));
            }

            foreach (var b in (await _brackets.ListAsync(ct)).Where(b => b.Ready && !b.Locked && b.LocksAt > now && b.LocksAt < until))
                items.Add(new(b.LocksAt!.Value, "🌳", b.Tournament.DisplayName, L.T("Ağaç tahmini kilitleniyor"), $"/Tahmin/Agac/{b.Tournament.Id}"));

            if (_clips.Options.Enabled)
                items.Add(new(ClipService.WeekEnd(ClipService.CurrentWeek), "🎬", L.T("Haftanın klibi"), L.T("Oylama bitiyor"), "/Klipler"));

            foreach (var s in await _seasons.CurrentAsync(ct))
                if (s.Season.EndsAt > now && s.Season.EndsAt < until)
                    items.Add(new(s.Season.EndsAt, "📅", s.Season.Name, L.T("Sezon bitiyor"), SeasonService.SeasonUrl(s.Season)));
            foreach (var s in (await _seasons.ListAsync(false, ct)).Where(x => x.State == ArenaSeasonState.Upcoming && x.Season.StartsAt < until))
                items.Add(new(s.Season.StartsAt, "📅", s.Season.Name, L.T("Sezon başlıyor"), SeasonService.SeasonUrl(s.Season)));

            return items.OrderBy(i => i.At).Take(12).ToList();
        }

        /// <summary>Üyenin etkinliklerdeki durumu.</summary>
        public async Task<List<EventMine>> MineAsync(int userId, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var list = new List<EventMine>();
            var points = await _db.Users.Where(u => u.Id == userId).Select(u => u.LoyaltyPoints).FirstOrDefaultAsync(ct);
            list.Add(new("⭐", L.T("Sadakat puanın"), points.ToString("N0"), "/Tahmin/Tahminlerim"));

            var pending = await _db.Predictions.CountAsync(p => p.UserId == userId && p.Status == PredictionStatus.Pending, ct);
            list.Add(new("🎯", L.T("Sonuç bekleyen tahminlerin"), pending.ToString(), "/Tahmin/Tahminlerim"));

            var trees = await _db.BracketPicks.Where(p => p.UserId == userId && p.Tournament.BracketSettledAt == null)
                .Select(p => p.TournamentId).Distinct().CountAsync(ct);
            list.Add(new("🌳", L.T("Süren ağaç tahminlerin"), trees.ToString(), "/Tahmin/Agac"));

            var week = ClipService.CurrentWeek;
            var myClips = await _clips.MyClipCountAsync(userId, week, ct);
            var votes = (await _clips.MyVotesAsync(userId, week, ct)).Count;
            list.Add(new("🎬", L.T("Bu haftaki klipler / oyların"), $"{myClips}/{_clips.Options.MaxClipsPerWeek} · {votes}/{_clips.Options.VotesPerWeek}", "/Klipler"));

            var reminders = await _db.QuizReminders.Where(r => r.UserId == userId)
                .Join(_db.QuizNights.Where(q => q.StartsAt > now && q.CancelledAt == null), r => r.QuizNightId, q => q.Id, (r, q) => q.Id)
                .CountAsync(ct);
            list.Add(new("🔔", L.T("Kurduğun quiz hatırlatmaları"), reminders.ToString(), "/Quiz"));

            var watched = await _db.WatchPresences.CountAsync(x => x.UserId == userId && x.Qualified, ct);
            list.Add(new("📺", L.T("Katıldığın ortak yayınlar"), watched.ToString(), "/OrtakYayin"));

            var arena = await _db.ArenaEntryPlayers.Where(p => p.UserId == userId
                    && (p.Entry.Tournament.Status == ArenaTournamentStatus.Registration || p.Entry.Tournament.Status == ArenaTournamentStatus.RegistrationClosed
                        || p.Entry.Tournament.Status == ArenaTournamentStatus.Running))
                .Select(p => p.TournamentId).Distinct().CountAsync(ct);
            list.Add(new("🏆", L.T("Kayıtlı olduğun turnuvalar"), arena.ToString(), "/Arena/Takimlarim"));
            return list;
        }

        /// <summary>Kenar çubuğu: öne çıkanlar, yoksa canlı/yakında olanlarla tamamlanır (en fazla 3).</summary>
        public async Task<List<EventCard>> SidebarAsync(CancellationToken ct)
        {
            if (_cache.TryGetValue(SidebarCacheKey, out List<EventCard>? hit) && hit != null) return hit;
            var result = await BuildSidebarAsync(ct);
            _cache.Set(SidebarCacheKey, result, TimeSpan.FromSeconds(20));
            return result;
        }

        private async Task<List<EventCard>> BuildSidebarAsync(CancellationToken ct)
        {
            var list = new List<EventCard>(await FeaturedAsync(ct));
            var now = DateTime.UtcNow;
            if (list.Count < MaxFeatured)
            {
                var nw = await _watch.NextAsync(ct);
                if (nw != null && nw.StartsAt < now.AddDays(1))
                    await AddAsync(list, FeaturedKind.WatchParty, nw.Id, now, ct);
            }
            if (list.Count < MaxFeatured)
            {
                var nq = await _quiz.NextAsync(ct);
                if (nq != null && (nq.Value.State == QuizState.Live || nq.Value.Quiz.StartsAt < now.AddDays(1)))
                    await AddAsync(list, FeaturedKind.Quiz, nq.Value.Quiz.Id, now, ct);
            }
            if (list.Count < MaxFeatured)
            {
                var arena = await _db.ArenaTournaments.AsNoTracking()
                    .Where(t => t.Status == ArenaTournamentStatus.Running || t.Status == ArenaTournamentStatus.Registration)
                    .OrderByDescending(t => t.Status).ThenBy(t => t.StartsAt).Select(t => t.Id).Take(MaxFeatured).ToListAsync(ct);
                foreach (var id in arena)
                {
                    if (list.Count >= MaxFeatured) break;
                    await AddAsync(list, FeaturedKind.ArenaTournament, id, now, ct);
                }
            }
            return list.Take(MaxFeatured).ToList();
        }

        private async Task AddAsync(List<EventCard> list, FeaturedKind kind, int id, DateTime now, CancellationToken ct)
        {
            if (list.Any(c => c.Kind == kind && c.Url.Contains($"/{id}/"))) return;
            var c = await CardAsync(new FeaturedEvent { Kind = kind, RefId = id }, now, ct);
            if (c != null) { c.FeaturedId = null; list.Add(c); }
        }
    }
}
