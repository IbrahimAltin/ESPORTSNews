namespace ESPORTSNews.Services.Pickem
{
    /// <summary>Pick'em puanlama ayarları (appsettings "Pickem"). Puanların gerçek para karşılığı yoktur.</summary>
    public class PickemOptions
    {
        public bool Enabled { get; set; } = true;

        /// <summary>Kazananı doğru bilmek.</summary>
        public int CorrectWinnerPoints { get; set; } = 10;

        /// <summary>Seri skorunu da tam bilmek (yalnızca Bo3 ve üstü), kazanan puanına ek.</summary>
        public int ExactScorePoints { get; set; } = 15;

        /// <summary>Her 3 doğru tahminlik seride verilen bonus birimi (3'lü seri 5, 6'lı 10 ... en fazla StreakBonusMax).</summary>
        public int StreakBonusStep { get; set; } = 5;
        public int StreakBonusMax { get; set; } = 20;

        /// <summary>Toplulukta yorum başına puan ve günlük üst sınır (spam'i ödüllendirmemek için).</summary>
        public int CommentPoints { get; set; } = 2;
        public int CommentDailyCap { get; set; } = 10;

        /// <summary>Yeni hesaplar kayıttan sonra bu kadar saat tahmin yapamaz (çoklu hesapla torpili önlemek için). 0 = kısıt yok.</summary>
        public int NewAccountWaitHours { get; set; } = 5;

        /// <summary>Tahmin listesinde gösterilecek en uzak maç (gün).</summary>
        public int OpenDaysAhead { get; set; } = 7;
    }
}
