using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using ESPORTSNews.Data;
using ESPORTSNews.Models;
using ESPORTSNews.Models.Community;
using ESPORTSNews.Models.Esports;
using ESPORTSNews.Models.Pickem;
using ESPORTSNews.Services.Arena;
using ESPORTSNews.Services.I18n;
using ESPORTSNews.Services.Live;
using ESPORTSNews.Services.Pickem;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace ESPORTSNews.Services.Community
{
    public enum QuizState { Draft, Upcoming, Live, Done, Cancelled }

    /// <summary>Yönetim formu (saat TSİ olarak girilir).</summary>
    public class QuizForm
    {
        public string? Title { get; set; }
        public string? Description { get; set; }
        public int? GameId { get; set; }
        public DateTime StartsAtLocal { get; set; }
        public int QuestionSeconds { get; set; } = 20;
        public int FirstPoints { get; set; } = 100;
        public int SecondPoints { get; set; } = 50;
        public int ThirdPoints { get; set; } = 25;
        public int ParticipationPoints { get; set; } = 5;
    }

    public class QuizQuestionForm
    {
        public string? Text { get; set; }
        public string? Option1 { get; set; }
        public string? Option2 { get; set; }
        public string? Option3 { get; set; }
        public string? Option4 { get; set; }
        public int Correct { get; set; } = 1;
        public string? Explanation { get; set; }
    }

    public record QuizBoardRow(int UserId, string Username, int Score, int Correct, int Answered, int ElapsedMs);

    /// <summary>
    /// Quiz geceleri (Faz 11a-4). Akış saatten hesaplanır: i. soru (0'dan) Başlangıç + i × (süre + gösterim) anında açılır,
    /// süre dolunca kapanır, ardından doğru cevap ve dağılım gösterilir. Cevaplar sunucu saatine göre kabul edilir;
    /// sıralama yalnızca kapanmış sorulardan hesaplanır, böylece açık sorunun doğru cevabı sıralamadan sızmaz.
    /// </summary>
    public class QuizService
    {
        /// <summary>Soru kapandıktan sonra doğru cevabın gösterildiği süre (saniye).</summary>
        public const int RevealSeconds = 8;
        /// <summary>Ağ gecikmesi için süre dolduktan sonra kabul edilen pay; doğru cevap bu pay bitince açıklanır.</summary>
        public static readonly TimeSpan Grace = TimeSpan.FromMilliseconds(1500);
        public const int MinQuestions = 3, MaxQuestions = 40;

        private static readonly ConcurrentDictionary<int, DateTime> LastPing = new();

        private readonly AppDbContext _db;
        private readonly PickemService _pickem;
        private readonly LiveNotifier _notifier;
        private readonly AutoPostService _autoPosts;
        private readonly IMemoryCache _cache;
        private readonly ILogger<QuizService> _logger;

        public QuizService(AppDbContext db, PickemService pickem, LiveNotifier notifier, AutoPostService autoPosts,
            IMemoryCache cache, ILogger<QuizService> logger)
        {
            _db = db;
            _pickem = pickem;
            _notifier = notifier;
            _autoPosts = autoPosts;
            _cache = cache;
            _logger = logger;
        }

        // ---------- Zaman ----------

        public static TimeSpan Slot(QuizNight q) => TimeSpan.FromSeconds(q.QuestionSeconds + RevealSeconds);
        public static DateTime OpensAt(QuizNight q, int index) => q.StartsAt + Slot(q) * index;
        public static DateTime ClosesAt(QuizNight q, int index) => OpensAt(q, index).AddSeconds(q.QuestionSeconds);
        public static DateTime EndsAt(QuizNight q, int count) => q.StartsAt + Slot(q) * count;

        public static QuizState StateOf(QuizNight q, int count, DateTime now)
        {
            if (q.CancelledAt != null) return QuizState.Cancelled;
            if (!q.IsPublished) return QuizState.Draft;
            if (now < q.StartsAt) return QuizState.Upcoming;
            return now < EndsAt(q, count) ? QuizState.Live : QuizState.Done;
        }

        /// <summary>Şu anki soru (0'dan) ve soru açık mı; canlı değilse (-1, false).</summary>
        public static (int Index, bool Open) PhaseOf(QuizNight q, int count, DateTime now)
        {
            if (StateOf(q, count, now) != QuizState.Live) return (-1, false);
            var i = (int)Math.Floor((now - q.StartsAt) / Slot(q));
            i = Math.Clamp(i, 0, count - 1);
            return (i, now < ClosesAt(q, i));
        }

        /// <summary>Kesin olarak kapanmış (pay da bitmiş) soru sayısı.</summary>
        public static int ClosedCount(QuizNight q, int count, DateTime now)
        {
            if (!q.IsPublished || now < q.StartsAt) return 0;
            var n = 0;
            while (n < count && now >= ClosesAt(q, n) + Grace) n++;
            return n;
        }

        public static string StateName(QuizState s) => s switch
        {
            QuizState.Draft => L.T("Taslak"),
            QuizState.Upcoming => L.T("Yakında"),
            QuizState.Live => L.T("Canlı"),
            QuizState.Done => L.T("Bitti"),
            _ => L.T("İptal edildi")
        };

        public static string Url(QuizNight q) => $"/Quiz/{q.Id}/{ESPORTSNews.Services.Esports.Slug.From(q.Title)}";

        public static int ScoreFor(bool correct, int elapsedMs, int seconds)
        {
            if (!correct) return 0;
            var total = seconds * 1000.0;
            return 500 + (int)Math.Round(500.0 * Math.Clamp((total - elapsedMs) / total, 0, 1));
        }

        // ---------- Sorgular ----------

        public Task<QuizNight?> LoadAsync(int id, CancellationToken ct) =>
            _db.QuizNights.Include(q => q.Game).Include(q => q.Questions.OrderBy(x => x.Order))
                .FirstOrDefaultAsync(q => q.Id == id, ct);

        /// <summary>Üyelere görünen quizler: canlı, yaklaşan ve son bitenler.</summary>
        public async Task<List<(QuizNight Quiz, int Count, QuizState State)>> ListAsync(bool includeDrafts, int pastTake, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var q = _db.QuizNights.AsNoTracking().Include(x => x.Game).AsQueryable();
            if (!includeDrafts) q = q.Where(x => x.IsPublished);
            var list = await q.OrderByDescending(x => x.StartsAt).Take(includeDrafts ? 200 : 80)
                .Select(x => new { Quiz = x, Count = x.Questions.Count }).ToListAsync(ct);
            var rows = list.Select(x => (x.Quiz, x.Count, StateOf(x.Quiz, x.Count, now))).ToList();
            if (includeDrafts) return rows;
            var upcoming = rows.Where(r => r.Item3 is QuizState.Live or QuizState.Upcoming).OrderBy(r => r.Quiz.StartsAt);
            var past = rows.Where(r => r.Item3 == QuizState.Done).OrderByDescending(r => r.Quiz.StartsAt).Take(pastTake);
            return upcoming.Concat(past).ToList();
        }

        /// <summary>Ana sayfa: canlı ya da 3 gün içinde başlayacak ilk quiz.</summary>
        public async Task<(QuizNight Quiz, int Count, QuizState State)?> NextAsync(CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var soon = now.AddDays(3);
            var list = await _db.QuizNights.AsNoTracking().Include(x => x.Game)
                .Where(x => x.IsPublished && x.CancelledAt == null && x.StartsAt < soon && x.StartsAt > now.AddHours(-3))
                .OrderBy(x => x.StartsAt).Select(x => new { Quiz = x, Count = x.Questions.Count }).ToListAsync(ct);
            foreach (var x in list)
            {
                var s = StateOf(x.Quiz, x.Count, now);
                if (s is QuizState.Live or QuizState.Upcoming) return (x.Quiz, x.Count, s);
            }
            return null;
        }

        public async Task<string?> WinnerNameAsync(int quizId, CancellationToken ct) =>
            await _db.QuizResults.Where(r => r.QuizNightId == quizId && r.Rank == 1).Select(r => r.User.Username).FirstOrDefaultAsync(ct);

        /// <summary>Sıralama: yalnızca ilk <paramref name="closed"/> sorudan (sırayla). Kısa süre önbellekte tutulur.</summary>
        public async Task<List<QuizBoardRow>> BoardAsync(QuizNight quiz, int closed, CancellationToken ct)
        {
            if (closed <= 0) return new();
            var key = $"quiz-board:{quiz.Id}:{closed}";
            if (_cache.TryGetValue(key, out List<QuizBoardRow>? hit) && hit != null) return hit;
            var ids = quiz.Questions.OrderBy(x => x.Order).Take(closed).Select(x => x.Id).ToList();
            var rows = await _db.QuizAnswers.AsNoTracking().Where(a => a.QuizNightId == quiz.Id && ids.Contains(a.QuestionId))
                .GroupBy(a => new { a.UserId, a.User.Username })
                .Select(g => new
                {
                    g.Key.UserId, g.Key.Username, Score = g.Sum(a => a.Score), Correct = g.Count(a => a.IsCorrect), Answered = g.Count(),
                    Elapsed = g.Where(a => a.IsCorrect).Sum(a => (int?)a.ElapsedMs) ?? 0
                }).ToListAsync(ct);
            var board = rows.Select(r => new QuizBoardRow(r.UserId, r.Username, r.Score, r.Correct, r.Answered, r.Elapsed))
                .OrderByDescending(r => r.Score).ThenByDescending(r => r.Correct).ThenBy(r => r.ElapsedMs).ThenBy(r => r.UserId).ToList();
            _cache.Set(key, board, TimeSpan.FromMinutes(2));
            return board;
        }

        public async Task<int[]> DistributionAsync(QuizQuestion question, CancellationToken ct)
        {
            var key = $"quiz-dist:{question.Id}";
            if (_cache.TryGetValue(key, out int[]? hit) && hit != null) return hit;
            var counts = await _db.QuizAnswers.AsNoTracking().Where(a => a.QuestionId == question.Id)
                .GroupBy(a => a.Choice).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
            var dist = new int[question.Options().Count];
            foreach (var c in counts) if (c.Key >= 1 && c.Key <= dist.Length) dist[c.Key - 1] = c.N;
            _cache.Set(key, dist, TimeSpan.FromMinutes(2));
            return dist;
        }

        public Task<int> AnsweredCountAsync(int questionId, CancellationToken ct) =>
            _db.QuizAnswers.CountAsync(a => a.QuestionId == questionId, ct);

        public Task<bool> HasReminderAsync(int quizId, int userId, CancellationToken ct) =>
            _db.QuizReminders.AnyAsync(r => r.QuizNightId == quizId && r.UserId == userId, ct);

        public Task<int> ReminderCountAsync(int quizId, CancellationToken ct) =>
            _db.QuizReminders.CountAsync(r => r.QuizNightId == quizId, ct);

        /// <summary>Canlı sayfanın istediği durum. Açık sorunun doğru cevabı ve kapanmamış soruların puanı gönderilmez.</summary>
        public async Task<object> StateAsync(QuizNight quiz, int? userId, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var qs = quiz.Questions.OrderBy(x => x.Order).ToList();
            var n = qs.Count;
            var state = StateOf(quiz, n, now);
            var (index, open) = PhaseOf(quiz, n, now);
            var closed = state == QuizState.Done ? n : ClosedCount(quiz, n, now);
            var board = await BoardAsync(quiz, closed, ct);

            object? question = null, reveal = null, mine = null;
            if (state == QuizState.Live && index >= 0)
            {
                var q = qs[index];
                question = new
                {
                    id = q.Id, no = index + 1, text = q.Text, options = q.Options(),
                    opensAt = OpensAt(quiz, index), closesAt = ClosesAt(quiz, index), nextAt = OpensAt(quiz, index + 1),
                    answered = await AnsweredCountAsync(q.Id, ct)
                };
                QuizAnswer? my = userId == null ? null
                    : await _db.QuizAnswers.AsNoTracking().FirstOrDefaultAsync(a => a.QuestionId == q.Id && a.UserId == userId, ct);
                // Doğru cevap ancak soru kesin kapanınca (pay dahil) açıklanır.
                if (index < closed)
                {
                    reveal = new { correct = q.Correct, explanation = q.Explanation, dist = await DistributionAsync(q, ct) };
                    mine = my == null ? null : new { choice = my.Choice, correct = my.IsCorrect, score = my.Score };
                }
                else mine = my == null ? null : new { choice = my.Choice };
            }

            object? me = null;
            if (userId != null)
            {
                var i = board.FindIndex(r => r.UserId == userId);
                if (i >= 0) me = new { rank = i + 1, score = board[i].Score, correct = board[i].Correct, answered = board[i].Answered };
            }

            return new
            {
                now, state = state.ToString().ToLowerInvariant(), startsAt = quiz.StartsAt, endsAt = EndsAt(quiz, n),
                total = n, seconds = quiz.QuestionSeconds, revealSeconds = RevealSeconds, closed, open,
                question, reveal, mine, me, guest = userId == null, players = board.Count,
                board = board.Take(10).Select((r, i) => new { rank = i + 1, user = r.Username, score = r.Score, correct = r.Correct, isMe = r.UserId == userId })
            };
        }

        // ---------- Katılım ----------

        private async Task<string?> CanTakePartAsync(int userId, CancellationToken ct)
        {
            var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (user == null) return L.T("Giriş yapmalısın.");
            if (user.PickemBanned) return L.T("Hesabın puanlı etkinliklerden çıkarıldı. Bir hata olduğunu düşünüyorsan İletişim sayfasından yaz.");
            return _pickem.NewAccountBlock(user);
        }

        /// <summary>Cevap: yalnızca açık soruya, bir kez. Dönen: hata ya da null.</summary>
        public async Task<string?> AnswerAsync(int quizId, int questionId, int choice, int userId, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var quiz = await LoadAsync(quizId, ct);
            if (quiz == null) return L.T("Quiz bulunamadı.");
            var qs = quiz.Questions.OrderBy(x => x.Order).ToList();
            if (StateOf(quiz, qs.Count, now) != QuizState.Live) return L.T("Quiz şu an canlı değil.");
            var err = await CanTakePartAsync(userId, ct);
            if (err != null) return err;
            var index = qs.FindIndex(x => x.Id == questionId);
            if (index < 0) return L.T("Soru bulunamadı.");
            var opens = OpensAt(quiz, index);
            if (now < opens) return L.T("Bu soru henüz açılmadı.");
            if (now > ClosesAt(quiz, index) + Grace) return L.T("Süre doldu.");
            var q = qs[index];
            if (choice < 1 || choice > q.Options().Count) return L.T("Geçersiz seçenek.");
            var elapsed = (int)Math.Min((now - opens).TotalMilliseconds, quiz.QuestionSeconds * 1000);
            var correct = choice == q.Correct;
            _db.QuizAnswers.Add(new QuizAnswer
            {
                QuizNightId = quiz.Id, QuestionId = q.Id, UserId = userId, Choice = choice, IsCorrect = correct,
                Score = ScoreFor(correct, elapsed, quiz.QuestionSeconds), ElapsedMs = elapsed, AnsweredAt = now
            });
            try { await _db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { return L.T("Bu soruyu zaten cevapladın."); }

            // Açık sayfalara "cevap sayısı değişti" haberi; saniyede en fazla bir kez.
            var last = LastPing.GetOrAdd(quiz.Id, DateTime.MinValue);
            if (now - last > TimeSpan.FromSeconds(1) && LastPing.TryUpdate(quiz.Id, now, last))
            {
                var answered = await AnsweredCountAsync(q.Id, ct);
                await _notifier.QuizChangedAsync(quiz.Id, new { q = q.Id, answered }, ct);
            }
            return null;
        }

        public async Task<(string? Error, bool On)> ToggleReminderAsync(int quizId, int userId, CancellationToken ct)
        {
            var quiz = await _db.QuizNights.AsNoTracking().FirstOrDefaultAsync(q => q.Id == quizId && q.IsPublished && q.CancelledAt == null, ct);
            if (quiz == null) return (L.T("Quiz bulunamadı."), false);
            if (quiz.StartsAt <= DateTime.UtcNow) return (L.T("Quiz başladı; hatırlatma gerekmez."), false);
            var mine = await _db.QuizReminders.FirstOrDefaultAsync(r => r.QuizNightId == quizId && r.UserId == userId, ct);
            if (mine != null) _db.QuizReminders.Remove(mine);
            else _db.QuizReminders.Add(new QuizReminder { QuizNightId = quizId, UserId = userId });
            try { await _db.SaveChangesAsync(ct); } catch (DbUpdateException) { }
            return (null, mine == null);
        }

        // ---------- Yönetim ----------

        public static QuizForm FormOf(QuizNight q) => new()
        {
            Title = q.Title, Description = q.Description, GameId = q.GameId,
            StartsAtLocal = TimeZoneInfo.ConvertTimeFromUtc(q.StartsAt, TournamentService.Tz),
            QuestionSeconds = q.QuestionSeconds, FirstPoints = q.FirstPoints, SecondPoints = q.SecondPoints,
            ThirdPoints = q.ThirdPoints, ParticipationPoints = q.ParticipationPoints
        };

        /// <summary>Başlamış (ya da iptal edilmiş) quizin soruları ve saati değiştirilemez.</summary>
        public static bool Locked(QuizNight q) => q.CancelledAt != null || (q.IsPublished && q.StartsAt <= DateTime.UtcNow.AddSeconds(15));

        public async Task<(string? Error, QuizNight? Quiz)> SaveAsync(int? id, QuizForm f, int userId, CancellationToken ct)
        {
            var title = (f.Title ?? "").Trim();
            if (title.Length < 4 || title.Length > 100) return ("Başlık 4-100 karakter olmalı.", null);
            var desc = string.IsNullOrWhiteSpace(f.Description) ? null : f.Description.Trim();
            if (desc?.Length > 1000) return ("Açıklama en fazla 1000 karakter.", null);
            if (f.QuestionSeconds < 10 || f.QuestionSeconds > 60) return ("Soru süresi 10-60 saniye olmalı.", null);
            int[] pts = { f.FirstPoints, f.SecondPoints, f.ThirdPoints, f.ParticipationPoints };
            if (pts.Any(p => p < 0 || p > 500)) return ("Puanlar 0-500 arasında olmalı.", null);
            if (f.GameId != null && !await _db.Games.AnyAsync(g => g.Id == f.GameId, ct)) f.GameId = null;
            var starts = TournamentService.ToUtc(f.StartsAtLocal);

            QuizNight quiz;
            if (id == null)
            {
                quiz = new QuizNight { CreatedById = userId };
                _db.QuizNights.Add(quiz);
            }
            else
            {
                quiz = await _db.QuizNights.FirstOrDefaultAsync(q => q.Id == id, ct) ?? throw new KeyNotFoundException();
                if (Locked(quiz) && (starts != quiz.StartsAt || f.QuestionSeconds != quiz.QuestionSeconds))
                    return ("Başlamış quizin saati ve soru süresi değiştirilemez.", quiz);
            }
            if (!Locked(quiz) && starts != quiz.StartsAt && quiz.IsPublished && starts < DateTime.UtcNow.AddMinutes(1))
                return ("Yayındaki quizin başlangıcı en az 1 dakika sonrası olmalı.", quiz);
            quiz.Title = title;
            quiz.Description = desc;
            quiz.GameId = f.GameId;
            quiz.StartsAt = starts;
            quiz.QuestionSeconds = f.QuestionSeconds;
            if (quiz.SettledAt == null)
            {
                quiz.FirstPoints = f.FirstPoints; quiz.SecondPoints = f.SecondPoints;
                quiz.ThirdPoints = f.ThirdPoints; quiz.ParticipationPoints = f.ParticipationPoints;
            }
            await _db.SaveChangesAsync(ct);
            if (id != null) await _notifier.QuizChangedAsync(quiz.Id, new { reload = true }, ct);
            return (null, quiz);
        }

        private static string? Clean(string? s, int max)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            s = string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            return s.Length > max ? null : s;
        }

        private static string? Validate(QuizQuestionForm f, out QuizQuestion q)
        {
            q = new QuizQuestion();
            var text = Clean(f.Text, 300);
            if (text == null || text.Length < 5) return "Soru 5-300 karakter olmalı.";
            var opts = new[] { f.Option1, f.Option2, f.Option3, f.Option4 }.Select(o => string.IsNullOrWhiteSpace(o) ? null : o.Trim()).ToArray();
            if (opts.Any(o => o?.Length > 120)) return "Seçenekler en fazla 120 karakter.";
            // Boşlukları sona topla: 1-2 dolu, 3-4 isteğe bağlı.
            var filled = opts.Where(o => o != null).ToList();
            if (filled.Count < 2) return "En az iki seçenek gerekli.";
            if (filled.Distinct(StringComparer.OrdinalIgnoreCase).Count() != filled.Count) return "Seçenekler birbirinden farklı olmalı.";
            var correctText = f.Correct >= 1 && f.Correct <= 4 ? opts[f.Correct - 1] : null;
            if (correctText == null) return "Doğru seçenek dolu bir seçenek olmalı.";
            q.Text = text;
            q.Option1 = filled[0]; q.Option2 = filled[1];
            q.Option3 = filled.Count > 2 ? filled[2] : null; q.Option4 = filled.Count > 3 ? filled[3] : null;
            q.Correct = filled.IndexOf(correctText) + 1;
            q.Explanation = Clean(f.Explanation, 300);
            return null;
        }

        public async Task<string?> AddQuestionAsync(int quizId, QuizQuestionForm f, CancellationToken ct)
        {
            var quiz = await LoadAsync(quizId, ct);
            if (quiz == null) return "Quiz bulunamadı.";
            if (Locked(quiz)) return "Başlamış quize soru eklenemez.";
            if (quiz.Questions.Count >= MaxQuestions) return $"En fazla {MaxQuestions} soru.";
            var err = Validate(f, out var q);
            if (err != null) return err;
            q.QuizNightId = quiz.Id;
            q.Order = quiz.Questions.Count == 0 ? 1 : quiz.Questions.Max(x => x.Order) + 1;
            _db.QuizQuestions.Add(q);
            await _db.SaveChangesAsync(ct);
            return null;
        }

        /// <summary>
        /// Toplu ekleme. Her satır: Soru | Seçenek 1 | Seçenek 2 | [Seçenek 3] | [Seçenek 4] | doğru seçenek numarası.
        /// Dönen: eklenen sayı ve hatalı satırlar.
        /// </summary>
        public async Task<(int Added, List<string> Errors)> BulkAddAsync(int quizId, string? text, CancellationToken ct)
        {
            var errors = new List<string>();
            var added = 0;
            var lines = (text ?? "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
            var no = 0;
            foreach (var line in lines)
            {
                no++;
                var parts = line.Split('|').Select(p => p.Trim()).ToList();
                if (parts.Count < 4 || parts.Count > 6 || !int.TryParse(parts[^1], out var correct))
                {
                    errors.Add($"{no}. satır: biçim \"Soru | Seçenek 1 | Seçenek 2 | ... | doğru numara\" olmalı.");
                    continue;
                }
                var opts = parts.Skip(1).Take(parts.Count - 2).ToList();
                var f = new QuizQuestionForm
                {
                    Text = parts[0], Option1 = opts.ElementAtOrDefault(0), Option2 = opts.ElementAtOrDefault(1),
                    Option3 = opts.ElementAtOrDefault(2), Option4 = opts.ElementAtOrDefault(3), Correct = correct
                };
                var err = await AddQuestionAsync(quizId, f, ct);
                if (err != null) { errors.Add($"{no}. satır: {err}"); if (err.StartsWith("En fazla") || err.StartsWith("Başlamış")) break; }
                else added++;
            }
            return (added, errors);
        }

        public async Task<string?> UpdateQuestionAsync(int quizId, int questionId, QuizQuestionForm f, CancellationToken ct)
        {
            var quiz = await LoadAsync(quizId, ct);
            var q = quiz?.Questions.FirstOrDefault(x => x.Id == questionId);
            if (quiz == null || q == null) return "Soru bulunamadı.";
            if (Locked(quiz)) return "Başlamış quizin soruları değiştirilemez.";
            var err = Validate(f, out var v);
            if (err != null) return err;
            q.Text = v.Text; q.Option1 = v.Option1; q.Option2 = v.Option2; q.Option3 = v.Option3; q.Option4 = v.Option4;
            q.Correct = v.Correct; q.Explanation = v.Explanation;
            await _db.SaveChangesAsync(ct);
            return null;
        }

        public async Task<string?> DeleteQuestionAsync(int quizId, int questionId, CancellationToken ct)
        {
            var quiz = await LoadAsync(quizId, ct);
            var q = quiz?.Questions.FirstOrDefault(x => x.Id == questionId);
            if (quiz == null || q == null) return "Soru bulunamadı.";
            if (Locked(quiz)) return "Başlamış quizin soruları silinemez.";
            _db.QuizQuestions.Remove(q);
            var order = 1;
            foreach (var x in quiz.Questions.Where(x => x.Id != questionId).OrderBy(x => x.Order)) x.Order = order++;
            await _db.SaveChangesAsync(ct);
            return null;
        }

        public async Task<string?> MoveQuestionAsync(int quizId, int questionId, int delta, CancellationToken ct)
        {
            var quiz = await LoadAsync(quizId, ct);
            if (quiz == null) return "Quiz bulunamadı.";
            if (Locked(quiz)) return "Başlamış quizin soru sırası değiştirilemez.";
            var list = quiz.Questions.OrderBy(x => x.Order).ToList();
            var i = list.FindIndex(x => x.Id == questionId);
            var j = i + Math.Sign(delta);
            if (i < 0 || j < 0 || j >= list.Count) return null;
            (list[i], list[j]) = (list[j], list[i]);
            for (var k = 0; k < list.Count; k++) list[k].Order = k + 1;
            await _db.SaveChangesAsync(ct);
            return null;
        }

        public async Task<string?> PublishAsync(int quizId, bool publish, CancellationToken ct)
        {
            var quiz = await LoadAsync(quizId, ct);
            if (quiz == null) return "Quiz bulunamadı.";
            if (quiz.CancelledAt != null) return "İptal edilen quiz yayınlanamaz.";
            if (publish)
            {
                if (quiz.Questions.Count < MinQuestions) return $"Yayınlamak için en az {MinQuestions} soru gerekli.";
                if (quiz.StartsAt < DateTime.UtcNow.AddMinutes(1)) return "Başlangıç en az 1 dakika sonrası olmalı.";
            }
            else if (Locked(quiz)) return "Başlamış quiz yayından kaldırılamaz; gerekirse iptal et.";
            quiz.IsPublished = publish;
            await _db.SaveChangesAsync(ct);
            await _notifier.QuizChangedAsync(quiz.Id, new { reload = true }, ct);
            return null;
        }

        /// <summary>Deneme ya da erken başlatma: quizi 1 dakika sonra başlayacak şekilde ayarlar ve yayınlar.</summary>
        public async Task<string?> StartSoonAsync(int quizId, CancellationToken ct)
        {
            var quiz = await LoadAsync(quizId, ct);
            if (quiz == null) return "Quiz bulunamadı.";
            if (Locked(quiz)) return "Quiz zaten başladı ya da iptal edildi.";
            if (quiz.Questions.Count < MinQuestions) return $"En az {MinQuestions} soru gerekli.";
            var t = DateTime.UtcNow.AddSeconds(60);
            quiz.StartsAt = new DateTime(t.Year, t.Month, t.Day, t.Hour, t.Minute, t.Second, DateTimeKind.Utc);
            quiz.IsPublished = true;
            await _db.SaveChangesAsync(ct);
            await _notifier.QuizChangedAsync(quiz.Id, new { reload = true }, ct);
            return null;
        }

        public async Task<string?> CancelAsync(int quizId, CancellationToken ct)
        {
            var quiz = await _db.QuizNights.FirstOrDefaultAsync(q => q.Id == quizId, ct);
            if (quiz == null) return "Quiz bulunamadı.";
            if (quiz.SettledAt != null) return "Sonuçlanmış quiz iptal edilemez.";
            if (quiz.CancelledAt != null) return null;
            quiz.CancelledAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            await _notifier.QuizChangedAsync(quiz.Id, new { reload = true }, ct);
            return null;
        }

        public async Task<string?> DeleteAsync(int quizId, CancellationToken ct)
        {
            var quiz = await _db.QuizNights.FirstOrDefaultAsync(q => q.Id == quizId, ct);
            if (quiz == null) return "Quiz bulunamadı.";
            if (await _db.QuizAnswers.AnyAsync(a => a.QuizNightId == quizId, ct)) return "Cevaplanmış quiz silinemez; iptal edebilirsin.";
            _db.QuizReminders.RemoveRange(_db.QuizReminders.Where(r => r.QuizNightId == quizId));
            _db.QuizNights.Remove(quiz);
            await _db.SaveChangesAsync(ct);
            return null;
        }

        // ---------- Arka plan: hatırlatma ve sonuçlandırma ----------

        public async Task ProcessAsync(CancellationToken ct)
        {
            var now = DateTime.UtcNow;

            // 10 dakika kala hatırlatma (kurulmuş ve henüz gönderilmemiş olanlara; quiz başlamadıysa).
            var due = await _db.QuizReminders.Where(r => r.NotifiedAt == null)
                .Join(_db.QuizNights.Where(q => q.IsPublished && q.CancelledAt == null && q.StartsAt > now && q.StartsAt <= now.AddMinutes(10)),
                    r => r.QuizNightId, q => q.Id, (r, q) => new { Reminder = r, Quiz = q })
                .Join(_db.Users, x => x.Reminder.UserId, u => u.Id, (x, u) => new { x.Reminder, x.Quiz, u.PreferredLanguage })
                .Take(200).ToListAsync(ct);
            foreach (var x in due)
            {
                x.Reminder.NotifiedAt = now;
                await _db.SaveChangesAsync(ct);
                var mins = Math.Max(1, (int)Math.Ceiling((x.Quiz.StartsAt - now).TotalMinutes));
                await NotifyAsync(x.Reminder.UserId, NotificationType.PickemReminder,
                    L.For(x.PreferredLanguage, "Quiz gecesi {0} dakika sonra başlıyor: {1}", mins, x.Quiz.Title), Url(x.Quiz), ct);
            }

            // Biten quizler.
            var candidates = await _db.QuizNights.Include(q => q.Questions)
                .Where(q => q.IsPublished && q.CancelledAt == null && q.SettledAt == null && q.StartsAt < now)
                .Take(10).ToListAsync(ct);
            foreach (var quiz in candidates.Where(q => now >= EndsAt(q, q.Questions.Count) + Grace))
            {
                try { await SettleAsync(quiz, ct); }
                catch (Exception ex) { _logger.LogWarning(ex, "Quiz {Id} sonuçlandırılamadı.", quiz.Id); }
            }
        }

        private async Task SettleAsync(QuizNight quiz, CancellationToken ct)
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            await _db.Entry(quiz).ReloadAsync(ct);
            if (quiz.SettledAt != null) return;
            var n = quiz.Questions.Count;
            // Önbellekte eski bir sonuç kalmasın diye tam listeyi yeniden hesapla.
            _cache.Remove($"quiz-board:{quiz.Id}:{n}");
            var board = await BoardAsync(quiz, n, ct);
            var users = await _db.Users.Where(u => board.Select(b => b.UserId).Contains(u.Id)).ToDictionaryAsync(u => u.Id, ct);
            var top = new[] { quiz.FirstPoints, quiz.SecondPoints, quiz.ThirdPoints };
            var half = (n + 1) / 2;
            var results = new List<QuizResult>();
            for (var i = 0; i < board.Count; i++)
            {
                var b = board[i];
                var pts = (i < 3 && b.Score > 0 ? top[i] : 0) + (b.Answered >= half ? quiz.ParticipationPoints : 0);
                var user = users[b.UserId];
                if (user.PickemBanned) pts = 0;
                var r = new QuizResult
                {
                    QuizNightId = quiz.Id, UserId = b.UserId, Rank = i + 1, Score = b.Score, CorrectCount = b.Correct,
                    Answered = b.Answered, PointsAwarded = pts
                };
                results.Add(r);
                _db.QuizResults.Add(r);
                if (pts > 0)
                {
                    var note = $"Quiz gecesi {i + 1}.: {quiz.Title}";
                    _db.PointTransactions.Add(new PointTransaction
                    {
                        UserId = b.UserId, Amount = pts, Reason = PointReason.QuizNight, RefId = $"quiz:{quiz.Id}",
                        Note = note.Length > 200 ? note[..200] : note
                    });
                    user.LoyaltyPoints += pts;
                }
            }
            quiz.SettledAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            _logger.LogInformation("Quiz {Id} sonuçlandı: {Count} katılımcı.", quiz.Id, results.Count);

            if (results.Count > 0)
            {
                try { quiz.PostId = await PostAsync(quiz, results, board, ct); await _db.SaveChangesAsync(ct); }
                catch (Exception ex) { _logger.LogWarning(ex, "Quiz sonuç konusu açılamadı."); }
            }
            foreach (var r in results)
            {
                var lang = users[r.UserId].PreferredLanguage;
                var title = r.PointsAwarded > 0
                    ? L.For(lang, "Quiz gecesi bitti: {0}. oldun, {1} puan ({2}) +{3} sadakat puanı", r.Rank, r.Score, quiz.Title, r.PointsAwarded)
                    : L.For(lang, "Quiz gecesi bitti: {0}. oldun, {1} puan ({2})", r.Rank, r.Score, quiz.Title);
                await NotifyAsync(r.UserId, NotificationType.PickemResult, title, Url(quiz), ct);
            }
            await _notifier.QuizChangedAsync(quiz.Id, new { reload = true }, ct);
        }

        private async Task NotifyAsync(int userId, NotificationType type, string title, string url, CancellationToken ct)
        {
            var n = new Notification { UserId = userId, Type = type, Title = title.Length > 200 ? title[..200] : title, Url = url };
            _db.Notifications.Add(n);
            await _db.SaveChangesAsync(ct);
            try
            {
                var unread = await _db.Notifications.CountAsync(x => x.UserId == userId && x.ReadAt == null, ct);
                await _notifier.NotifyUserAsync(userId, new { n.Id, n.Title, n.Body, n.Url, type = n.Type.ToString(), unread }, ct);
            }
            catch (Exception ex) { _logger.LogDebug(ex, "Quiz bildirimi gönderilemedi."); }
        }

        private async Task<int?> PostAsync(QuizNight quiz, List<QuizResult> results, List<QuizBoardRow> board, CancellationToken ct)
        {
            var community = await _db.Communities.AsNoTracking().FirstOrDefaultAsync(c => c.Slug == "genel", ct);
            if (community == null) return null;
            var system = await _autoPosts.SystemUserAsync(ct);
            var medals = new[] { "🥇", "🥈", "🥉" };
            var lines = results.Take(3).Select((r, i) =>
                $"{medals[i]} **{Plain(board[i].Username)}**: {r.Score} puan, {r.CorrectCount}/{quiz.Questions.Count} doğru · +{r.PointsAwarded} sadakat puanı");
            var body = $"**{Plain(quiz.Title)}** quiz gecesi bitti. {results.Count} kişi yarıştı, tebrikler!\n\n" + string.Join("\n", lines) +
                       $"\n\nSoruları, doğru cevapları ve tam sıralamayı gör: [{Plain(quiz.Title)}]({Url(quiz)})";
            var title = $"Quiz gecesi sonuçları: {quiz.Title}";
            var post = new Post
            {
                CommunityId = community.Id, AuthorId = system.Id, Title = title.Length > 200 ? title[..200] : title, Body = body,
                CreatedAt = DateTime.UtcNow, LastActivityAt = DateTime.UtcNow
            };
            _db.Posts.Add(post);
            await _db.SaveChangesAsync(ct);
            return post.Id;
        }

        private static string Plain(string s) => Regex.Replace(s, @"[\[\]\(\)\*_`#>|]", "");
    }
}
