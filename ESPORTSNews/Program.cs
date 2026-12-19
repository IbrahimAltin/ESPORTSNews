using ESPORTSNews.Data;
using ESPORTSNews.Models;
using ESPORTSNews.Services;
using ESPORTSNews.Services.Esports;
using ESPORTSNews.Services.Esports.Providers;
using ESPORTSNews.Services.Esports.Streams;
using ESPORTSNews.Services.Live;
using ESPORTSNews.Services.Community;
using ESPORTSNews.Services.Security;
using ESPORTSNews.Services.News;
using ESPORTSNews.Services.Contact;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Makineye özel ve gizli ayarlar (bağlantı cümlesi, API anahtarları) appsettings.Local.json dosyasından okunur.
// Bu dosya .gitignore'dadır; şablon için appsettings.Local.example.json'a bakın.
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);
// Sunucuda ortam değişkenleri her zaman en son sözü söyler.
builder.Configuration.AddEnvironmentVariables();

// MVC (controller + view) ve JSON API
builder.Services.AddControllersWithViews();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "ESPORTSNews API", Version = "v1" });
});

// Veritabanı: bağlantı cümlesi appsettings.Local.json > ConnectionStrings:DefaultConnection
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "ConnectionStrings:DefaultConnection tanımlı değil. appsettings.Local.example.json dosyasını " +
        "appsettings.Local.json olarak kopyalayıp kendi SQL Server bilgilerinizi girin.");
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString));

// Kullanıcı hesapları
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<UserService>();

// E-spor verisi: sağlayıcılar değiştirilebilir (IEsportsDataProvider)
builder.Services.Configure<PandaScoreOptions>(builder.Configuration.GetSection(PandaScoreOptions.SectionName));
builder.Services.Configure<EsportsSyncOptions>(builder.Configuration.GetSection(EsportsSyncOptions.SectionName));
builder.Services.AddHttpClient<PandaScoreProvider>(c => c.Timeout = TimeSpan.FromSeconds(30));
builder.Services.AddTransient<IEsportsDataProvider>(sp => sp.GetRequiredService<PandaScoreProvider>());
builder.Services.AddScoped<EsportsSyncService>();
builder.Services.AddScoped<EsportsQueryService>();
builder.Services.AddHostedService<EsportsSyncWorker>();
builder.Services.AddScoped<EsportsSearchService>();


// Canlı yayınlar ve izleyici sayıları (Twitch, Kick): platformlar değiştirilebilir (ILiveStreamSource)
builder.Services.Configure<LiveStreamOptions>(builder.Configuration.GetSection(LiveStreamOptions.SectionName));
builder.Services.Configure<TwitchOptions>(builder.Configuration.GetSection(TwitchOptions.SectionName));
builder.Services.Configure<KickOptions>(builder.Configuration.GetSection(KickOptions.SectionName));
builder.Services.AddHttpClient(TwitchStreamSource.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(20));
builder.Services.AddHttpClient(KickStreamSource.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(20));
builder.Services.AddSingleton<ILiveStreamSource, TwitchStreamSource>();
builder.Services.AddSingleton<ILiveStreamSource, KickStreamSource>();
builder.Services.AddScoped<LiveStreamCollector>();
builder.Services.AddHostedService<LiveStreamWorker>();

// Otomatik e-spor haberleri: RSS akışları + (anahtar varsa) Claude ile Türkçe özet
builder.Services.Configure<NewsOptions>(builder.Configuration.GetSection(NewsOptions.SectionName));
builder.Services.AddHttpClient<NewsFeedReader>(c =>
{
    c.Timeout = TimeSpan.FromSeconds(20);
    c.DefaultRequestHeaders.UserAgent.ParseAdd("ESPORTSNews/1.0 (+https://github.com/IbrahimAltin/ESPORTSNews)");
});
builder.Services.AddScoped<NewsService>();
builder.Services.AddHostedService<NewsWorker>();
var anthropicKey = builder.Configuration["Anthropic:ApiKey"];
if (string.IsNullOrWhiteSpace(anthropicKey)) anthropicKey = Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
if (!string.IsNullOrWhiteSpace(anthropicKey) && builder.Configuration.GetValue("News:Ai:Enabled", true))
{
    var anthropicBaseUrl = builder.Configuration["Anthropic:BaseUrl"];
    builder.Services.AddSingleton(_ => string.IsNullOrWhiteSpace(anthropicBaseUrl)
        ? new Anthropic.AnthropicClient { ApiKey = anthropicKey }
        : new Anthropic.AnthropicClient { ApiKey = anthropicKey, BaseUrl = anthropicBaseUrl });
    builder.Services.AddScoped<INewsSummarizer, ClaudeNewsSummarizer>();
}
else
{
    builder.Services.AddScoped<INewsSummarizer, FeedSummarizer>();
}

// Canlı güncellemeler ve favori takım bildirimleri (SignalR)
builder.Services.AddSignalR();
builder.Services.AddSingleton<LiveNotifier>();
builder.Services.AddScoped<MatchNotificationService>();
// Pick'em tahmin ligi ve sadakat puanları (Faz 8)
builder.Services.Configure<ESPORTSNews.Services.Pickem.PickemOptions>(builder.Configuration.GetSection("Pickem"));
builder.Services.AddScoped<ESPORTSNews.Services.Pickem.PickemService>();
builder.Services.AddScoped<ESPORTSNews.Services.Pickem.BracketService>();
builder.Services.AddScoped<ESPORTSNews.Services.Arena.SquadService>();
builder.Services.AddScoped<ESPORTSNews.Services.Arena.TournamentService>();
builder.Services.AddScoped<ESPORTSNews.Services.Arena.SeasonService>();
builder.Services.AddSingleton<ESPORTSNews.Services.Arena.ArenaUploads>();
builder.Services.AddHostedService<ESPORTSNews.Services.Arena.ArenaTimerWorker>();
// Otomatik maç konuları, yayıncı raporu ve anlık bildirimler (Faz 9)
builder.Services.Configure<ESPORTSNews.Services.Community.AutoPostOptions>(builder.Configuration.GetSection(ESPORTSNews.Services.Community.AutoPostOptions.SectionName));
builder.Services.AddScoped<ESPORTSNews.Services.Community.AutoPostService>();
builder.Services.Configure<ESPORTSNews.Services.Community.ClipOptions>(builder.Configuration.GetSection("Clips"));
builder.Services.AddScoped<ESPORTSNews.Services.Community.ClipService>();
builder.Services.AddScoped<ESPORTSNews.Services.Community.QuizService>();
builder.Services.AddScoped<ESPORTSNews.Services.Community.WatchPartyService>();
builder.Services.AddScoped<ESPORTSNews.Services.Community.EventsService>();
builder.Services.AddScoped<ESPORTSNews.Services.Reports.StreamReportService>();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ESPORTSNews.Services.I18n.TranslationStore>();
builder.Services.AddScoped<ESPORTSNews.Services.I18n.Text>();
builder.Services.AddScoped<ESPORTSNews.Services.Layout.SidebarService>();
builder.Services.AddSingleton<ESPORTSNews.Services.Push.VapidKeys>();
builder.Services.AddHttpClient("webpush", c => c.Timeout = TimeSpan.FromSeconds(15));
builder.Services.Configure<ESPORTSNews.Services.Discord.DiscordOptions>(builder.Configuration.GetSection(ESPORTSNews.Services.Discord.DiscordOptions.SectionName));
builder.Services.AddHttpClient(ESPORTSNews.Services.Discord.DiscordService.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(15));
builder.Services.AddScoped<ESPORTSNews.Services.Discord.DiscordService>();
builder.Services.AddSingleton<ESPORTSNews.Services.Push.WebPushService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddSingleton<RoleSigningKey>();
builder.Services.AddSingleton<PhoneHasher>();
builder.Services.AddSingleton<ESPORTSNews.Services.Security.LoginThrottle>();
builder.Services.AddScoped<RoleSecurity>();
builder.Services.AddSingleton<AdminSetupState>();
builder.Services.AddScoped<ContactService>();

// Topluluk (Faz 5)
builder.Services.Configure<CommunityOptions>(builder.Configuration.GetSection(CommunityOptions.SectionName));
builder.Services.AddSingleton<ContentFormatter>();
builder.Services.AddScoped<CommunityService>();

// Oturum
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// Çeviri aracı: dotnet run -- i18n check|sync|add|translate (Faz 9c)
if (args.Length > 0 && args[0] == "i18n")
{
    Environment.Exit(await ESPORTSNews.Services.I18n.I18nTool.RunAsync(args[1..], builder.Configuration));
}

var app = builder.Build();
ESPORTSNews.Services.I18n.L.Init(app.Services);

// Geliştirme ortamında migration'ları uygula ve boş veritabanına başlangıç verisini ekle.
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await EsportsSeeder.SeedAsync(db);
    await EsportsSeeder.SyncGameCatalogAsync(db);
    await EsportsSeeder.RemoveSampleDataAsync(db);
    await CommunitySeeder.SeedAsync(db);
}

// Rol güvenliği: imzası tutmayan rolleri düşür; süper admin yoksa tek kullanımlık kurulum kodu üret (konsola yazılır).
using (var scope = app.Services.CreateScope())
{
    var roles = scope.ServiceProvider.GetRequiredService<RoleSecurity>();
    await roles.RevokeInvalidAsync();
    // Eski kayıtlardaki düz metin telefon numaralarını özete çevir (iş yoksa bir şey yapmaz).
    await app.Services.GetRequiredService<PhoneHasher>().MigrateLegacyAsync(
        scope.ServiceProvider.GetRequiredService<AppDbContext>(), app.Logger);
    // Otomatik konuların yazarı olan sistem hesabı (kayıtla alınamaz).
    await scope.ServiceProvider.GetRequiredService<ESPORTSNews.Services.Community.AutoPostService>().SystemUserAsync(CancellationToken.None);
    if (!await roles.HasSuperAdminAsync())
        app.Services.GetRequiredService<AdminSetupState>().Open();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
// Dil: /en/, /ru/ ... önekleri ve tarayıcı diline göre yönlendirme (Faz 9c)
app.UseMiddleware<ESPORTSNews.Services.I18n.LanguageMiddleware>();
app.UseStaticFiles();

app.UseRouting();

app.UseSession();

app.UseAuthorization();

app.MapControllers();
app.MapHub<LiveHub>(LiveHub.Path);
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
