namespace ESPORTSNews.Services.Community
{
    /// <summary>Topluluk ayarları (Faz 5), appsettings "Community" bölümü.</summary>
    public class CommunityOptions
    {
        public const string SectionName = "Community";

        /// <summary>
        /// Bu kullanıcı adları açılışta Admin yapılır (ilk yöneticiyi atamak için). Kendi kullanıcı adınızı
        /// appsettings.Local.json'a yazın; diğer rolleri Admin panelinden verin.
        /// </summary>
        public List<string> AdminUsernames { get; set; } = new();

        /// <summary>Yorumlarda ve konularda yıldızla gizlenecek kelimeler (küçük harfle).</summary>
        public List<string> BannedWords { get; set; } = new();

        /// <summary>Bir üyenin bir dakikada yazabileceği en fazla yorum sayısı.</summary>
        public int MaxCommentsPerMinute { get; set; } = 5;

        /// <summary>Bir üyenin bir günde gönderebileceği en fazla rapor sayısı.</summary>
        public int MaxReportsPerDay { get; set; } = 20;

        public int CommentsPageSize { get; set; } = 100;
        public int PostsPageSize { get; set; } = 20;
    }
}
