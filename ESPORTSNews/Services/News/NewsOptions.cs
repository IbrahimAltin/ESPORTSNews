namespace ESPORTSNews.Services.News
{
    public class NewsFeed
    {
        public string Name { get; set; } = "";
        public string Url { get; set; } = "";
        /// <summary>Kaynak tek bir oyuna aitse varsayılan oyun slug'ı (ör. "valorant").</summary>
        public string? Game { get; set; }
    }

    /// <summary>Otomatik haber toplama ayarları, appsettings "News" bölümü.</summary>
    public class NewsOptions
    {
        public const string SectionName = "News";

        public bool Enabled { get; set; } = true;
        public int IntervalMinutes { get; set; } = 30;
        /// <summary>Bir turda özetlenecek en fazla yeni haber (yapay zekâ maliyetini sınırlar).</summary>
        public int MaxNewPerRun { get; set; } = 15;
        /// <summary>Bundan eski haberler akıştan alınmaz.</summary>
        public int MaxAgeHours { get; set; } = 72;
        /// <summary>Bundan eski haberler veritabanından silinir.</summary>
        public int RetentionDays { get; set; } = 90;
        public List<NewsFeed> Feeds { get; set; } = new();

        /// <summary>Claude ile Türkçe özet. Anahtar "Anthropic:ApiKey" ya da ANTHROPIC_API_KEY ortam değişkeninden okunur.</summary>
        public NewsAiOptions Ai { get; set; } = new();
    }

    public class NewsAiOptions
    {
        public bool Enabled { get; set; } = true;
        public string Model { get; set; } = "claude-haiku-5-5";
        /// <summary>low / medium / high. Özetleme için low yeterli.</summary>
        public string Effort { get; set; } = "low";
    }
}
