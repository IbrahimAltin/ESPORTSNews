using ESPORTSNews.Data;
using ESPORTSNews.Models.Esports;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services.Reports
{
    public record ReportStreamer(int StreamId, string Name, string Channel, StreamPlatform Platform, string Url,
        string? Game, int PeakViewers, int AvgViewers, double Hours, long ViewerHours);

    public record ReportLanguage(string Code, string Name, int Streamers, int PeakViewers, long ViewerHours, double Hours);

    public record ReportGame(string Name, string? Slug, long ViewerHours, int PeakViewers, int Streamers);

    public class StreamReport
    {
        public string? Language { get; set; }
        public string LanguageName { get; set; } = L.Key("Tüm diller");
        public DateOnly From { get; set; }
        public DateOnly To { get; set; }
        public int Streamers { get; set; }
        public int PeakViewers { get; set; }
        public long ViewerHours { get; set; }
        public double Hours { get; set; }
        public List<ReportStreamer> Top { get; set; } = new();
        public List<ReportGame> Games { get; set; } = new();
        public List<ReportLanguage> Languages { get; set; } = new();
    }

    /// <summary>
    /// Haftalık yayıncı izlenme raporu (Faz 9). Twitch/Kick yayın ülkesi değil yayın dili verdiği için rapor
    /// dil bazındadır; kullanıcının ülkesi (konum ya da tarayıcı dili) Languages.ForCountry ile dile çevrilir.
    /// </summary>
    public class StreamReportService
    {
        private readonly AppDbContext _db;

        public StreamReportService(AppDbContext db) => _db = db;

        /// <summary>Sayfa için son 7 gün (bugün dahil, UTC): veri ilk günden görünür.</summary>
        public static (DateOnly From, DateOnly To) LastWeek(DateTime utcNow)
        {
            var to = DateOnly.FromDateTime(utcNow);
            return (to.AddDays(-6), to);
        }

        /// <summary>Haftalık konu için biten 7 tam gün (bugün hariç).</summary>
        public static (DateOnly From, DateOnly To) PreviousWeek(DateTime utcNow)
        {
            var to = DateOnly.FromDateTime(utcNow).AddDays(-1);
            return (to.AddDays(-6), to);
        }

        public async Task<StreamReport> BuildAsync(string? language, DateOnly from, DateOnly to, int top, CancellationToken ct)
        {
            language = Languages.Normalize(language);
            var q = _db.StreamDailyStats.AsNoTracking().Where(d => d.Day >= from && d.Day <= to);
            if (language != null) q = q.Where(d => d.Language == language);

            var perStream = await q.GroupBy(d => d.StreamId).Select(g => new
            {
                StreamId = g.Key,
                Peak = g.Max(d => d.PeakViewers),
                Sum = g.Sum(d => d.ViewerSum),
                Samples = g.Sum(d => d.Samples),
                Seconds = g.Sum(d => (long)d.LiveSeconds),
                GameId = g.Max(d => d.GameId)
            }).ToListAsync(ct);

            var report = new StreamReport
            {
                Language = language, LanguageName = language == null ? L.Key("Tüm diller") : Languages.Name(language),
                From = from, To = to, Streamers = perStream.Count,
                PeakViewers = perStream.Count == 0 ? 0 : perStream.Max(s => s.Peak),
                Hours = Math.Round(perStream.Sum(s => s.Seconds) / 3600.0, 1)
            };

            // İzleyici-saat: ortalama izleyici × yayın süresi
            long VH(long sum, int samples, long seconds) => samples == 0 ? 0 : (long)(sum / (double)samples * seconds / 3600.0);
            report.ViewerHours = perStream.Sum(s => VH(s.Sum, s.Samples, s.Seconds));

            var topIds = perStream.OrderByDescending(s => VH(s.Sum, s.Samples, s.Seconds)).ThenByDescending(s => s.Peak)
                .Take(top).ToList();
            var ids = topIds.Select(t => t.StreamId).ToList();
            var streams = await _db.Streams.AsNoTracking().Where(s => ids.Contains(s.Id))
                .Select(s => new { s.Id, s.DisplayName, s.Channel, s.Platform, s.Url }).ToDictionaryAsync(s => s.Id, ct);
            var games = await _db.Games.AsNoTracking().ToDictionaryAsync(g => g.Id, ct);

            report.Top = topIds.Where(t => streams.ContainsKey(t.StreamId)).Select(t =>
            {
                var s = streams[t.StreamId];
                return new ReportStreamer(t.StreamId, s.DisplayName ?? s.Channel, s.Channel, s.Platform, s.Url,
                    t.GameId != null && games.TryGetValue(t.GameId.Value, out var g) ? g.Name : null,
                    t.Peak, t.Samples == 0 ? 0 : (int)(t.Sum / t.Samples), Math.Round(t.Seconds / 3600.0, 1), VH(t.Sum, t.Samples, t.Seconds));
            }).ToList();

            report.Games = perStream.GroupBy(s => s.GameId).Select(g => new ReportGame(
                    g.Key != null && games.TryGetValue(g.Key.Value, out var game) ? game.Name : L.Key("Diğer"),
                    g.Key != null && games.TryGetValue(g.Key.Value, out var game2) ? game2.Slug : null,
                    g.Sum(s => VH(s.Sum, s.Samples, s.Seconds)), g.Max(s => s.Peak), g.Count()))
                .OrderByDescending(g => g.ViewerHours).ToList();

            if (language == null)
            {
                var byLang = await _db.StreamDailyStats.AsNoTracking().Where(d => d.Day >= from && d.Day <= to)
                    .GroupBy(d => new { d.Language, d.StreamId })
                    .Select(g => new { g.Key.Language, Peak = g.Max(d => d.PeakViewers), Sum = g.Sum(d => d.ViewerSum), Samples = g.Sum(d => d.Samples), Seconds = g.Sum(d => (long)d.LiveSeconds) })
                    .ToListAsync(ct);
                report.Languages = byLang.GroupBy(x => x.Language ?? "?").Select(g => new ReportLanguage(
                        g.Key, Languages.Name(g.Key), g.Count(), g.Max(x => x.Peak), g.Sum(x => VH(x.Sum, x.Samples, x.Seconds)),
                        Math.Round(g.Sum(x => x.Seconds) / 3600.0, 1)))
                    .OrderByDescending(l => l.ViewerHours).ToList();
            }
            return report;
        }

        /// <summary>Raporda verisi olan diller (seçim listesi için), izleyici-saate göre.</summary>
        public async Task<List<string>> AvailableLanguagesAsync(DateOnly from, DateOnly to, CancellationToken ct) =>
            await _db.StreamDailyStats.AsNoTracking().Where(d => d.Day >= from && d.Day <= to && d.Language != null)
                .GroupBy(d => d.Language!).OrderByDescending(g => g.Sum(d => d.ViewerSum)).Select(g => g.Key).ToListAsync(ct);
    }

    /// <summary>Dil kodları, Türkçe adları ve ülke → dil eşlemesi.</summary>
    public static class Languages
    {
        public static readonly IReadOnlyDictionary<string, string> Names = new Dictionary<string, string> 
        {
            ["tr"] = "Türkçe", ["en"] = "İngilizce", ["de"] = "Almanca", ["fr"] = "Fransızca", ["es"] = "İspanyolca",
            ["pt"] = "Portekizce", ["ru"] = "Rusça", ["uk"] = "Ukraynaca", ["pl"] = "Lehçe", ["it"] = "İtalyanca",
            ["nl"] = "Felemenkçe", ["sv"] = "İsveççe", ["da"] = "Danca", ["no"] = "Norveççe", ["fi"] = "Fince",
            ["cs"] = "Çekçe", ["hu"] = "Macarca", ["ro"] = "Rumence", ["bg"] = "Bulgarca", ["el"] = "Yunanca",
            ["ar"] = "Arapça", ["fa"] = "Farsça", ["he"] = "İbranice", ["ja"] = "Japonca", ["ko"] = "Korece",
            ["zh"] = "Çince", ["th"] = "Tayca", ["vi"] = "Vietnamca", ["id"] = "Endonezce", ["ms"] = "Malayca",
            ["tl"] = "Tagalogca", ["hi"] = "Hintçe", ["az"] = "Azerice", ["kk"] = "Kazakça", ["sr"] = "Sırpça",
            ["hr"] = "Hırvatça", ["sk"] = "Slovakça", ["lt"] = "Litvanca", ["lv"] = "Letonca", ["et"] = "Estonca"
        };

        /// <summary>ISO ülke kodu → yayın dili. Listede olmayan ülkeler için tarayıcı dili kullanılır.</summary>
        private static readonly Dictionary<string, string> CountryLanguage = new(StringComparer.OrdinalIgnoreCase)
        {
            ["TR"] = "tr", ["CY"] = "tr", ["AZ"] = "az", ["DE"] = "de", ["AT"] = "de", ["CH"] = "de", ["FR"] = "fr", ["BE"] = "fr",
            ["ES"] = "es", ["MX"] = "es", ["AR"] = "es", ["CL"] = "es", ["CO"] = "es", ["PE"] = "es", ["BR"] = "pt", ["PT"] = "pt",
            ["RU"] = "ru", ["BY"] = "ru", ["KZ"] = "ru", ["UA"] = "uk", ["PL"] = "pl", ["IT"] = "it", ["NL"] = "nl",
            ["SE"] = "sv", ["DK"] = "da", ["NO"] = "no", ["FI"] = "fi", ["CZ"] = "cs", ["SK"] = "sk", ["HU"] = "hu",
            ["RO"] = "ro", ["BG"] = "bg", ["GR"] = "el", ["SA"] = "ar", ["AE"] = "ar", ["EG"] = "ar", ["IR"] = "fa",
            ["IL"] = "he", ["JP"] = "ja", ["KR"] = "ko", ["CN"] = "zh", ["TW"] = "zh", ["TH"] = "th", ["VN"] = "vi",
            ["ID"] = "id", ["MY"] = "ms", ["PH"] = "tl", ["IN"] = "hi", ["RS"] = "sr", ["HR"] = "hr",
            ["US"] = "en", ["GB"] = "en", ["CA"] = "en", ["AU"] = "en", ["IE"] = "en", ["NZ"] = "en"
        };

        public static string Name(string code) => Names.TryGetValue(code, out var n) ? n : code.ToUpperInvariant();

        public static string? ForCountry(string? country) =>
            country != null && CountryLanguage.TryGetValue(country, out var l) ? l : null;

        /// <summary>"tr-TR", "TR", " tr " → "tr". Geçersizse null.</summary>
        public static string? Normalize(string? code)
        {
            if (string.IsNullOrWhiteSpace(code)) return null;
            var c = code.Trim().ToLowerInvariant();
            var dash = c.IndexOfAny(new[] { '-', '_' });
            if (dash > 0) c = c[..dash];
            return c.Length is >= 2 and <= 3 && c.All(char.IsAsciiLetterLower) ? c : null;
        }
    }
}
