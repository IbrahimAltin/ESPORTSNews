# Değişiklik Günlüğü

Sürüm numaraları 12 Aralık 2026'da yeniden düzenlendi: canlıya çıkış v1.0 olacak, öncesi 0.x. Eski etiketler:
v1.0 → v0.01, v2.0 → v0.2, v2.1 → v0.3, v2.2 → v0.4, v2.4 → v0.5. v2.5 ve Faz 10'a kadar sonrasındaki her şey
v0.7'ye dahil edildi; v0.6 atlandı. Faz 10'dan canlıya çıkışa kadar
yapılan her şey v0.9'dur; v0.9 etiketi canlıya çıkışa kadar her teslimde son commit'e taşınır.

## v0.9 (geliştiriliyor): Arena, topluluk turnuvaları, etkinlikler ve yayına hazırlık

**Arena: takımlar ve takım bul (Faz 10a)**
- Yeni üst menü bölümü "Arena". Üyeler oyun başına takım kurar (oyun başına en fazla 3), kurucu kaptan olur.
- Davet: site kullanıcı adıyla ya da e-postayla. E-posta davetinde paylaşılabilir bağlantı oluşur ve bağlantıyı açan
  üye daveti kabul edebilir; e-postanın kayıtlı olup olmadığı açığa çıkmaz. Davetler 7 gün geçerli.
- Oyuna göre kadro sınırı (asıl + yedek), bekleyen davetler de sayılır. Kaptan devri, oyuncu çıkarma, ayrılma, dağıtma.
- Oyun hesapları: oyun içi adlar bir kez kaydedilir, takım ve davet formlarına kendiliğinden gelir (doğrulama yok).
- Takım bul panosu: "takım arıyorum" ve "oyuncu arıyoruz" ilanları (rol, seviye, uygun saatler); ilandan tek tıkla
  davet ya da katılma isteği. İlanlar 14 gün açık, aynı anda en fazla 3.
- Davet, istek, kabul/ret, çıkarma ve dağıtma bildirimleri üyenin dilinde, push ile de gider.
- Yeni tablolar: `Squads`, `SquadMembers`, `SquadInvites`, `GameAccounts`, `LfgPosts` (migration `Arena`).
- 190 yeni metin 11 dile çevrildi (916/916).

**Arena turnuvaları (Faz 10b)**
- Yönetim > Turnuvalar: turnuva açma ve düzenleme (oyun, kurallar, açık ya da sadece davetli, takım sayısı, oyuncu ve
  yedek sayısı, Bo1/Bo3/Bo5 ve yarı final/final için ayrı biçim, başlangıç ve kayıt kapanışı, isteğe bağlı ödül metni
  ve görseli). Taslak, kayıt açık, kayıt kapalı, başladı, bitti, iptal durumları. Giriş ücreti, para ya da bahis yok.
- Kayıt: kaptan takımını ve kadrosunu seçer (asıl sayısı tam, yedek sınırı); bir oyuncu aynı turnuvada tek takımda.
  Kontenjan dolunca yedek liste; çekilen takımın yerine sıradaki otomatik geçer. Davetli turnuvaya yönetici takım davet eder.
- Başlatma: tek eleme ağacı (rastgele ya da kayıt sırası), eksik yerler bay geçer; tur adları Final, Yarı final,
  Çeyrek final, Son 16...
- Maç sayfası: ev sahibi kaptan lobi bilgisini yazar; iki kaptan skoru bildirir (isteğe bağlı ekran görüntüsü, en fazla
  3 MB). Skorlar uyuşursa maç biter, kazanan üst tura geçer; uyuşmazsa ya da itiraz edilirse yönetici karar verir
  (hükmen galibiyet dahil). Kanıt görselleri yalnızca maçtaki oyunculara ve yöneticilere açık.
- Final bitince şampiyon turnuva sayfasında gösterilir. Kayıt, yer açılması, başlangıç, maç hazır, skor, itiraz ve
  sonuç bildirimleri üyenin dilinde, push ile de gider.
- Yüklenen görseller `App_Data/arena-uploads` altında saklanır (git'e girmez); canlıda yedeklenmeli.
- Yeni tablolar: `ArenaTournaments`, `ArenaEntries`, `ArenaEntryPlayers`, `ArenaMatches`, `ArenaScoreReports`
  (migration `ArenaTournaments`).
- 154 yeni metin 11 dile çevrildi (1070/1070).

**Check-in, harita seçimi ve canlı maç sayfası (Faz 10c)**
- Check-in: maç hazır olunca yöneticinin seçtiği süre (5-30 dk ya da kapalı) başlar; takımdan bir oyuncu "Hazırız"
  der. Süre dolunca gelmeyen takım hükmen kaybeder (ağaçta ilerleme otomatik), iki takım da gelmezse maç itiraz
  kuyruğuna düşer.
- Harita seçimi (veto): kaptanlar süre sayacıyla sırayla yasaklar ve seçer. Bo1: son kalan harita; Bo3/Bo5: 2 yasak,
  seçimler (rakip başlangıç tarafını seçer; CS2'de CT/T, diğer oyunlarda saldırı/savunma), kalan yasaklar, son harita
  (taraf oyunda belirlenir). Süresi dolan sırada sistem rastgele seçer ve bu adım işaretlenir.
- Varsayılan harita havuzları: CS2 (Ancient, Anubis, Cache, Dust II, Inferno, Mirage, Nuke) ve VALORANT (Abyss,
  Bind, Corrode, Haven, Lotus, Summit, Sunset). Yönetici turnuva başına değiştirebilir; başlamış turnuvada sabit kalır.
- Skor yalnızca check-in ve harita seçimi bittikten sonra bildirilebilir.
- Canlı güncelleme: maç ve turnuva sayfaları SignalR grubuna katılır, değişiklikte arka planda yenilenir; yazılmakta
  olan form ya da seçilmiş dosya varsa o bölüm beklenir. Süre sayaçları sayfada canlı.
- Arka plan işçisi (`ArenaTimerWorker`) birkaç saniyede bir süresi dolan check-in ve veto adımlarını işler.
- Yeni bildirimler: check-in başladı, rakip hazır, iki takım hazır, harita seçiminde sıra sende, haritalar belli,
  check-in yapılmadığı için hükmen sonuç.
- Yeni tablo `ArenaVetoSteps`; turnuva ve maç tablolarına check-in/veto alanları (migration `ArenaCheckInVeto`).
- 47 yeni metin 11 dile çevrildi (1117/1117).

**Turnuva puanları ve seyirci tahminleri (Faz 10d, ilk bölüm)**
- Turnuva açılırken "puanlı" ya da "puansız" seçilir (başladıktan sonra değişmez). Puanlı turnuvada yönetici galibiyet
  başına puanı (0-1000) ve şampiyonluk puanını (0-10000) belirler; puan takımdaki her oyuncuya verilir. Hükmen ve bay
  geçişler galibiyet puanı vermez.
- Seyirci tahminleri: maçta oynamayan üyeler kazananı seçer, maç başlayana kadar değiştirebilir. Tahminler check-in ve
  harita seçimi bitince kapanır (bu yüzden ikisinden biri açık olmalı). Doğru tahmin yöneticinin belirlediği puanı
  (0-500) kazandırır (aşağıdaki "Tahmin ücreti" ile ücretli hale geldi). Para yatırma ya da puan satın alma yoktur.
  Tahmin Ligi'nden engellenen üyeler tahmin yapamaz. Dağılım, üye kendi tahminini yapınca görünür.
- Hükmen biten maçta tahminler geçersiz sayılır. Yönetici bir maçın kazananını değiştirirse galibiyet, şampiyonluk ve
  tahmin puanları geri alınır ve yeniden hesaplanır.
- Puanlar Tahmin Ligi defterine yeni nedenlerle yazılır (Arena galibiyeti, Arena şampiyonluğu, Arena maç tahmini);
  liderlik tablosu ve seviyeler ortak.
- Maçta oynamayan ziyaretçide maç sayfası tek sütun, kadrolar yan yana.
- Yeni tablo `ArenaPredictions`; turnuvaya puan ve tahmin ayarları (migration `ArenaPointsPredictions`).
- 30 yeni metin 11 dile çevrildi (1145/1145).

**Tahmin ücreti (Faz 10d)**
- Puanlı turnuvada seyirci tahmini ücretli: yönetici ücreti (0-500 puan) ve kazanç katsayısını (2-5×) belirler.
  Tahmin yapan üye ücreti öder; tutarsa ücretin katsayı katını alır (10 puan, 2× ile 20 puan, net +10), tutmazsa
  ücret gider. Puanı yetmeyen tahmin yapamaz, bakiye eksiye düşmez. Seçimi maç başlayana kadar değiştirmek ücretsiz.
- Hükmen biten maçta ve iptal edilen turnuvada ücret iade edilir. Yönetici sonucu değiştirirse kazanç ve iadeler geri
  alınıp yeniden hesaplanır (ödenen ücret yerinde kalır).
- Ücret ve kazanç, tahmin anındaki ayarlarla tahmine yazılır. Yeni defter nedenleri: Arena tahmin ücreti, Arena tahmin
  iadesi; "Arena maç tahmini" artık "Arena tahmin kazancı".
- İptal edilen turnuvanın maçları kapanır: check-in, harita seçimi, skor ve tahmin yapılamaz, süreler işlenmez.
- Para yatırma, puan satın alma ya da puanı paraya çevirme yoktur. Sadakat puanı ileride gerçek ödüle bağlanırsa
  önce hukuki görüş alınacak.
- Migration `ArenaPredictionStakes`. 14 yeni metin 11 dile çevrildi (1153/1153).

**Yeni hesap kısıtı, rozetler, turnuva konuları, ana sayfa ve kenar çubuğu (Faz 10d)**
- Yeni hesaplar kayıttan sonraki ilk 5 saat tahmin yapamaz (Arena tahminleri ve Tahmin Ligi); kalan süre gösterilir.
  Çoklu hesapla torpili önlemek için. Süre `Pickem:NewAccountWaitHours` ile değiştirilebilir (0 = kısıt yok).
- Arena rozetleri Tahminlerim sayfasında: Arenaya çıktı, İlk galibiyet, Arena savaşçısı (10 galibiyet), Şampiyon,
  Hanedan (3 şampiyonluk), Arena kahini (10 doğru tahmin). Puanlı ya da puansız fark etmez, sonuçlardan hesaplanır.
- Takım sayfasında turnuva geçmişi ve kupa sayısı (eski "yakında" yazısının yerine).
- Turnuva yayımlanınca oyunun topluluğunda sistem hesabıyla konu açılır (oyun, başlangıç, biçim, ödül, puan ve tahmin
  ayarları, kayıt bağlantısı). Turnuva başlayınca, bitince (şampiyon) ya da iptal edilince konuya bir kez not eklenir.
  Turnuva sayfasında konuya bağlantı. `AutoPosts:ArenaTournamentThreads` ile kapatılabilir.
- Ana sayfada "Topluluk turnuvaları" bölümü ve kenar çubuğunda "Arena turnuvaları": yalnızca kayıtta ya da devam eden
  turnuva varken görünür (canlı maçı olan önce).
- Migration `ArenaTournamentPosts` (`Posts.ArenaTournamentId`). 17 yeni metin 11 dile çevrildi (1169/1169).

**Çift eleme (Faz 10e-1)**
- Turnuva açılırken biçim seçilir: tek eleme ya da çift eleme (iki kez kaybeden elenir). Çift elemede üst ağaç, alt
  ağaç ve büyük final kurulur; üst ağaçta kaybeden alt ağaca düşer (sonraki turlarda rövanşı geciktirmek için ters
  sırayla). İsteğe bağlı ağaç sıfırlama: alt ağaçtan gelen takım büyük finali kazanırsa bir maç daha oynanır.
- Seri uzunlukları: turlar için "Turlar", üst ve alt ağaç finalleri için "Yarı final", büyük final için "Final" ayarı.
- Maçlar artık kazananı (ve çift elemede kaybedeni) gideceği maça ve yere yönlendirir; boş geçişler (bay) iki ağaçta da
  kendiliğinden işlenir. Mevcut tek eleme turnuvalarının yönlendirmeleri migration'da dolduruldu.
- Yönetici bir sonucu değiştirirse hem kazananın hem kaybedenin gittiği maçlar geri alınır; geri alınan maçtaki ödenmiş
  tahmin ücretleri iade edilir (önceden silinip iade edilmiyordu).
- Turnuva sayfasında "Üst ağaç" ve "Alt ağaç" ayrı gösterilir; tur adları: Üst ağaç 1. tur, Üst ağaç finali,
  Alt ağaç finali, Büyük final, Büyük final (ağaç sıfırlandı). Turnuva kartında, bilgi kutusunda ve otomatik topluluk
  konusunda biçim yazar.
- Migration `ArenaDoubleElimination` (`ArenaMatches.Bracket`, `WinnerToMatchId/Slot`, `LoserToMatchId/Slot`,
  `ArenaTournaments.GrandFinalReset`). 14 yeni metin 11 dile çevrildi (1183/1183).

**Grup aşaması + playoff (Faz 10e-2)**
- Üçüncü biçim: grup aşaması + playoff. Yönetici grup sayısını (1, 2, 3, 4, 6, 8), her gruptan çıkacak takım sayısını
  (1-4) ve playoff biçimini (tek ya da çift eleme) seçer.
- Takımlar tohum sırasıyla gruplara yılan düzeninde dağıtılır; gruplarda herkes herkesle bir kez oynar. Maçlar tur tur
  açılır: grubun bir turu bitince sonraki turu hazırlanır.
- Puan tablosu: galibiyet, harita farkı, alınan harita, aralarındaki maç, en son tohum. Çıkarılan takım tablonun sonuna
  düşer ve playoff'a çıkamaz. Bütün grup maçları bitince playoff ağacı kendiliğinden kurulur (grup birincileri
  ikincilerle çapraz eşleşir).
- Turnuva sayfasında "Gruplar" bölümü: grup tabloları (çıkan sıralar yeşil) ve tur tur maçlar; altında playoff ağacı.
  Playoff başladıktan sonra grup maçının kazananı değiştirilemez.
- Yönetim: kontenjan dolmasa da turnuva başlatılabildiği düğmede yazıyor (doluluk ve en az takım sayısı).
- Migration `ArenaGroupStage`. 20 yeni metin 11 dile çevrildi (1203/1203).

**Tek kişilik turnuvalar ve EA SPORTS FC gol skoru (Faz 10e-3a)**
- Asıl oyuncu sayısı 1 olan turnuvalarda (EA FC 1v1 gibi) oyuncular takım kurmadan "Tek başına katıl" ile oyun içi
  adlarını yazarak kaydolur. Arka planda oyuncu adına gizli tek kişilik bir kayıt açılır; bu kayıt takım listelerinde,
  takım bul panosunda ve oyun başına 3 takım sınırında görünmez. Oyun içi ad oyun hesabına da yazılır ve turnuva
  başlayana kadar değiştirilebilir. Davetli tek kişilik turnuvaya yönetici oyuncuyu kullanıcı adıyla davet eder.
- Yeni skor biçimi: gol skoru. Yönetici seri (Bo1/Bo3/Bo5, harita sayısı) ya da gol skoru seçer; EA SPORTS FC seçilince
  gol skoru kendiliğinden gelir. Gol biçiminde eşleşme tek maç ya da rövanşlıdır (ilk maçta üstteki, rövanşta
  alttaki oyuncu ev sahibi; toplam skor geçerli, deplasman golü kuralı yok). Skor ya da toplam berabereyse penaltı
  sonucu girilir. Seri uzunluğu ve harita seçimi bu biçimde kullanılmaz; hükmen sonuç 3-0 yazılır.
- Kaptanlar iki maçın skorunu ve gerekirse penaltıları bildirir; iki bildirim her alanda uyuşursa maç biter,
  uyuşmazsa yönetici karar verir (yönetim formunda ilk maç, rövanş ve penaltı alanları). Ağaçta penaltılar parantez
  içinde, maç sayfasında maç maç ayrıntı gösterilir; grup tablosunda "+/−" averajdır.
- Migration `ArenaSoloAndGoals` (`Squads.IsSolo`, `ArenaTournaments.ScoreMode/TwoLegs`, maç ve bildirimde
  `Leg1Score1/2`, `Pen1/2`; takım adı tekilliği gizli kayıtları kapsamaz). 38 yeni metin 11 dile çevrildi (1239/1239).

**League of Legends: taraf seçimi ve fearless draft (Faz 10e-3b)**
- Yeni turnuva ayarı "Taraf seçimi" (LoL seçilince kendiliğinden işaretlenir): maç hazır olunca (check-in varsa
  sonrasında) üst tohumlu takımın kaptanı ilk oyunun tarafını mavi ya da kırmızı olarak seçer. Süre dolarsa taraf
  rastgele seçilir. Sonraki oyunlarda tarafı önceki oyunu kaybeden takım seçer (kural olarak gösterilir).
  Seyirci tahminleri taraf seçimi bitince kapanır. Harita seçimi açık turnuvada bu ayar kullanılmaz.
- "Fearless draft" seçeneği: seride oynanan şampiyonlar aynı seride iki takım tarafından da tekrar seçilemez; turnuva
  bilgilerinde ve maç sayfasında kural olarak gösterilir.
- Maç sayfasında "Taraf seçimi" kartı (sıra, geri sayım, mavi/kırmızı düğmeler, sonuç kutuları); taraf seçildiğinde
  iki oyuncuya da bildirim gider.
- Migration `ArenaSideChoice` (`ArenaTournaments.SideChoice`, `FearlessDraft`). 13 yeni metin 11 dile çevrildi (1252/1252).

**Battle royale: Warzone ve PUBG MOBILE (Faz 10e-3c)**
- Yeni turnuva biçimi "Battle royale" (PUBG MOBILE ve Warzone seçilince kendiliğinden gelir). Eşleşme yok; tüm takımlar
  aynı lobide birkaç oyun oynar (1-12 oyun, varsayılan 3). Takım boyu solo, ikili, üçlü ya da dörtlü; takım sınırı
  0 (sınırsız) ile 100 arası. Harita adı isteğe bağlı.
- Puanlama: sıralama puanları yöneticinin yazdığı listeden (varsayılan 10,6,5,4,3,2,1,1) ve öldürme başına puan
  (varsayılan 1). Liderlik tablosu toplam puan, birincilik, öldürme ve en iyi sıralamaya göre sıralanır.
- Oyun akışı: turnuva başlayınca 1. oyun açılır; yönetici lobi bilgisini (oda kodu, şifre) yazar, yalnızca
  katılımcılar ve yöneticiler görür. Kaptan sıralama, öldürme ve zorunlu ekran görüntüsüyle sonucu bildirir.
  Yönetici onaylar, düzelterek onaylar ya da reddeder (gerekçeyle bildirim gider); eksik sonucu kendisi ekleyebilir.
  Aynı sıralama iki kez onaylanamaz. Bekleyen sonuç kalmayınca oyun kapanır, sıradaki açılır; son oyunla şampiyon belli olur.
- Sadakat puanları: puanlı turnuvada her oyunun birincisine galibiyet puanı, şampiyona şampiyonluk puanı.
  Battle royale turnuvalarında check-in, harita seçimi ve seyirci tahmini yok.
- Kanıt görselleri yalnızca o takımın oyuncularına ve yöneticilere açık.
- Yeni tablolar `ArenaBrGames`, `ArenaBrResults` (migration `ArenaBattleRoyale`). 41 yeni metin 11 dile çevrildi (1293/1293).

**Discord (Faz 10e-4)**
- Sitenin Discord sunucusu: `Discord:InviteUrl` ayarlıysa üst menüde Discord simgesi, altbilgide "Discord" bağlantısı ve
  Arena, Turnuvalar ve Takım bul sayfalarında "Discord sunucumuza katıl" düğmesi görünür (yalnızca discord.gg ya da
  discord.com/invite bağlantıları kabul edilir).
- Webhook duyuruları (`Discord:WebhookUrl`): yeni turnuva (kayıt açıldı), turnuva başladı, yarı final ve final sonuçları
  (çift elemede ağaç finalleri ve büyük final; `Discord:MatchResults` ile None / Finals / All), battle royale'de her
  oyunun ilk üçü ve genel sıralama, şampiyon ya da iptal. Bağlantılar `Discord:SiteUrl` ile siteye gider.
- Turnuva formunda "Bu turnuvayı Discord'da duyur" seçeneği ve isteğe bağlı turnuvaya özel webhook (ör. davetli topluluk
  turnuvası kendi sunucusuna duyurur); yalnızca discord.com webhook adresleri kabul edilir.
- Her olay bir kez gönderilir. Discord'a ulaşılamazsa sonra yeniden denenir, webhook isteği reddederse atlanır. 6 saatten
  eski olaylar gönderilmez; migration mevcut turnuva ve sonuçları duyurulmuş sayar, webhook eklenince eskiler yığılmaz.
  Duyurularda @everyone ve diğer bahsetmeler hiçbir zaman çalışmaz.
- Yönetim > Turnuvalar: Discord durumu ve "Deneme duyurusu gönder" düğmesi; turnuva yönetim sayfasında gönderilen
  duyurular.
- Migration `ArenaDiscord` (`ArenaTournaments.DiscordAnnounce`, `DiscordWebhookUrl`, `DiscordState`;
  `ArenaMatches.DiscordSentAt`, `ArenaBrGames.DiscordSentAt`). 2 yeni metin 11 dile çevrildi (1295/1295).

**Arena ekran görüntüleri**
- `docs/screenshots` içine 15 yeni görüntü (36-50): Arena merkezi, turnuva listesi, kayıt açık turnuva ve kayıt formu,
  canlı harita seçimi, çift eleme ağacı, grup aşaması, EA SPORTS FC rövanşları, LoL taraf seçimi, battle royale, takım
  sayfası, takım bul, takımlarım ve mobil görünümler. IMAGES.md'ye Arena bölümü, README'ye öne çıkan görseller eklendi.
  Yönetim sayfaları gösterilmez.

**Ortak yayınlar ve mini tahminler (Faz 11a-6)**
- Etkinliklerde yeni "Ortak yayınlar" (`/OrtakYayin`, `/OrtakYayin/{id}/{slug}`): yönetici bir Twitch ya da Kick
  yayınını (kanal adı veya bağlantısı) belirli bir saatte toplulukla birlikte izlemek üzere açar; isteğe bağlı olarak
  bir maça bağlar. Sayfada yayın oynatıcısı (tıklayınca yüklenir), bağlı maçın canlı skoru, izleyici sayısı ve
  sitedeki izleyenler görünür.
- Canlı sohbet: başlangıçtan 30 dakika önce açılır, yayın bitince kapanır, geçmiş korunur. Mesajlar anında iletilir
  (bağlantı kesilirse kısa aralıklarla yenilenir); 5 saniyelik yavaş mod ve 300 karakter sınırı var. Moderatörler
  mesaj siler, yöneticiler bir üyeyi susturabilir (üyenin bu yayındaki mesajları da gizlenir).
- Mini tahminler: yönetici yayın sırasında soru açar ("İlk haritayı kim alır?" gibi, 2-4 seçenek, 30 saniye ile 30
  dakika arası süre, 1-100 puan). Dağılım tahmin kapanana kadar gizli kalır; doğru bilenler puanı kazanır ve bildirim
  alır. Yeni hesaplar (ilk 5 saat) ve tahmin yasağı olan üyeler katılamaz; tahmin iptal edilebilir.
- Katılım puanı: en az 15 dakika izleyen ya da sohbete yazan üyeler yayın bitince katılım puanı alır (varsayılan 5).
  Yayından 10 dakika önce hatırlatma, başlarken toplulukta otomatik konu, bitince konuya özet eklenir.
- Rozetler: "Ortak yayın izleyicisi" ve "Müdavim izleyici". Etkinlikler sayfasında ortak yayınlar kartı, takvim,
  "Katıldıklarım" ve alt menü sekmesi; öne çıkan etkinlik olarak seçilebilir.
- Yönetim > Ortak yayınlar (`/Admin/OrtakYayinlar`): oluşturma, düzenleme, yayınlama, iptal, silme ve mini tahmin
  yönetimi (kapatma, sonuç girme, iptal).
- Yeni tablolar `WatchParties`, `WatchMessages`, `WatchPresences`, `WatchReminders`, `WatchPredictions`,
  `WatchPredictionPicks` (migration `WatchParties`). 69 yeni metin 11 dile çevrildi (1649/1649).

**Etkinlikler merkezi ve öne çıkan etkinlikler (Faz 11a-5)**
- Üst menüdeki "Tahmin" sekmesinin yerini "Etkinlikler" (`/Etkinlikler`) aldı. Tahmin, ağaç tahmini, klip ve quiz
  sayfalarında da bu sekme seçili görünür; sayfa adresleri değişmedi. Arena ayrı sekme olarak kaldı.
- Etkinlikler sayfası: en üstte öne çıkan etkinlikler; altında Maç tahmini, Ağaç tahmini, Haftanın klibi, Quiz
  geceleri, Aylık sezonlar ve Topluluk turnuvaları kartları (her birinde canlı durum, ör. "3 maç tahmine açık");
  önümüzdeki 14 günün "Yaklaşan" takvimi (quiz başlangıcı, kayıt kapanışı, ağaç kilidi, oylama bitişi, sezon
  başlangıç ve bitişi); giriş yapan üyeye "Katıldıklarım" özeti (puan, bekleyen tahminler, ağaçlar, klipler ve oylar,
  quiz hatırlatmaları, kayıtlı turnuvalar).
- Etkinlik sayfalarında ortak alt menü: Genel bakış, Maç tahmini, Ağaç tahmini, Haftanın klibi, Quiz geceleri, Sezonlar.
- Yönetim > Öne çıkanlar (`/Admin/OneCikanlar`): quiz, Arena turnuvası, sezon, ağaç tahmini, haftanın klibi ya da Tahmin
  Ligi seçilir veya özel duyuru eklenir (başlık + site içi yol ya da https bağlantısı). İsteğe bağlı başlık ve açıklama,
  gösterim başlangıç/bitişi, sıra, aç/kapat, sırayı değiştirme. Listede her kaydın durumu görünür (Görünüyor, Sırada,
  Süresi doldu, Etkinlik bitti...).
- En fazla 3 öne çıkan etkinlik ana sayfanın en üstünde ve Etkinlikler sayfasının başında gösterilir; geri sayım,
  durum ve kısa bilgilerle. Etkinlik bitince, iptal edilince ya da süre dolunca kendiliğinden kalkar. Hiç seçili
  etkinlik yoksa ana sayfada bölüm görünmez.
- Ana sayfadaki ayrı turnuva, quiz ve klip bölümleri kaldırıldı; bunların yerini öne çıkanlar aldı. Sol menüdeki
  Arena turnuvaları bölümü "Etkinlikler" oldu (öne çıkanlar, yoksa canlı ya da yakında başlayacak quiz ve turnuvalar).
  Topluluk sayfasının yan sütunundaki klip ve quiz kutuları tek "Etkinlikler" kutusunda birleşti.
- Yeni tablo `FeaturedEvents` (migration `FeaturedEvents`). 63 yeni metin 11 dile çevrildi (1580/1580).

**Quiz geceleri (Faz 11a-4)**
- Toplulukta yeni "Quiz geceleri" (`/Quiz`, `/Quiz/{id}`): yönetici bir e-spor bilgi yarışması hazırlar ve saatini
  belirler. Quiz o saatte kendiliğinden başlar; sorular sırayla ve süreli gelir (10-60 saniye, 2-4 seçenek). Her
  soruda bir kez cevap verilir, değiştirilemez.
- Puan: doğru cevap 500 + hız bonusu (en fazla +500), yanlış ya da boş 0. Doğru cevap, seçeneklerin dağılımı, isteğe
  bağlı açıklama ve sıralama her soru kapanınca gösterilir. Sıralama yalnızca kapanmış sorulardan hesaplanır ve açık
  sorunun doğru cevabı tarayıcıya gönderilmez, böylece cevap sızmaz.
- Akış başlangıç saatinden hesaplanır: sunucu yeniden başlasa da kaymaz. Cevaplar sunucu saatine göre kabul edilir
  (küçük bir ağ payıyla). Sayfa her soru sınırında durumu yeniden alır, cevap sayısı SignalR ile canlı güncellenir.
- Bitince ilk üçe sadakat puanı (varsayılan +100, +50, +25) ve soruların en az yarısını cevaplayanlara katılım puanı
  (+5), herkese sonuç bildirimi, "genel" toplulukta sonuç konusu. Bitmiş quiz sayfasında kürsü, tam sıralama ve
  soruların doğru cevapları.
- "Hatırlat": quiz başlamadan 10 dakika önce bildirim. Ana sayfada canlı ya da 3 gün içinde başlayacak quiz kartı.
- Yönetim > Quiz geceleri: quiz açma, soru ekleme/düzenleme/silme/sıralama, toplu ekleme (her satıra
  `Soru | A | B | C | D | doğru numara`), yayınla, "1 dakika sonra başlat", iptal. Başlamış quizin saati ve soruları
  kilitlenir.
- Yeni rozetler "Quiz şampiyonu" ve "Quiz müdavimi" (5 quiz). Ligden çıkarılmış hesaplara puan verilmez, 5 saat kuralı
  geçerli.
- Yeni tablolar `QuizNights`, `QuizQuestions`, `QuizAnswers`, `QuizResults`, `QuizReminders` (migration `QuizNights`).
  80 yeni metin 11 dile çevrildi (1521/1521). Ekran görüntüleri 57 (canlı quiz) ve 58 (sonuçlar).

**Haftanın klibi (Faz 11a-3)**
- Toplulukta yeni "Haftanın klibi" sayfası (`/Klipler`): üyeler Twitch klip, YouTube (video ya da Shorts) ve Kick klip
  bağlantısı paylaşır; dosya yüklenmez, bağlantı doğrulanıp yeniden kurulur, aynı klip aynı hafta iki kez paylaşılamaz.
  Haftada en fazla 2 klip paylaşılır ve 3 farklı klibe oy verilir; kendi klibine oy verilmez.
- Oynatıcı yalnızca tıklanınca yüklenir (Twitch resmi gömme, YouTube çerezsiz alan adı); Kick resmi klip gömmesi
  sunmadığı için Kick klipleri Kick sitesinde açılır. Sıralama: en çok oy ya da en yeni, oyuna göre süzme.
- Hafta pazartesi 00:00'da (TSİ) başlar, oylama pazar gecesi biter. İlk üç klibin sahibine +100, +50, +25 sadakat
  puanı (eşitlikte önce paylaşılan önde), bildirim ve "genel" toplulukta haftanın klibi duyurusu. Yeni "Haftanın klibi"
  rozeti.
- Ana sayfada geçen haftanın kazanan klibi kartı, toplulukta klip kutusu, "Geçmiş kazananlar" sayfası
  (`/Klipler/Gecmis`) ve tek klip sayfası (`/Klipler/{id}`). Sahibi klibini oylama sürerken silebilir, moderatörler
  kurallara aykırı klipleri kaldırır (oyları da silinir). Susturulmuş, ligden çıkarılmış ve 5 saatten yeni hesaplar
  paylaşamaz ve oy veremez.
- Ayarlar `Clips` bölümünde (haftalık klip ve oy sınırı, ilk üç puanı, duyuru topluluğu).
- Yeni tablolar `Clips`, `ClipVotes`, `ClipWeeks` (migration `ClipOfTheWeek`). 64 yeni metin 11 dile çevrildi
  (1441/1441). Ekran görüntüleri 55 (haftanın klibi) ve 56 (ana sayfa kartı).

**Aylık sezon (Faz 11a-2)**
- Arena'da yeni "Sezonlar" sekmesi (`/Arena/Sezonlar`, `/Arena/Sezon/{id}`): yönetici her oyun için aylık sezon açar
  (Yönetim > Sezonlar; ad, tarih, finale çıkan takım sayısı, puan tablosu, yayında/taslak). Aynı oyunda tarihleri
  çakışan iki sezon açılamaz. "Sonraki ayın sezonunu aç" aynı ayarlarla bir sonraki ayı taslak olarak hazırlar.
- Turnuva formunda "Sezon" alanı: sezon tarihleri içinde başlayan, aynı oyunun turnuvası sezona bağlanır. Biten her
  turnuva takımlara sezon puanı verir: katılım +10, her galibiyet +15, ikincilik +30, şampiyonluk +60 (sezon başına
  ayarlanır). Hükmen ve bay geçişler galibiyet sayılmaz; battle royale'de her oyun birinciliği bir galibiyettir.
- Sezon puanı yalnızca sıralama içindir, sadakat puanından ayrıdır ve harcanmaz. Sıralama sonuçlardan her açılışta
  hesaplanır; yönetici bir sonucu düzeltirse sıralama da kendiliğinden düzelir.
- Sezon sayfası: puan tablosu, sezon sıralaması (finale çıkacak yeşil bölge, üyenin kendi takımı vurgulu), sezonun
  turnuvaları ve şampiyonları, kalan gün. Arena ana sayfasında süren sezonların kartı, turnuva sayfasında ve kartında
  sezon bilgisi.
- Sezon bitince "Sezon finalini oluştur": sezonun son turnuvasının ayarlarıyla davetli bir taslak final açılır ve
  sıralamanın ilk takımları davet edilir (kaptanlara bildirim). Finali kazanan sezon şampiyonu olur.
- Yeni rozetler: "Sezon finalisti" ve "Sezon şampiyonu".
- Yeni tablo `ArenaSeasons`, `ArenaTournaments.SeasonId` (migration `ArenaSeasons`). 40 yeni metin 11 dile çevrildi
  (1377/1377). Ekran görüntüleri 53 (sezon sayfası) ve 54 (sezonlar).

**Turnuva ağacı tahmini (Faz 11a-1)**
- Tahmin Ligi'ne "Ağaç tahmini" sekmesi (`/Tahmin/Agac`): S ve A seviye turnuvaların playoff ağacı PandaScore'dan
  (`/tournaments/{id}/brackets`) 30 dakikada bir alınır; maçlar ve hangi maçın kazananının (ya da kaybedeninin) hangi
  maça gittiği kaydedilir. En az 3 maçlık ve iki tarafı belli ağaçlar tahmine açılır.
- Üye ilk maç başlamadan bütün ağacı doldurur: sonraki turlarda yalnızca kendi tahminlerinden gelen takımlar
  seçilebilir, önceki bir tahmin değişince ona bağlı tahminler temizlenir. İlk maç başlayınca ağaç kilitlenir.
- Puan: ilk tur +10, her tur iki katı (en fazla +80); alt ağaç turları kendi seviyesine göre puanlanır. Kilitten sonra
  canlı sıralama, turnuva bitince sonuç sıralaması; puanlar sadakat puanı olarak deftere yazılır ve sonuç bildirimi
  (push ile de) gider. Yeni hesaplar ilk 5 saat ağaç tahmini yapamaz; ligden çıkarılan üye katılamaz.
- Yeni rozetler: "Ağaç ustası" (bir ağaç tahmininde ilk 3) ve "Şampiyonu bildi". Tahminlerim'de "Ağaç tahmini" puan
  hareketleri.
- Yeni tablolar `BracketPicks`, `BracketEntries`; `Matches` tablosuna ağaç bağlantıları, `Tournaments` tablosuna senkron
  ve sonuçlandırma zamanı (migration `BracketChallenge`). 42 yeni metin 11 dile çevrildi (1337/1337).
- Ekran görüntüleri: 51 (ağaç doldurma) ve 52 (sonuç).

## v0.7 (2026-12-11): Topluluk, haberler ve Claude özetleri, yeni arayüz, Tahmin Ligi, 11 dil (Faz 5-9c)

**Ekran görüntüleri baştan alındı**
- Eski görsellerin hepsi kaldırıldı; tüm herkese açık sayfalar ve özellikler siteyi ilk kez tanıtır gibi sırayla
  yeniden çekildi (35 görüntü, masaüstü ve telefon). `docs/screenshots/IMAGES.md` ve README bölümü yeniden yazıldı.
  Yönetim sayfaları gösterilmez.

**Giriş ve kayıt yenilendi, telefon numaraları özetleniyor**
- Giriş ve kayıt bulunulan sayfadan çıkmadan, her şeyin önünde ve ekranın tam ortasında açılan bir pencerede; arka plan
  bulanıklaşır. Esc, × ya da pencere dışına tıklama kapatır; form hatalarında pencere açık kalır. Adres doğrudan
  açılırsa da aynı pencere görünür.
- Giriş ve kayıt baştan tasarlandı: solda üyelik avantajları, sağda form; etiketli alanlar, alan alan hata
  mesajları, şifre göster/gizle, şifre gücü göstergesi, şifre eşleşme uyarısı, telefonda tek sütun.
- E-posta, kullanıcı adı ya da telefonla giriş (telefon farklı biçimlerde yazılabilir: 0532..., +90 532...).
- Kayıttan sonra otomatik giriş; giriş ve kayıttan sonra gelinen sayfaya dönülür.
- Telefon numaraları artık düz metin saklanmıyor: gizli anahtarlı HMAC-SHA256 özeti (`Users.PhoneHash`, migration
  `PhoneHash`). Eski kayıtlar açılışta özete çevrilip düz metin siliniyor. Anahtar: `Security:PhoneHashKey` ya da
  `App_Data/phone-hash.key` (yedeklenmeli).
- Güvenlik: giriş/kayıt/çıkış formlarında anti-forgery koruması, çıkış yalnızca POST, hatalı giriş sınırı (hesap başına
  15 dakikada 5 deneme), kullanıcı adı kuralları (3-24 karakter), en az 8 karakterli şifre, 13 yaş ve gizlilik onayı.
- Gizlilik politikasında telefon numarası ve giriş sınırı bilgisi güncellendi (11 dilde).

**9 yeni dil (Faz 9c-2)**
- Rusça, Portekizce (Brezilya), İspanyolca, Fransızca, Almanca, Lehçe, Ukraynaca, Japonca ve Çince (Basitleştirilmiş)
  eklendi; sitedeki 698 metnin tamamı her dilde çevrili. Dil menüsünde 11 dil var.
- Tarayıcı dili bu dillerden biriyse site otomatik o dilde açılır (`/de/`, `/ja/` ...); diğerleri İngilizceye düşer.
- Japonca ve Çince için yazı tipi yedekleri (Hiragino, Yu Gothic, PingFang, Microsoft YaHei, Noto CJK) ve satır kırma.

**Gizlilik politikası yenilendi**
- Şablon metin (yer tutucu şirket adı ve e-posta) kaldırıldı; sitenin gerçekte işlediği veriler, çerezler, saklama
  süreleri, paylaşılan servisler ve KVKK hakları anlatılıyor. Türkçe ve İngilizce.
- Sonuçlanan iletişim mesajları ve editör başvuruları 1 yıl sonra otomatik silinir (politikadaki saklama süresi).

**Çok dilli site (Faz 9c, Türkçe ve İngilizce)**
- İngilizce eklendi. Türkçe kök adreste, İngilizce `/en/` önekiyle; tüm bağlantılar dili korur.
- Dil otomatik seçilir: dil menüsündeki seçim (çerez), yoksa tarayıcı dili, o dil yoksa İngilizce. Üst menüde dil
  seçici (🌐), her sayfada `hreflang` ve `<html lang>`.
- Sayfalardaki, sunucu mesajlarındaki ve JavaScript/React adacığındaki 614 metin çeviri sistemine alındı; tarih ve
  sayılar seçilen dilin biçimiyle gösterilir.
- Bildirimler ve push mesajları alıcının dilinde yazılır (`Users.PreferredLanguage`, migration `UserPreferredLanguage`).
- `dotnet run -- i18n check|sync|add|translate` aracı: yeni metinleri dil dosyalarına ekler, eksikleri Claude ile çevirir.
- Düzeltme: SignalR kütüphanesi genel `t` değişkenini ezdiği için tarayıcıdaki çeviri işlevinin adı `esT` oldu.
- Giriş ve kayıt sayfalarının başlıkları Türkçe (Giriş Yap, Kayıt Ol).

**Sol kenar çubuğu (Faz 9b)**
- Her sayfada sol kenar çubuğu: Canlı (maçlar iki takım logosu karşılıklı; açıkken küçük takım adları, skor, izleyici),
  Takımlar (son 90 günün seviyeye göre ağırlıklı galibiyetleriyle ilk 3), Oyunlar (anlık izleyiciye göre ilk 3),
  Turnuvalar (devam edenler, canlı ve S/A önce, ilk 3). Her bölümde "Tümünü göster"; başlık da aynı sayfaya gider.
- Aç/kapa: dar modda yalnızca logolar ve simgeler; tercih `localStorage`'da, ilk boyamadan önce uygulanır (titreme yok).
  Telefonda üst menüdeki düğmeyle açılan çekmece (arka plan, Esc ve bağlantı tıklaması kapatır).
- Veri 30 sn bellekte önbelleğe alınır (`SidebarService`, `IMemoryCache`); SignalR "canlı veri değişti" olayında
  `GET /Sidebar` ile yalnızca kenar çubuğu yenilenir (en fazla 20 sn'de bir), skoru değişen maç vurgulanır.
- Üst menü sadeleşti: Canlı, Haberler, Topluluk, Tahmin, İletişim. Oyunlar, Takımlar ve Turnuvalar kenar çubuğuna taşındı.
- Yayıncı raporunda yayın saati Türkçe ondalıkla gösterilir (10,4 saat).
- Üst menü geniş ekranlarda (1200 px ve üstü) sayfanın tam ortasında; logo ve sağdaki düğmelerin genişliği konumunu kaydırmaz.
- Kenar çubuğunda koyu, ince kaydırma çubuğu (yalnızca üzerine gelince görünür); tarayıcının açık renkli çubuğu artık düzeni bozmuyor.
- Özel takımlar (`EsportsSync:PinnedTeams`): maçı olmasa da PandaScore'dan adıyla çekilen takımlar. İlk olarak Aurora Gaming (CS2) eklendi.
- README: teknolojiler bölümü genişletildi (sürüm, lisans, kullanıldığı yer ve her birinin projeye faydası), mimari
  şeması, veri modeli tabloları ve klasör yapısı güncellendi; yeni ekran görüntüleri (kenar çubuğu, canlı pano, tahmin
  ligi, yayıncı raporu, haberler).

**Maç konuları, yayıncı raporu, uygulama ve anlık bildirimler (Faz 9)**
- Otomatik maç konuları (`AutoPosts`): S/A/B seviye maçlar için başlamadan 3 saat önce ya da canlıya geçince oyunun
  topluluğunda konu açılır, maç bitince sonuç eklenir. Yazar sistem hesabı "ESPORTSNews" (açılışta oluşturulur).
  Ayrılmış kullanıcı adları (ESPORTSNews, admin, sistem...) ve `.invalid` e-postaları artık kayıtla alınamaz.
- Haftalık yayıncı raporu: `/Rapor` (dil otomatik: konum izni → ülke → dil, yoksa tarayıcı dili; elle seçim çerezde),
  `/Admin/Rapor` (tüm diller), `GET /api/v1/reports/streamers`. Her pazartesi Türkçe rapor "Genel"de konu olur.
  Toplayıcı her turda yayın başına günlük özet yazar (`StreamDailyStats`), ham kayıt tutulmaz.
- PWA: `manifest.webmanifest`, `sw.js` (statik önbellek, çevrimdışı sayfası; API ve SignalR önbelleğe alınmaz), uygulama ikonları.
- Web Push: Bildirimler sayfasında "Telefona bildirim al" ve "Uygulamayı yükle". Site içi her bildirim, izin verilen
  tarayıcılara da gider. VAPID anahtarları ayardan ya da `App_Data/vapid.json`. Paket: Lib.Net.Http.WebPush (MIT).
- Tahmin hatırlatması: favori takımının maçı ~45 dk sonra başlayan ve tahmin yapmamış üyelere bildirim.
- Migration: `MatchThreadsReportsPush` (StreamDailyStats, PushSubscriptions, Matches.PickemRemindedAt).

**Tahmin Ligi ve sadakat puanları (Faz 8)**
- Yeni `/Tahmin` sayfası: tahmine açık maçlar (7 gün), takım seçimi ve isteğe bağlı seri skoru (Bo3/Bo5), kapanışa kalan süre.
  Tahmin maç başlayana kadar değiştirilebilir ya da silinebilir; sunucu kapanmış maça ve geçersiz takıma tahmini reddeder.
- Puanlama (`Pickem` ayarları): doğru kazanan +10, skor tam isabet +15, her 3'lü seride +5 (en fazla +20); iptal
  edilen maç puan vermez ve seriyi bozmaz. Topluluk yorumu +2 (24 saatte en fazla 10).
- Sonuçlandırma veri senkronundan sonra otomatik çalışır; üyeye "Tahminin tuttu / tutmadı" bildirimi gider.
- Puan defteri (`PointTransactions`): her hareket nedeniyle saklanır, aynı olay iki kez puan vermez.
- Liderlik tablosu (haftalık, aylık, tüm zamanlar), seviyeler, 7 rozet, `/Tahmin/Tahminlerim` sayfası,
  `GET /api/v1/pickem/leaderboard`.
- Yönetim: `/Admin/Puanlar` (açıklamalı puan düzeltme, ligden çıkarma/geri alma).
- Puanların parasal değeri yoktur: para yatırma, puan satın alma, bahis ya da paraya çevirme yoktur (sayfalarda yazılı).
- Üst menüde "Hakkında" yerine "Tahmin" (Hakkında alt bilgide duruyor); kullanıcı menüsüne "Tahminlerim ve puanlarım".
- Migration: `Pickem` (Predictions, PointTransactions; Users'a LoyaltyPoints, PredictionStreak, BestPredictionStreak, PickemBanned).

**Canlı maç panosu, React adacıkları (Faz 7)**
- Yeni `/Canli` (ve `/Live`) sayfası: React 19 ile yazılmış canlı maç panosu. Üst menüdeki "Canlı" artık buraya gider.
- Oyun filtresi (adres çubuğunda `?game=` olarak saklanır), izleyiciye ya da başlama saatine göre sıralama,
  artarak değişen toplam izleyici, maç başına Twitch/Kick dağılım çubuğu, açılır izleyici grafiği,
  "Birazdan başlıyor" listesinde saniye saniye geri sayım. SignalR bildirimiyle yenilenir, skor değişince kart vurgulanır.
- `ClientApp/` (React + Vite) eklendi; derlenen dosya `wwwroot/islands/live-board.js` depoda tutulur,
  uygulamayı çalıştırmak için Node.js gerekmez. Sayfanın geri kalanı sunucuda oluşur (SEO korunur).

**Animasyon ve UX (Faz 6)**
- Yeni `wwwroot/css/motion.css` ve `wwwroot/js/motion.js` (bağımlılık yok), tüm sayfalarda yüklenir.
- Sayfalar arası yumuşak geçiş (View Transitions API; destekleyen tarayıcılarda), üst menü geçişte sabit kalır.
- Kartlar, maçlar, haberler ve sonuçlar kaydırınca sırayla belirir; canlı yenilemede aynı maç tekrar canlanmaz.
- Ana sayfada ve oyun grafiğinde "Yükleniyor..." yerine iskelet kartlar; istatistik sayıları artarak gelir.
- Canlı maçta skor ya da durum değişince kart kısa bir yeşil vurgu yapar.
- İç bağlantıya tıklanınca üstte ince yükleme çubuğu; düğmelerde basma efekti; ana sayfa vitrininde yavaş hareket eden ışık.
- `prefers-reduced-motion` açık olan kullanıcılarda tüm animasyonlar kapalıdır.

**Haberler**
- Yeni `/News` sayfası ve haber detayı: e-spor haber sitelerinin RSS akışlarından 30 dakikada bir otomatik toplanır.
- Claude (Anthropic API) ile Türkçe başlık, kısa özet, "Öne çıkanlar" maddeleri, etiketler ve oyun; e-sporla ilgisiz
  haberler ayıklanır. Anahtar yoksa akıştaki başlık ve metin kullanılır.
- Ana sayfanın en üstünde yana kaydırmalı "Son haberler" şeridi; üst menüye "Haberler".
- Oyun, etiket ve arama filtresi, ilgili haberler; yeni uç: `GET /api/v1/news`.
- Haberin tam metni saklanmaz; her haber kaynağına bağlanır, özetin yapay zekâyla hazırlandığı belirtilir.
- Migration: `News` (NewsArticles tablosu).
- Üst menü dar masaüstü ekranlarda tek satıra sığacak şekilde sıkıştırıldı.

- Liquipedia kullanılmasından vazgeçildi ve entegrasyon kaldırıldı. Kadro senkronu, istemci, saatlik iş, ayarlar, takım sayfasındaki
  kaynak notu ve footer'daki kaynak adı çıkarıldı. Kadrolar yalnızca PandaScore'dan gelir.
- Migration: `RemoveLiquipedia` (Teams.LiquipediaSyncedAt kaldırıldı; Liquipedia'dan gelmiş kadro kayıtları,
  eşleştirmeler ve yalnızca Liquipedia'dan gelmiş kişiler silinir).

**— 9 Aralık 2026: Topluluk, güvenli roller ve iletişim (Faz 5) —**

**Roller ve güvenlik**
- Rol sırası: Üye < Moderatör (editör seviyesi, konu ve anket açar) < Admin (raporlar, mesajlar, başvurular,
  gizleme, kilitleme, susturma) < Süper Admin (ayrıca rol verir, başvuru onaylar, topluluk açar).
- Yönetici adları artık ayarlarda değil veritabanında. Roller HMAC-SHA256 ile imzalanır (`Security:RoleSigningKey`
  ya da otomatik üretilen `App_Data/role-signing.key`); elle değiştirilen rol yetki vermez ve açılışta Üye'ye düşer.
- İlk süper admin: açılışta konsola yazılan tek kullanımlık kodla `/Admin/Kurulum`. `Community:AdminUsernames` kaldırıldı.
- Rol değişiklikleri denetim kaydına yazılır ve süper admine "Rol geçmişi" olarak gösterilir.

**İletişim**
- Yeni `/Contact` sayfası (Hakkında'daki çalışmayan form kaldırıldı): genel soru, veri düzeltme, iş birliği, reklam,
  medya, API ve hata bildirimi. Mesajlar veritabanına kaydedilir.
- Topluluk editörü başvurusu: giriş yapmış üyeler oyunlar, deneyim ve örnek bağlantıyla başvurur; Adminler inceler,
  Süper Admin onaylayınca üye Moderatör olur ve bildirim alır. Ret notu üyeye bildirim olarak gider.
- Yönetim panelinde "Mesajlar ve başvurular" sekmesi: türe ve duruma göre süzme, iç not, durum değiştirme.
- Bot tuzağı, saatte 3 mesaj sınırı (`Contact:MaxPerHour`), IP yerine anahtarlı özet saklanır.

**Diğer**
- Hakkında sayfasında profil fotoğrafı GitHub avatarıyla değiştirildi; GitHub profil bağlantısı eklendi.
- Üst menüye ve footer'a İletişim; dar masaüstü ekranlarda menü tek satıra sığıyor.
- Migration: `RoleSecurityAndContact` (Users'a RoleSignature; RoleAudits ve ContactMessages tabloları).

**Faz 5: Topluluk**
- Reddit benzeri topluluk (`/Community`): "Genel" ve her oyun için bir topluluk; Aktif / Yeni / Popüler sıralama,
  "Üye olduklarım" akışı, konu arama.
- Konuları yalnızca Moderatörler (editör seviyesi) açar; üyeler katılır, takip eder, beğenir,
  yorum ve yanıt yazar, anket ve tahminlerde oy verir. Üye olmayanlar sadece okur.
- Konular Markdown ile yazılır; takım, turnuva ya da maç etiketi ve isteğe bağlı anket (2-10 seçenek, kapanış zamanı).
- Bildirimler: üye olunan toplulukta yeni konu, takip edilen konuda yeni yorum, yoruma yanıt, rol değişikliği.
- Moderasyon: raporlama, konu/yorum gizleme, kilitleme, sabitleme, üye susturma; küfür filtresi; dakikada yorum sınırı.
- Yönetim paneli (`/Admin`): raporlar, üyeler ve rol verme, topluluk açma/düzenleme.
- Güvenlik: Markdig (ham HTML kapalı) + HtmlSanitizer; yalnızca http/https bağlantılar.
- Migration: `Community` (Communities, CommunityMembers, Posts, PostFollows, PostLikes, Comments, CommentLikes, Polls,
  PollOptions, PollVotes, Reports; Users'a Role ve MutedUntil).
- 5 yeni ekran görüntüsü (`docs/screenshots/IMAGES.md`, 12-16).

## v0.5 (2026-12-09): Canlı güncelleme, izleyici grafikleri, favoriler ve bildirimler (Faz 4)

**Faz 4: Canlılık**
- SignalR (`/hubs/live`): maç senkronu ve yayın toplayıcı her turdan sonra `liveUpdated` gönderir; ana sayfa,
  oyun sayfası ve Favorilerim kendiliğinden yenilenir. Bağlantı yoksa ana sayfa 2 dakikada bir yenilenir.
- İzleyici grafikleri: oyun sayfasında 6 saat / 24 saat / 7 gün, ana sayfada canlı maç başına grafik. Bağımlılıksız
  SVG; ipucu, uçta seri adları ve tablo görünümü. Yeni uç: `GET /api/v1/matches/{id}/viewers`. Uzun aralıklarda
  veriler 5 ya da 30 dakikalık ortalamalara indirgenir.
- Favori takımlar: takım sayfasında "Favorilere ekle" ve takipçi sayısı, `/Favorites` sayfası.
- Bildirimler: favori takımın maçı başlayınca ve bitince site içi bildirim; üst menüde zil ve okunmamış sayısı,
  anlık bildirim kutusu, `/Notifications` sayfası. Her maç için bildirim bir kez gider.
- İzleyici geçmişi temizliği: `LiveStreams:StreamSnapshotRetentionDays` (14) ve `GameSnapshotRetentionDays` (90).
- Migration: `FavoritesAndNotifications` (FavoriteTeams, Notifications tabloları; Matches'e bildirim alanları).
- Sayfalarda bildirim kutusu yokken oluşan JavaScript hatası giderildi.

**Diğer**
- `docs/screenshots/IMAGES.md`: tüm ekran görüntülerinin açıklamaları ve tıklanabilir içindekiler listesi.
- Arayüz yenilendi (tema aynı): ortak renk ve boşluk değişkenleri, yapışkan bulanık üst menü (aktif sayfa çizgisi, canlı göstergesi, arama ikonu), yenilenen kartlar, maç satırları ve takım başlığı, ana sayfada vitrin alanı ve istatistik kartları, mobil düzen iyileştirmeleri, sayfa altına yapışan footer.
- Mobile Legends ve Overwatch 2 görselleri eklendi; README ekran görüntüleri yeni arayüzle yenilendi (7 görsel).
- Oyun listesi e-spora göre yenilendi: Mobile Legends ve Overwatch 2 eklendi, Warzone yerine Call of Duty, FC 25 yerine EA SPORTS FC; Fortnite ve PUBG çıkarıldı. PandaScore verisi 3 yerine 10 oyun için çekiliyor. Mevcut veritabanları açılışta otomatik güncellenir.
- Bireysel (oyuncu-oyuncu) maçlar takım maçı gibi gösterilmiyor.
- Footer: yıl otomatik, "Gizlilik" bağlantısı, kaynak kodu bağlantısı ve veri kaynakları.
- Proje Business Source License 1.1 (BUSL-1.1) ile lisanslandı (`LICENSE`): kaynak kodu görünür, canlı ve ticari kullanım izne bağlı.
- Arama sonuçlarında sonucun neyle eşleştiği yazıyor (ör. "Oyuncu adıyla eşleşti: b1t", "Lig adıyla eşleşti").
- Takım kataloğu: S/A seviye turnuvalardaki tüm takımlar kadrolarıyla ekleniyor (ör. son maçlarda görünmeyen büyük
  takımlar). Hiçbir kaynağa bağlı olmayan yerel takımlar adıyla aranıp eşleştiriliyor ve kadroları geliyor.

## v0.4 (2026-12-09): Liquipedia kadroları ve birleşik arama (Faz 3)

**Liquipedia entegrasyonu**
- LiquipediaDB v3 (`/team`, `/squadplayer`) ile oyuncu, yedek, koç, yardımcı koç, analist ve menajer bilgisi.
- Kadro geçmişi: katılış ve ayrılış tarihleriyle eski oyuncular ve teknik ekip.
- Takım eşleştirme ad ve sayfa adıyla otomatik; bulunamayanlar elle eklenebilir. Kişiler PandaScore kayıtlarıyla birleşir.
- Saatlik arka plan servisi, sıralı ve aralıklı istekler. Anahtar `appsettings.Local.json`'da (`Liquipedia:ApiKey`).
- Takım sayfasında Liquipedia kaynak gösterimi (CC BY-SA).

**Arama**
- Yeni `/Search` sayfası ve üst menüde arama kutusu: takım, oyuncu, koç, turnuva ve organizasyonlarda ortak arama,
  tür ve oyun filtreleri, alaka sıralaması.
- Turnuvalar ve takım sayfalarındaki maçlarda yayın butonları (izleyici sayılarıyla) ve canlı turnuvalarda toplam izleyici.
- Yeni `/api/v1/search` ucu. Takım API'sine kadro geçmişi (`history`) ve kişilere tarih ve kaynak alanları eklendi.

**Veri**
- 2024 örnek turnuva ve maçları artık eklenmiyor; mevcut veritabanlarından açılışta otomatik siliniyor.
  Turnuva ve maçların tamamı gerçek veri kaynaklarından geliyor.
- Migration `LiquipediaRosters` (`Teams.LiquipediaSyncedAt`).

## v0.3 (2026-12-08): Twitch ve Kick canlı izleyici sayıları

**Canlı yayın toplayıcı**
- Twitch Helix ve Kick Public API entegrasyonu (uygulama token'ı ile, kullanıcı girişi gerekmez).
- CS2, VALORANT ve LoL kategorilerindeki canlı yayınlar her dakika toplanıyor.
- Oyun ve platform bazında izleyici geçmişi (`GameViewerSnapshots`), maça bağlı yayınlar için izleyici zaman serisi.
- Yayınlar maça iki yolla bağlanıyor: PandaScore'un verdiği resmi yayınlar ve başlığında iki takımın da adı geçen
  co-stream'ler.
- Twitch ve Kick anahtarları `appsettings.Local.json`'da tutuluyor; girilmeyen platform atlanıyor.

**Arayüz**
- Ana sayfada "anlık izleyici" sayacı, canlı maçlarda toplam ve platform kırılımı, yayın butonlarında izleyici sayısı.
- Canlı maçlar izleyiciye göre sıralanıyor.
- Oyunlar sayfasında oyun başına izleyici, oyun detayında izleyici özeti ve "Popüler yayınlar".

**API**
- Yeni: `/api/v1/live`, `/api/v1/matches/{id}/streams`, `/api/v1/games/{slug}/viewers`.
- `/api/v1/games` ve `/api/v1/matches` yanıtlarına izleyici alanları eklendi.

**Veritabanı**
- Migration `LiveStreamViewers`: `Streams` tablosuna oyun, başlık bağlama türü, görsel ve başlangıç zamanı alanları,
  yeni `GameViewerSnapshots` tablosu.

## v0.2 (2026-12-08): Üniversite projesinden ticari ürüne geçiş

ESPORTSNews, üniversite web programlama projesi olarak geliştirilen v1.x sürümünden sonra ticari bir ürüne
dönüştürülmeye başlanmıştır. Bu sürüm, gerçek veriyle çalışan ve büyüyebilen bir platformun temelini atar.

**Güvenlik ve altyapı**
- Şifreler PasswordHasher ile hash'leniyor; eski hesaplar ilk girişte otomatik olarak dönüştürülüyor.
- Bağlantı cümlesi ve API anahtarları repoya girmeyen `appsettings.Local.json` dosyasına taşındı
  (şablon: `appsettings.Local.example.json`).
- Swagger ve otomatik migration (Development) eklendi.

**Veri modeli**
- Oyun > Organizasyon > Takım > Kadro (oyuncu/koç) > Turnuva/Maç hiyerarşisi.
- Kadro geçmişi, yayın kanalları, izleyici zaman serisi ve harici kaynak eşleme tabloları.

**Veri kaynakları**
- PandaScore entegrasyonu: CS2, VALORANT ve LoL için maçlar, turnuvalar, takımlar ve kadrolar.
- Değiştirilebilir veri kaynağı arayüzü (yeni sağlayıcılar kolayca eklenebilir).

**Arayüz ve API**
- Oyunlar, Takımlar ve Turnuvalar sayfaları veritabanından besleniyor; arama ve filtreleme eklendi.
- Oyun ve takım detay sayfaları.
- `/api/v1` REST API.

**Sıradaki adımlar:** Twitch ve Kick canlı yayın toplayıcı ve izleyici toplamları (Faz 2, v0.3'te geldi), Liquipedia ile koç ve
kadro geçmişi, gelişmiş arama (Faz 3).

## v0.01: Üniversite projesi final sürümü

- Oyunlar, Takımlar, Turnuvalar, Hakkında ve Gizlilik sayfaları (statik içerik).
- Kullanıcı kaydı, girişi ve oturum yönetimi.
- Bildirim bileşeni, site ikonu ve takım logoları.
