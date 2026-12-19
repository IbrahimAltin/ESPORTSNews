# ESPORTSNews

E-spor dünyasını tek platformdan takip etmek için geliştirilen ASP.NET Core 8 MVC uygulaması. Oyunlar, takımlar,
kadrolar, turnuvalar ve maçlar tek yerde toplanır. Twitch ve Kick'teki canlı turnuva yayınlarına
yönlendirir ve maç, oyun ve platform bazında anlık izleyici toplamlarını gösterir.

> **Sürüm:** Proje bir üniversite web programlama projesi olarak başladı (v0.01). v0.2 ile birlikte ticari bir
> ürüne dönüşüm süreci başladı: gerçek veri kaynakları, genişletilebilir veri modeli, API ve güvenlik
> iyileştirmeleri eklendi. Son tamamlanan sürüm v0.7; şu an v0.9 geliştiriliyor (Arena, topluluk turnuvaları,
> etkinlikler, yayına hazırlık). Canlıya çıkışla v1.0 olacak. Ticari yayına geçmeden önce veri kaynaklarının lisans koşulları gözden geçirilmelidir
> (bkz. [Veri kaynakları ve lisans](#veri-kaynakları-ve-lisans)).

## Ekran görüntüleri

Sitenin tüm herkese açık sayfaları ve özellikleri, baştan sona tanıtım sırasıyla: [docs/screenshots/IMAGES.md](docs/screenshots/IMAGES.md)
(35 görüntü). Görüntüler örnek (test) verisiyle alınmıştır; yönetim sayfaları gösterilmez.

**Ana sayfa: haber şeridi, canlı maç ve anlık izleyici, solda kenar çubuğu**

![Ana sayfa](docs/screenshots/01-anasayfa.png)

**Canlı maç panosu**

![Canlı maç panosu](docs/screenshots/04-canli-pano.png)

**Oyun detayı: izleyici grafiği, canlı maçlar ve popüler yayınlar**

![Oyun detayı](docs/screenshots/08-oyun-detay.png)

**Takım detayı: oyuncular ve teknik ekip**

![Takım detayı](docs/screenshots/10-takim-detay.png)

**Haberler**

![Haberler](docs/screenshots/05-haberler.png)

**Topluluk konusu: anket ve yorumlar**

![Topluluk konusu](docs/screenshots/14-topluluk-konu.png)

**Tahmin Ligi**

![Tahmin Ligi](docs/screenshots/16-tahmin-ligi.png)

**Haftalık yayıncı raporu**

![Yayıncı raporu](docs/screenshots/19-yayinci-raporu.png)

**Giriş penceresi**

![Giriş](docs/screenshots/22-giris.png)

**Telefonda: ana sayfa, kenar çubuğu çekmecesi, canlı pano**

<img src="docs/screenshots/31-mobil-anasayfa.png" alt="Ana sayfa mobil" width="260"> <img src="docs/screenshots/32-mobil-menu.png" alt="Kenar çubuğu mobil" width="260"> <img src="docs/screenshots/33-mobil-canli.png" alt="Canlı pano mobil" width="260">

**Arena: topluluk turnuvaları ve canlı harita seçimi**

![Arena turnuva sayfası](docs/screenshots/38-turnuva-kayit-acik.png)

![Canlı harita seçimi](docs/screenshots/40-mac-harita-secimi.png)

**Çift eleme ağacı ve battle royale liderlik tablosu**

![Çift eleme ağacı](docs/screenshots/41-cift-eleme-agaci.png)

![Battle royale](docs/screenshots/45-battle-royale.png)

## İçindekiler

- [Ekran görüntüleri](#ekran-görüntüleri)
- [Özellikler](#özellikler)
- [Teknolojiler](#teknolojiler)
- [Mimari](#mimari)
- [Veri modeli](#veri-modeli)
- [Klasör yapısı](#klasör-yapısı)
- [Kurulum](#kurulum)
- [Yapılandırma](#yapılandırma)
- [Sayfalar](#sayfalar)
- [API](#api)
- [Veri senkronu nasıl çalışır?](#veri-senkronu-nasıl-çalışır)
- [Yeni bir oyun ya da veri kaynağı eklemek](#yeni-bir-oyun-ya-da-veri-kaynağı-eklemek)
- [Çok dilli site](#çok-dilli-site)
- [Veri kaynakları ve lisans](#veri-kaynakları-ve-lisans)
- [Güvenlik](#güvenlik)
- [Yol haritası](#yol-haritası)
- [Sorun giderme](#sorun-giderme)
- [Lisans](#lisans)

## Özellikler

**Mevcut (Faz 0-9c, 10a)**

- E-sporda turnuvası olan 12 oyunluk katalog: CS2, VALORANT, League of Legends, Dota 2, Mobile Legends,
  Rainbow Six Siege, Rocket League, Overwatch 2, Call of Duty, EA SPORTS FC, PUBG MOBILE, Apex Legends.
- Bunlardan 10'u için (PUBG MOBILE ve Apex hariç) PandaScore'dan otomatik veri senkronu: canlı, yaklaşan ve biten maçlar, turnuvalar,
  takımlar ve güncel kadrolar.
- Organizasyon bazlı görünüm: örneğin NAVI'nin CS2 ve VALORANT takımları aynı organizasyon altında birbirine bağlı.
- Takım detay sayfası: oyuncular, teknik ekip (veri varsa), eski kadro, organizasyonun diğer oyunlardaki takımları, maç geçmişi.
- Oyun detay sayfası: canlı ve yaklaşan maçlar, o oyunda müsabakada olan takımlar ve kadroları.
- Arama ve filtreleme: takım adı, kısaltma, organizasyon ya da kadrodaki oyuncu takma adıyla arama; oyuna ve
  turnuva durumuna göre filtre.
- Maçlara ait resmi ve co-stream yayın linkleri (Twitch, Kick, YouTube) veritabanında tutulur.
- Twitch ve Kick canlı yayın toplayıcı: her dakika CS2, VALORANT, LoL, Dota 2, Rocket League ve Mobile Legends kategorilerindeki canlı yayınlar çekilir.
  Oyun başına ve maç başına anlık izleyici toplamı, platform kırılımıyla (Twitch / Kick) gösterilir.
- Yayın ve maç eşleştirme: PandaScore'un verdiği resmi yayınlar doğrudan, co-stream'ler ise başlıkta iki takımın da
  adı geçiyorsa otomatik olarak maça bağlanır.
- Oyun detay sayfasında "Popüler yayınlar", ana sayfada "anlık izleyici" sayacı ve izleyiciye göre sıralı canlı maçlar.
- İzleyici geçmişi (oyun ve yayın bazında zaman serisi) API'den okunabilir.
- Birleşik arama (`/Search` ve üst menüdeki arama kutusu): takım, oyuncu, koç, turnuva ve organizasyonlarda tek
  seferde arama; türe ve oyuna göre filtre. Eski oyuncular "Eski: takım" bilgisiyle bulunur.
- JSON REST API ve Swagger arayüzü.
- Kullanıcı kaydı ve girişi: sayfanın önünde ortalanmış, arkası bulanık pencere; e-posta, kullanıcı adı ya da telefonla giriş; alan alan doğrulama, şifre göster/gizle,
  şifre gücü göstergesi, hatalı deneme sınırı, girişten sonra aynı sayfaya dönüş. Şifre ve telefon numarası yalnızca
  geri çevrilemez özet olarak saklanır.
- Canlı güncelleme (SignalR): yeni maç ya da izleyici verisi geldiğinde açık sayfalar kendiliğinden yenilenir.
- İzleyici grafikleri: oyun sayfasında 6 saat / 24 saat / 7 gün, ana sayfada her canlı maç için Twitch ve Kick
  kırılımlı grafik; üzerine gelince ipucu, tablo görünümü.
- Favori takımlar ve bildirimler: üyeler takım takip eder; favori takımın maçı başlayınca ve bitince site içi bildirim
  (zil simgesi ve anlık bildirim kutusu), `/Favorites` sayfasında takımların canlı, yaklaşan ve biten maçları.
- Eski izleyici geçmişi otomatik temizlenir (yayın bazlı 14 gün, oyun bazlı 90 gün; ayarlanabilir).

- Topluluk (Faz 5, `/Community`): Reddit benzeri forum. Her oyun için bir topluluk ve "Genel".
  - Konuları yalnızca **Moderatörler** (editör seviyesi) açar (Markdown içerik, takım/turnuva/maç etiketi, isteğe bağlı anket ya da tahmin).
  - **Üyeler** topluluklara katılır, konuları takip eder, beğenir, yorum ve yanıt yazar, ankette oy verir.
    Üye olmayanlar sadece okur.
  - Bildirimler: üye olunan toplulukta yeni konu, takip edilen konuda yeni yorum, yoruma yanıt (zil ve anlık kutu).
  - Moderasyon: "Bildir" ile raporlama, Adminlerin konu/yorum gizlemesi, kilitlemesi, sabitlemesi ve üye
    susturması; küfür filtresi (yıldızlama), dakikada yorum sınırı; Markdown güvenli HTML'e çevrilir (ham HTML ve
    `javascript:` bağlantıları kapalı).
  - Yönetim paneli (`/Admin`): raporlar, iletişim mesajları ve editör başvuruları, üyeler ve roller, topluluk açma.
  - Roller: **Üye** < **Moderatör** (konu ve anket açar) < **Admin** (raporlar, mesajlar, başvurular, gizleme,
    susturma) < **Süper Admin** (ayrıca rol verir, başvuru onaylar, topluluk açar). Roller veritabanında HMAC-SHA256
    imzasıyla tutulur; veritabanında elle değiştirilen rol yetki vermez ve açılışta Üye'ye düşürülür. Her rol
    değişikliği denetim kaydına (`RoleAudits`) yazılır.
- İletişim (`/Contact`): genel soru, veri düzeltme, iş birliği, reklam, medya, API ve hata bildirimi formu;
  giriş yapmış üyeler için **topluluk editörü başvurusu**. Mesajlar veritabanına kaydedilir ve yönetim panelinde
  incelenir; bot tuzağı ve saatlik gönderim sınırı vardır.
- Haberler (`/News`): e-spor haber sitelerinin RSS akışlarından 30 dakikada bir otomatik toplanır. Claude ile Türkçe
  başlık, 2-3 cümlelik özet, "Öne çıkanlar" maddeleri, etiketler ve oyun belirlenir; e-sporla ilgisiz haberler
  (indirim, rehber vb.) ayıklanır. Anthropic anahtarı yoksa akıştaki başlık ve kısa metin kullanılır. Ana sayfanın en
  üstünde yana kaydırmalı "Son haberler" şeridi; haber sayfasında oyun, etiket ve arama filtresi; her haber kaynağına
  bağlantı verir (haberin tam metni saklanmaz).
- Hareket ve geçişler: sayfalar arası yumuşak geçiş (View Transitions API), kaydırınca sırayla beliren kartlar,
  veri yüklenirken iskelet kartlar, artarak gelen sayaçlar, canlı skor değişince kısa vurgu ve üstte yükleme çubuğu.
  Hareket azaltma tercihi (`prefers-reduced-motion`) açık olan kullanıcılarda tüm animasyonlar kapanır.
- Canlı maç panosu (`/Canli`): React ile yazılmış etkileşimli pano. Oyun filtresi (adres çubuğunda saklanır,
  paylaşılabilir), izleyiciye ya da başlama saatine göre sıralama, toplam izleyici sayacı, maç başına Twitch/Kick
  dağılım çubuğu, açılır izleyici grafiği ve "Birazdan başlıyor" listesinde canlı geri sayım. SignalR bildirimiyle
  kendini yeniler; skor değişen kart kısa süre vurgulanır.
- Etkinlikler merkezi (`/Etkinlikler`): üst menüdeki "Etkinlikler" sekmesi Tahmin Ligi, turnuva ağacı tahmini,
  haftanın klibi, quiz geceleri, aylık sezonlar ve topluluk turnuvalarını tek sayfada toplar. En üstte yöneticinin
  seçtiği öne çıkan etkinlikler, altında canlı durumuyla seçilebilir etkinlik kartları, iki haftalık "Yaklaşan"
  takvimi ve üyenin "Katıldıklarım" özeti var. Etkinlik sayfaları ortak bir alt menüyle birbirine bağlı.
- Öne çıkan etkinlikler: yönetici quiz, turnuva, sezon, ağaç tahmini, haftanın klibi ya da Tahmin Ligi seçer veya
  başlık ve bağlantıyla özel duyuru ekler; isteğe bağlı gösterim aralığı ve sıra verir. En fazla 3 tanesi ana sayfanın
  ve Etkinlikler sayfasının en üstünde, ayrıca sol menüdeki Etkinlikler bölümünde görünür. Etkinlik bitince ya da
  süresi dolunca kendiliğinden kalkar; hiç seçili etkinlik yoksa ana sayfada bu bölüm görünmez.
- Ortak yayınlar: Twitch ya da Kick yayınını toplulukla birlikte izleme; canlı sohbet (yavaş mod, moderasyon), bağlı
  maçın canlı skoru, yayın sırasında puanlı mini tahminler ve en az 15 dakika izleyene katılım puanı.
- Tahmin Ligi (`/Tahmin`, Pick'em): üyeler maç başlamadan kazananı ve isteğe bağlı seri skorunu tahmin eder, maç
  başlayınca tahmin kilitlenir. Sonuç gelince puanlar otomatik dağıtılır: doğru kazanan +10, skor tam isabet +15,
  her 3'lü seride bonus. Topluluk yorumları da puan kazandırır (günlük sınırlı). Haftalık, aylık ve tüm zamanlar liderlik
  tablosu, seviyeler (Çaylak → Efsane), rozetler, "Tahminlerim" sayfası ve sonuç bildirimleri. Yönetim panelinde puan
  düzeltme (açıklamalı, deftere yazılır) ve hile şüphesinde ligden çıkarma. **Puanların parasal değeri yoktur:** para
  yatırma, puan satın alma, bahis ya da puanı paraya çevirme yoktur.
- Quiz geceleri (`/Quiz`): yöneticilerin hazırladığı canlı e-spor bilgi yarışması. Belirli saatte başlar, sorular
  süreli gelir; hızlı ve doğru cevap daha çok puan getirir, sıralama her sorudan sonra güncellenir. İlk üçe ve
  katılanlara sadakat puanı, hatırlatma bildirimi, sonuç konusu ve rozetler.
- Haftanın klibi (`/Klipler`): üyeler Twitch, YouTube ve Kick klip bağlantısı paylaşır (haftada 2), 3 oy hakkıyla
  haftanın en iyisini seçer. Pazar gecesi oylama biter; ilk üçe +100/+50/+25 sadakat puanı, bildirim, toplulukta
  duyuru. Oynatıcı yalnızca tıklanınca yüklenir.
- Aylık sezonlar (`/Arena/Sezonlar`): yönetici her oyun için aylık sezon açar, turnuvaları sezona bağlar. Biten her
  turnuva takımlara sezon puanı verir (katılım, galibiyet, ikincilik, şampiyonluk); sezon sıralaması canlı hesaplanır.
  Sezon bitince ilk sıralar davetli sezon finaline çağrılır, kazanan sezon şampiyonu olur. Sezon puanı sadakat
  puanından ayrıdır, yalnızca sıralama içindir.
- Turnuva ağacı tahmini (`/Tahmin/Agac`): S ve A seviye turnuvaların playoff ağacı PandaScore'dan gelir; üye ilk maç
  başlamadan şampiyona kadar bütün ağacı doldurur. Her tur bir öncekinin iki katı puan (+10, +20, +40...), kilitten
  sonra canlı sıralama, turnuva bitince puanlar, bildirim ve "Ağaç ustası" / "Şampiyonu bildi" rozetleri.
- Otomatik maç konuları: S/A/B seviye turnuvalardaki her maç için başlamadan 3 saat önce (ya da canlıya geçince)
  ilgili oyunun topluluğunda tartışma konusu açılır; maç bitince sonuç konuya eklenir. Konular sistem hesabı
  ("ESPORTSNews") adına açılır; bu ad ve `.invalid` e-postaları kayıtla alınamaz.
- Haftalık yayıncı raporu (`/Rapor`): son 7 günde Twitch/Kick yayıncılarının izleyici-saat, ortalama ve tepe izleyici
  sıralaması, oyun dağılımı. Kullanıcının bölgesi otomatik seçilir: konum izni daha önce verildiyse ülke (koordinat
  tarayıcıda ülkeye çevrilir, sunucuya gönderilmez), yoksa tarayıcı dili; "Konumumu kullan" düğmesi ve dil seçimi de var.
  Platformlar yayın ülkesi değil dili verdiği için rapor yayın diline göredir. Yöneticiler `/Admin/Rapor`'da tüm dilleri
  karşılaştırır. Her pazartesi Türkçe rapor "Genel" topluluğunda konu olarak paylaşılır.
- Uygulama (PWA) ve anlık bildirimler: site telefona/bilgisayara uygulama olarak yüklenebilir (manifest, service worker,
  çevrimdışı sayfası). Bildirimler sayfasından izin veren üyeye site kapalıyken de Web Push bildirimi gider: favori takım
  maçı başladı/bitti, tahmin sonucu, maçtan ~45 dk önce "tahmin kapanıyor" hatırlatması, konulara yanıt.

- Sol kenar çubuğu (Faz 9b): Twitch/Kick'teki gibi, ama kendi tarzımızla. **Canlı** başlığı altında oynanan maçlar iki
  takım logosu karşılıklı olarak görünür (skor ve izleyiciyle). **Takımlar** (son 90 günün turnuva seviyesine göre ağırlıklı
  galibiyetleriyle en iyi 3), **Oyunlar** (anlık izleyiciye göre ilk 3) ve **Turnuvalar** (devam edenler, canlı ve S/A seviye
  olanlar önce, ilk 3) bölümlerinde "Tümünü göster" bağlantısı vardır; başlığa tıklamak da aynı sayfayı açar.
  Aç/kapa düğmesiyle dar moda geçer (yalnızca logolar ve simgeler, adlar ipucunda); tercih tarayıcıda hatırlanır.
  Telefonda üst menüdeki düğmeyle soldan açılan çekmece olur. Canlı veri değişince kendiliğinden yenilenir.
  Üst menüde yalnızca Canlı, Haberler, Topluluk, Tahmin ve İletişim kaldı.

- Çok dilli site (Faz 9c): 11 dil; Türkçe, İngilizce, Rusça, Portekizce (Brezilya), İspanyolca, Fransızca, Almanca,
  Lehçe, Ukraynaca, Japonca ve Çince (Basitleştirilmiş). Türkçe kök adreste (`/Teams`), diğer diller önekle
  (`/en/Teams`, `/ja/Teams`). Dil otomatik seçilir: önce dil menüsünde yapılan seçim (çerez), yoksa tarayıcının dili, o dil yoksa
  İngilizce. Bildirimler ve push mesajları üyenin seçtiği dille yazılır. Ayrıntılar: [Çok dilli site](#çok-dilli-site).

- Arena: site takımları ve takım bul (Faz 10a). Topluluk turnuvalarına takımla katılınacağı için önce takım kurulur:
  üye oyununu seçer, takım adı ve kısa etiket yazar, kaptan olur. Takım arkadaşları site kullanıcı adıyla ya da
  e-postayla davet edilir (e-posta davetinde paylaşılabilir bir bağlantı oluşur; hesabın var olup olmadığı belli
  edilmez). Davet edilen kendi oyun içi adıyla kabul eder. Oyuna göre kadro sınırı (ör. CS2/VALORANT 5 asıl + 2 yedek,
  Rocket League 3+1, EA FC Pro Clubs 11+4); kaptanlık devri, oyuncu çıkarma, takımdan ayrılma ve takımı dağıtma.
  "Oyun hesaplarım" sayfasında her oyun için oyun içi ad bir kez kaydedilir ve formlara kendiliğinden gelir (şimdilik
  doğrulama yok). **Takım bul** panosunda oyuncular "takım arıyorum", kaptanlar "oyuncu arıyoruz" ilanı verir; ilandan
  tek tıkla davet ya da katılma isteği gönderilir. İlanlar 14 gün açık kalır. Davet ve istekler bildirim ve push olarak
  gider.

- Arena turnuvaları (Faz 10b). Yöneticiler ve moderatörler turnuva açar: oyun, başlık, kurallar (Markdown), açık ya da
  sadece davetli, takım sayısı (en fazla 64), oyuncu ve yedek sayısı, maç biçimi (Bo1/Bo3/Bo5; yarı final ve final
  için ayrı), başlangıç ve kayıt kapanış saati, isteğe bağlı ödül metni ve görseli. Giriş ücreti, para ya da bahis
  yoktur. Kaptan takımıyla kayıt olur, kadrodan asıl ve yedek oyuncuları seçer; bir oyuncu aynı turnuvada iki takımda
  oynayamaz. Kontenjan dolunca yedek listeye alınır, çekilen takımın yerine sıradaki geçer. Yönetici turnuvayı
  başlatınca tek eleme ağacı kurulur (rastgele ya da kayıt sırasıyla yerleştirme, eksik yerler bay geçer). Maç
  sayfasında ev sahibi kaptan lobi bilgisini yazar, iki kaptan skoru (isteğe bağlı ekran görüntüsüyle) bildirir;
  skorlar uyuşursa maç biter ve kazanan bir sonraki tura geçer, uyuşmazsa ya da kaptan itiraz ederse yönetici karar
  verir. Kanıt görselleri yalnızca maçtaki oyunculara ve yöneticilere açıktır. Final bitince şampiyon ilan edilir.
  Tüm adımlar bildirim ve push olarak gider. Yüklenen görseller `App_Data/arena-uploads` altında durur (git'e girmez;
  canlıda yedekleyin).

- Check-in, harita seçimi ve canlı maç sayfası (Faz 10c). Maç hazır olunca iki takıma check-in süresi başlar
  (yönetici 5-30 dakika seçer ya da kapatır); oyunculardan biri "Hazırız" der. Süre dolduğunda gelmeyen takım hükmen
  kaybeder, iki takım da gelmezse maç yöneticiye düşer. Harita seçimi açıksa kaptanlar süre sayacıyla sırayla harita
  yasaklar ve seçer: Bo1'de son kalan harita oynanır; Bo3/Bo5'te önce iki yasak, sonra seçimler (her seçimde rakip
  başlangıç tarafını seçer: CS2'de CT/T, diğerlerinde saldırı/savunma), kalan yasaklar ve son harita. Süresi dolan
  sıra için sistem rastgele seçer. CS2 ve VALORANT için güncel harita havuzu hazır gelir, yönetici değiştirebilir.
  Maç ve turnuva sayfaları SignalR ile kendiliğinden yenilenir (yazılmakta olan form bozulmaz). Check-in, rakip hazır,
  veto sırası ve belli olan haritalar bildirim ve push olarak gider.

- Turnuva puanları ve seyirci tahminleri (Faz 10d). Yönetici turnuvayı açarken puanlı ya da puansız seçer; puanlıysa
  galibiyet başına ve şampiyonluk için verilecek sadakat puanını belirler (takımdaki her oyuncuya; hükmen ve bay
  geçişler puan vermez). Seyirci tahminleri açıksa maçta oynamayan üyeler kazananı seçer; tahminler maç başlayınca
  (check-in ve harita seçimi bitince) kapanır. Puanlı turnuvada tahmin ücretlidir: üye yöneticinin belirlediği sadakat
  puanını (ör. 10) öder, tutarsa katsayı kadar katını geri alır (2× ile 20, net +10), tutmazsa ücret gider. Puanı
  yetmeyen tahmin yapamaz; seçimi maç başlayana kadar ücretsiz değiştirebilir. Hükmen biten maçta ve iptal edilen
  turnuvada ücret iade edilir. Para yatırma, puan satın alma ya da puanı paraya çevirme yoktur. Puanlar Tahmin Ligi'nin
  defterine yazılır, liderlik tablosu ve seviyeler ortaktır. Yönetici bir sonucu değiştirirse puanlar yeniden hesaplanır.
  Yeni hesaplar kayıttan sonraki ilk 5 saat tahmin yapamaz (Arena ve Tahmin Ligi), böylece çoklu hesapla torpil önlenir.

- Çift eleme (Faz 10e-1). Yönetici turnuvayı tek ya da çift eleme açar. Çift elemede üst ağaçta kaybeden alt ağaca
  düşer, iki kez kaybeden elenir; üst ve alt ağacın kazananları büyük finalde karşılaşır. Alt ağaçtan gelen takım büyük
  finali kazanırsa (seçiliyse) ağaç sıfırlanır ve bir maç daha oynanır.

- Grup aşaması + playoff (Faz 10e-2). Takımlar gruplara dağıtılır, gruplarda herkes herkesle oynar; puan tablosuna
  göre her gruptan ilk sıralar tek ya da çift eleme playoff ağacına çıkar.

- Tek kişilik turnuvalar ve gol skoru (Faz 10e-3a). 1v1 turnuvalarda (EA SPORTS FC gibi) oyuncular takım kurmadan
  "Tek başına katıl" ile kaydolur. Gol biçiminde eşleşme tek maç ya da rövanşlıdır (toplam skor), berabere biterse
  penaltılarla kazanan belirlenir.

- League of Legends (Faz 10e-3b). Maç başında üst tohum ilk oyunun tarafını (mavi/kırmızı) seçer, sonraki oyunlarda
  önceki oyunu kaybeden seçer; isteğe bağlı fearless draft kuralı.

- Battle royale (Faz 10e-3c). Warzone ve PUBG MOBILE için lobi oyunları: sıralama ve öldürme puanı, kaptanın ekran
  görüntülü sonuç bildirimi, yönetici onayı ve canlı liderlik tablosu; takım boyu solo/ikili/üçlü/dörtlü, 100 takıma kadar.

- Discord (Faz 10e-4). Menüde ve altbilgide sunucu bağlantısı; turnuva açılışı, başlangıç, final sonuçları, battle
  royale oyunları ve şampiyon webhook ile Discord kanalına duyurulur (turnuvaya özel webhook da verilebilir).

- Turnuva rozetleri, konuları ve vitrini (Faz 10d). Tahminlerim sayfasında Arena rozetleri (ilk maç, ilk galibiyet,
  10 galibiyet, şampiyonluk, 3 şampiyonluk, 10 doğru tahmin); takım sayfasında turnuva geçmişi ve kupalar. Her turnuva
  yayımlanınca oyunun topluluğunda otomatik konu açılır; başlangıç, şampiyon ya da iptal konuya eklenir. Kayıtta ya da
  devam eden turnuva varken ana sayfada "Topluluk turnuvaları" bölümü ve kenar çubuğunda "Arena turnuvaları" görünür.

## Teknolojiler

Proje okul projesi olarak düz bir ASP.NET MVC sitesiyle başladı; v2 ile her ihtiyaç için ayrı bir teknoloji eklendi.
Aşağıdaki tablo hepsini listeler. Altındaki bölüm ise her birinin **bu projede neyi çözdüğünü** anlatır.

| Katman | Teknoloji | Sürüm | Lisans | Nerede |
|---|---|---|---|---|
| Uygulama çatısı | ASP.NET Core MVC (Razor) | .NET 8 | MIT | Tüm sayfalar, `Controllers/`, `Views/` |
| Yeniden kullanılabilir parçalar | Razor View Components, partial view'lar | .NET 8 | MIT | Kenar çubuğu (`ViewComponents/`), `_MatchRow`, `_NewsCard` |
| Veritabanı | SQL Server (LocalDB / Express / Azure SQL) | 2019+ | Microsoft | Tüm kalıcı veri |
| ORM | Entity Framework Core (code-first, migration) | 9.0 | MIT | `Data/AppDbContext.cs`, `Migrations/` |
| Arka plan işleri | `BackgroundService` (hosted service) | .NET 8 | MIT | `EsportsSyncWorker`, `LiveStreamWorker`, `NewsWorker` |
| Önbellek | `IMemoryCache`, dağıtık bellek önbelleği (oturum) | .NET 8 | MIT | Kenar çubuğu verisi, oturumlar |
| Canlı güncelleme | ASP.NET Core SignalR + `@microsoft/signalr` istemcisi | .NET 8 | MIT | `/hubs/live`, `wwwroot/js/live.js` |
| API belgeleri | Swashbuckle (Swagger / OpenAPI) | 7.2 | MIT | `/swagger` |
| Etkileşimli bileşenler | React + Vite ("adacık" mimarisi) | React 19, Vite 8 | MIT | `ClientApp/`, `/Canli` |
| Arayüz | Bootstrap, özel CSS değişkenli tema | 5.1 | MIT | `wwwroot/css/theme.css`, `esports.css`, `sidebar.css` |
| Hareket | View Transitions API, IntersectionObserver, `prefers-reduced-motion` | Tarayıcı | - | `wwwroot/css/motion.css`, `js/motion.js` |
| Grafikler | Bağımlılıksız SVG çizim | - | - | `wwwroot/js/viewer-chart.js` |
| Yapay zeka | Claude API, resmi Anthropic C# SDK (varsayılan model Claude Haiku) | SDK 13.20 | MIT | `Services/News/` |
| Haber akışı | RSS / Atom (`System.ServiceModel.Syndication`) | 11.0 | MIT | `Services/News/` |
| İçerik | Markdig (Markdown), HtmlSanitizer (XSS temizliği) | 1.6 / 11.0 | BSD-2 / MIT | `Services/Community/ContentFormatter.cs` |
| Kimlik ve yetki | Oturum + `PasswordHasher` (PBKDF2), HMAC-SHA256 imzalı roller, anti-forgery | .NET 8 | MIT | `Services/Security/`, `UserService.cs` |
| Uygulama (PWA) | Web App Manifest, Service Worker, Cache Storage | Tarayıcı | - | `manifest.webmanifest`, `sw.js`, `offline.html` |
| Anlık bildirim | Web Push + VAPID (Lib.Net.Http.WebPush) | 3.3 | MIT | `Services/Push/`, `js/pwa.js` |
| Konum ve dil | Geolocation + Permissions API, `Accept-Language` | Tarayıcı | - | `js/region.js`, `/Rapor` |
| Dış veri | PandaScore REST, Twitch Helix, Kick Public API | - | Sağlayıcı koşulları | `Services/Esports/`, `Services/Live/` |
| Eski kütüphaneler | jQuery, jQuery Validation (form doğrulama) | 3.6 | MIT | Kayıt ve giriş formları |

### Bu teknolojiler projeye ne kazandırdı?

**Sunucu ve veri**

- **ASP.NET Core 8 MVC:** Sayfalar sunucuda hazır HTML olarak gelir. Arama motorları içeriği doğrudan okur (SEO), ilk
  açılış hızlıdır, ve aynı projede hem siteyi hem JSON API'yi hem de arka plan işlerini çalıştırabildik. Okul
  projesinden kalan kod atılmadan büyütülebildi.
- **View Components:** Kenar çubuğu her sayfada görünüyor ama kendi verisini kendisi çekiyor. Böylece her controller'a
  "kenar çubuğu verisini de gönder" kodu yazmak gerekmedi, ve aynı bileşen `/Sidebar` adresinden tek başına
  yenilenebiliyor.
- **Entity Framework Core + migration:** 30'dan fazla tabloyu C# sınıflarıyla tanımladık. Her faz (topluluk, tahmin ligi,
  bildirimler...) veritabanına bir migration olarak eklendi; başka bir bilgisayarda `Update-Database` demek yetiyor.
  Veritabanı şeması ve kod hiç birbirinden kopmadı.
- **SQL Server:** Ücretsiz LocalDB ile geliştirme, aynı şemayla Azure SQL'e taşınabilme. İlişkisel model (organizasyon
  → takım → kadro → oyuncu) bu veri için doğal.
- **BackgroundService işçileri:** Dış API'lere yalnızca arka planda, belirli aralıklarla gidiliyor (maçlar 5 dk, yayınlar
  1 dk, haberler 30 dk). Ziyaretçi sayısı ne olursa olsun PandaScore'un saatlik 1000 istek sınırı aşılmıyor ve sayfalar
  dış servis yavaşlasa bile hızlı açılıyor. Tahmin puanlarının dağıtılması, maç konularının açılması ve haftalık rapor
  da bu işçilerin içinde otomatik çalışıyor.
- **IMemoryCache:** Kenar çubuğu her sayfa açılışında gösteriliyor. Verisi 30 saniye bellekte tutulduğu için yüzlerce
  ziyaretçi aynı anda gelse de veritabanına dakikada en fazla iki sorgu gidiyor.
- **Swagger:** API uçlarını tarayıcıdan deneyebiliyoruz; ileride uygulama ya da iş ortağı entegrasyonu için hazır belge.

**Canlılık**

- **SignalR:** Bir maç başladığında, skor değiştiğinde ya da izleyici sayısı güncellendiğinde açık olan tüm sayfalar
  sayfa yenilemeden güncelleniyor. Kişiye özel bildirimler (favori takım, tahmin sonucu, yorum yanıtı) yalnızca ilgili
  kullanıcıya gidiyor. "Canlı" bir e-spor sitesinin olmazsa olmazı.
- **Twitch Helix ve Kick API:** Platformun asıl farkı. Her dakika CS2, VALORANT, LoL gibi kategorilerdeki canlı
  yayınları topluyoruz; maç başına ve oyun başına anlık izleyiciyi, Twitch/Kick kırılımıyla gösteriyoruz. Haftalık
  yayıncı raporu da bu veriden çıkıyor.
- **PandaScore:** Maç, turnuva, takım ve kadro verisinin omurgası. 10 oyunun fikstürü ve sonuçları elle girmeden geliyor.
- **Bağımsız SVG grafikler:** İzleyici grafikleri için ağır bir grafik kütüphanesi indirmedik; sayfa hafif kaldı, renkler
  temaya tam uydu.

**Arayüz**

- **React 19 + Vite adacıkları:** Tüm siteyi React'e çevirmek yerine yalnızca çok etkileşimli `/Canli` panosunu React ile
  yazdık. Filtreleme, sıralama, geri sayım ve açılır grafikler akıcı çalışıyor; geri kalan sayfalar SEO dostu sunucu
  HTML'i olarak kaldı. Derlenmiş dosya repoda olduğu için siteyi çalıştırmak için Node.js gerekmiyor.
- **Bootstrap + CSS değişkenli tema:** Tek bir renk/boşluk sistemi (`theme.css`) bütün sayfalara aynı görünümü verdi;
  mobil uyumluluk ızgara sistemiyle geldi.
- **View Transitions, IntersectionObserver, iskelet yükleyiciler:** Site, tek sayfa uygulaması olmadan bir uygulama
  kadar akıcı hissettiriyor: sayfalar arası yumuşak geçiş, kaydırınca beliren kartlar, yüklenirken iskeletler.
  `prefers-reduced-motion` ile hareketten rahatsız olan kullanıcılar için tümü kapanıyor (erişilebilirlik).
- **Sol kenar çubuğu (localStorage):** Üst menü sadeleşti. Canlı maçlar logo çiftleri olarak her sayfada bir bakışta
  görünüyor; aç/kapa tercihi tarayıcıda hatırlanıyor ve sayfa ilk boyanmadan uygulandığı için titreme olmuyor.

**İçerik ve yapay zeka**

- **Claude API (Haiku):** İngilizce e-spor haberlerini Türkçe başlık, kısa özet, "öne çıkanlar" ve etiketlere çeviriyor,
  e-sporla ilgisiz içerikleri (indirim, rehber) eliyor. Türkçe e-spor haberi az olduğu için bu, Türk kullanıcıya
  doğrudan değer katıyor. Haiku modeli seçildiği için maliyet çok düşük; anahtar yoksa site akış metniyle çalışmaya
  devam ediyor.
- **RSS (Syndication):** Haber sitelerinin herkese açık akışlarını standart biçimde okuyoruz; tam metin ve görsel
  saklamıyor, her habere kaynağına bağlantı veriyoruz (telif riskini düşürür).
- **Markdig + HtmlSanitizer:** Moderatörler konuları Markdown ile biçimli yazabiliyor (başlık, liste, bağlantı); çıktı
  güvenli HTML'e temizlendiği için kötü niyetli script (XSS) eklenemiyor.

**Güvenlik**

- **PasswordHasher (PBKDF2):** Şifreler geri çevrilemez biçimde saklanıyor; okul sürümündeki düz metin şifreler ilk
  girişte otomatik dönüştürüldü.
- **Telefon numarası özeti (HMAC-SHA256):** Telefon numaraları düz metin saklanmıyor; gizli anahtarlı özet tutuluyor.
  Telefonla giriş ve "bu numara kullanılıyor mu" kontrolü özet karşılaştırılarak yapılıyor. Anahtarsız hash yerine
  anahtarlı özet seçildi, çünkü telefon numaraları az sayıda olasılıktan oluşur ve anahtarsız hash denenerek çözülebilir.
- **Hatalı giriş sınırı:** Aynı hesaba 15 dakikada 5, aynı bağlantıdan 20 hatalı denemeden sonra giriş 15 dakika kapanır.
- **HMAC imzalı roller:** Biri veritabanına erişip kendini elle "Süper Admin" yapsa bile imza tutmadığı için yetki
  alamıyor. Her rol değişikliği denetim kaydına yazılıyor.
- **Anti-forgery token, hız sınırları, bot tuzağı:** Formlar başka sitelerden tetiklenemiyor; yorum ve iletişim formu
  spam'e karşı korunuyor.

**Uygulama ve bildirim**

- **PWA (manifest + service worker):** Site, mağazaya uygulama yüklemeden telefona ve bilgisayara uygulama olarak
  eklenebiliyor; internet giderse çevrimdışı sayfası görünüyor.
- **Web Push + VAPID:** Kullanıcı siteyi kapatmış olsa bile favori takımının maçı başlayınca, tahmini sonuçlanınca ya da
  tahmin kapanmadan önce telefonuna bildirim gidiyor. Kullanıcıyı siteye geri getiren en güçlü araç; ücretsiz ve
  üçüncü taraf bir bildirim servisine bağımlı değil.
- **Geolocation + Permissions API ve tarayıcı dili:** Yayıncı raporu kullanıcının bölgesine göre otomatik açılıyor.
  Konum yalnızca izin daha önce verildiyse ve tarayıcıda ülkeye çevrilerek kullanılıyor; koordinat sunucuya
  gönderilmiyor, saklanmıyor (gizlilik ve KVKK açısından önemli).

## Mimari

```
 PandaScore   Twitch Helix   Kick API   Haber RSS akışları      Claude API (Haiku)
     │             │            │              │                       │
     ▼             ▼            ▼              ▼                       │
 ┌──────────────────────────────────────────────────────────────┐     │
 │ Arka plan işçileri (BackgroundService)                         │     │
 │  EsportsSyncWorker  5 dk: maç/turnuva/takım/kadro senkronu     │     │
 │    └─ ardından: tahmin puanları, hatırlatmalar, maç konuları,  │     │
 │       haftalık rapor konusu                                    │     │
 │  LiveStreamWorker   1 dk: canlı yayınlar, izleyici, günlük özet│     │
 │  NewsWorker        30 dk: haberleri topla ──────────────────────────┘ Türkçe özet
 └───────────────┬──────────────────────────────┬────────────────┘
                 │ EF Core                       │ LiveNotifier
         ┌───────▼────────┐             ┌────────▼─────────────────────────┐
         │  SQL Server     │             │ SignalR /hubs/live  +  Web Push  │
         └───────┬────────┘             └────────┬─────────────────────────┘
                 │ sorgu servisleri               │ anlık olaylar ve bildirimler
   ┌─────────────┼───────────────────┬────────────▼─────────────┐
   ▼             ▼                   ▼                          ▼
 MVC sayfaları  /api/v1 JSON API   React adacığı (/Canli)    Tarayıcı / PWA
 + kenar çubuğu  (Swagger)          veriyi API'den alır       (service worker)
 (30 sn önbellek)
```

Temel ilkeler:

- **Sayfalar ve API her zaman yerel veritabanından okur.** Dış API'ye istek sadece arka plan senkronundan gider;
  böylece ziyaretçi sayısı dış API limitlerini etkilemez.
- **Veri kaynağı değiştirilebilir.** Senkron servisi sadece `IEsportsDataProvider` arayüzünü ve sağlayıcıdan bağımsız
  ara modelleri (`ProviderMatch`, `ProviderTeam`...) bilir. Yeni kaynak eklemek için yeni bir sınıf yazmak yeterlidir.
- **Canlı veri sayfayı yeniden yüklemeden gelir.** İşçi yeni veri yazınca SignalR ile "liveUpdated" olayı yayınlar; açık
  sayfalar yalnızca değişen bölümü (maç listesi, kenar çubuğu, grafik) yeniden çeker.
- **Kaynaklar arası eşleme `ExternalId` tablosuyla yapılır.** Aynı takımın farklı sağlayıcılardaki
  kayıtları tek bir yerel `Team` kaydına bağlanır.

## Veri modeli

```
Game (CS2, VALORANT, LoL ...)
 ├─ Team ─────────────── Organization (NAVI, Eternal Fire ...)
 │   └─ RosterMembership ── Person (oyuncu / koç / analist)
 │        Role: Player | Substitute | Coach | AssistantCoach | Analyst | Manager
 │        StartDate, EndDate (EndDate boşsa güncel kadro)
 └─ Tournament
     └─ Match (Upcoming | Live | Finished | Canceled | Postponed)
         ├─ MatchOpponent (takım + skor)
         └─ LiveStream (Twitch / Kick / YouTube kanalı, resmi mi, izleyici)
              └─ StreamSnapshot (izleyici sayısı zaman serisi, Faz 2)

ExternalId (EntityType, EntityId, Provider, ExternalKey)  → harici kaynak eşlemesi
User                                                       → site kullanıcıları
```

| Tablo | Açıklama |
|---|---|
| `Games` | Oyunlar. `PandaScoreSlug` doluysa o oyun senkronlanır. `TwitchGameId` ve `KickCategoryId` canlı yayın toplayıcının kategori kimlikleri. |
| `Organizations` | Kulüp/organizasyon. Bir organizasyonun her oyunda ayrı takımı olabilir. |
| `Teams` | Organizasyonun bir oyundaki takımı. `RosterSyncedAt` kadronun en son ne zaman yenilendiğini tutar. |
| `People` | Oyuncu, koç ve diğer ekip üyeleri. |
| `RosterMemberships` | Kişinin takımdaki görevi ve tarih aralığı. Kadrodan ayrılanlar silinmez, `EndDate` alır. |
| `Tournaments` | Turnuva; lig, seri, tier, bölge, tarih ve durum bilgisiyle. |
| `Matches`, `MatchOpponents` | Maçlar, taraflar ve skorlar. |
| `Streams`, `StreamSnapshots` | Yayın kanalları ve izleyici geçmişi. |
| `ExternalIds` | Yerel kaydın harici sağlayıcıdaki kimliği. |
| `GameViewerSnapshots` | Oyun ve platform bazında izleyici zaman serisi (grafikler). |
| `StreamDailyStats` | Yayın başına günlük özet (izleyici-saat, ortalama, tepe); haftalık yayıncı raporu buradan hesaplanır. |
| `FavoriteTeams`, `Notifications` | Üyelerin favori takımları ve site içi bildirimleri. |
| `PushSubscriptions` | Web Push aboneliği veren tarayıcılar (uç adresi ve anahtarlar). |
| `Communities`, `CommunityMembers`, `Posts`, `PostFollows`, `PostLikes`, `Comments`, `CommentLikes` | Topluluk, konular, takip, beğeni ve yorumlar. |
| `Polls`, `PollOptions`, `PollVotes` | Konulardaki anket ve oylamalar. |
| `Reports`, `RoleAudits`, `ContactMessages` | Raporlanan içerik, rol değişikliği denetim kaydı, iletişim mesajları ve editör başvuruları. |
| `NewsArticles` | Toplanan haberler: kaynak bağlantısı, Türkçe başlık, özet, öne çıkanlar, etiketler, oyun. |
| `Predictions`, `PointTransactions` | Tahmin ligi tahminleri ve puan defteri (her puan hareketi nedeniyle). |
| `WatchParties`, `WatchMessages`, `WatchPresences`, `WatchReminders`, `WatchPredictions`, `WatchPredictionPicks` | Ortak yayınlar: yayın, sohbet mesajları, izleme süresi, hatırlatmalar, mini tahminler ve seçimler. |
| `FeaturedEvents` | Yöneticinin ana sayfada ve Etkinlikler sayfasında öne çıkardığı etkinlikler (tür, hedef, sıra, gösterim aralığı). |
| `Squads`, `SquadMembers`, `SquadInvites` | Arena takımları, oyuncular (oyun içi adla) ve davet / katılma istekleri. |
| `GameAccounts`, `LfgPosts` | Üyenin oyun başına oyun içi adı ve takım bul ilanları. |
| `ArenaTournaments`, `ArenaEntries`, `ArenaEntryPlayers` | Arena turnuvaları, kayıtlı takımlar (yedek liste dahil) ve turnuva kadroları. |
| `ArenaMatches`, `ArenaScoreReports` | Turnuva ağacındaki maçlar (üst/alt ağaç ya da büyük final, tur, sıra, kazanan ve kaybedenin gideceği maç, skor, itiraz, yönetici kararı, check-in) ve kaptanların skor bildirimleri. |
| `ArenaPredictions` | Seyirci tahminleri: maç, üye, seçilen takım, sonuç ve verilen puan. |
| `ArenaVetoSteps` | Harita seçimi adımları: yasak, seçim, taraf ve son harita; süre dolunca sistemin seçtikleri işaretli. |

Tüm tarihler veritabanında **UTC** saklanır, sayfalarda **Türkiye saatine** çevrilerek gösterilir.

## Klasör yapısı

```
ESPORTSNews/
├─ Controllers/
│  ├─ Api/EsportsApiController.cs     JSON API (/api/v1)
│  ├─ HomeController.cs               ana sayfa
│  ├─ LiveController.cs               /Canli (React panosu)
│  ├─ GamesController.cs              /Games, /Games/Details/{slug}
│  ├─ TeamsController.cs              /Teams, /Teams/Details/{id}
│  ├─ TournamentController.cs         /Tournament
│  ├─ SearchController.cs             /Search
│  ├─ NewsController.cs               /News
│  ├─ CommunityController.cs          /Community (konular, yorumlar, anketler)
│  ├─ EventsController.cs             /Etkinlikler (etkinlikler merkezi)
│  ├─ WatchPartyController.cs         /OrtakYayin (ortak yayınlar)
│  ├─ PickemController.cs             /Tahmin (tahmin ligi)
│  ├─ ReportController.cs             /Rapor (haftalık yayıncı raporu)
│  ├─ FavoritesController.cs, NotificationsController.cs, PushController.cs
│  ├─ SidebarController.cs            /Sidebar (kenar çubuğu yenileme)
│  ├─ ContactController.cs, AdminController.cs, AccountController.cs, AboutController.cs
├─ Data/AppDbContext.cs               EF Core bağlamı ve tablo yapılandırması
├─ Migrations/                        veritabanı migration'ları
├─ Models/
│  ├─ Esports/                        oyun, takım, kadro, turnuva, maç, yayın, favori, bildirim
│  ├─ Community/                      topluluk, konu, yorum, anket, rapor, rol denetimi, iletişim
│  ├─ News/  Pickem/  Reports/        haber, tahmin ve puan, günlük yayın özeti ve push aboneliği
│  └─ User.cs
├─ Services/
│  ├─ Esports/
│  │  ├─ Providers/                   IEsportsDataProvider + PandaScoreProvider
│  │  ├─ Streams/                     Twitch/Kick istemcileri, yayın toplayıcı ve işçisi
│  │  ├─ EsportsSyncService.cs        sağlayıcı verisini veritabanına yazar
│  │  ├─ EsportsSyncWorker.cs         zamanlanmış arka plan işi
│  │  ├─ EsportsQueryService.cs       sayfa ve API sorguları
│  │  ├─ EsportsSearchService.cs      birleşik arama ve eşleşme nedeni
│  │  └─ EsportsSeeder.cs             oyun kataloğu ve başlangıç verisi
│  ├─ Live/                           SignalR hub'ı, oturumdaki kullanıcı, maç bildirimleri
│  ├─ Community/                      topluluk, içerik biçimlendirme (Markdig + HtmlSanitizer), otomatik maç konuları
│  ├─ News/                           RSS okuyucu, Claude özetleyici, haber işçisi
│  ├─ Pickem/                         tahmin, puanlama, liderlik, hatırlatma
│  ├─ Reports/                        haftalık yayıncı raporu ve dil/ülke eşlemesi
│  ├─ Push/                           Web Push gönderimi ve VAPID anahtarları
│  ├─ Layout/SidebarService.cs        kenar çubuğu verisi (30 sn önbellek)
│  ├─ Security/RoleSecurity.cs        HMAC imzalı roller ve ilk süper admin kurulumu
│  ├─ Contact/                        iletişim formu
│  ├─ I18n/                           dil ara katmanı, çeviri deposu, T/L çeviri yardımcıları, i18n aracı
│  └─ UserService.cs
├─ ViewComponents/                    SidebarViewComponent (her sayfadaki kenar çubuğu)
├─ Resources/i18n/                    dil dosyaları (en.json...); anahtar Türkçe metnin kendisi
├─ Views/                             Razor sayfaları (Shared: _Layout, _MatchRow, _NewsCard, Components/Sidebar)
├─ wwwroot/
│  ├─ css/                            theme (renk sistemi), esports, motion, sidebar
│  ├─ js/                             live (SignalR), motion, sidebar, viewer-chart, pwa, region
│  ├─ islands/                        derlenmiş React adacıkları (ClientApp'ten üretilir, elle düzenlenmez)
│  ├─ manifest.webmanifest, sw.js, offline.html   PWA
│  └─ images/                         logolar, oyun kapakları, PWA ikonları
├─ appsettings.json                   ortak ayarlar
├─ appsettings.Local.example.json     gizli/yerel ayar şablonu (asıl dosya .gitignore'da)
└─ Program.cs                         servis kayıtları ve uygulama başlangıcı

ClientApp/                            React + Vite kaynakları (npm run build -> ESPORTSNews/wwwroot/islands)
├─ src/shared/                        API yardımcıları ve ortak hook'lar (canlı yenileme, sayaç, geri sayım)
└─ src/live-board/                    canlı maç panosu adacığı
docs/screenshots/                     README görselleri (açıklamalar: IMAGES.md)
```

## Kurulum

### Gereksinimler

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- SQL Server (Express, Developer ya da LocalDB yeterli)
- İsteğe bağlı: Visual Studio 2022 veya VS Code
- İsteğe bağlı: EF Core komut satırı aracı → `dotnet tool install --global dotnet-ef --version 9.0.0`

### Adımlar

1. **Yerel ayar dosyasını oluşturun.** Makineye özel ve gizli bilgiler (SQL Server adı, veritabanı adı,
   API anahtarları) repoya girmez; `ESPORTSNews/appsettings.Local.json` dosyasında tutulur ve bu dosya
   `.gitignore`'dadır. Şablonu kopyalayın:

   ```bash
   cd ESPORTSNews
   copy appsettings.Local.example.json appsettings.Local.json   # Windows
   cp appsettings.Local.example.json appsettings.Local.json     # macOS / Linux
   ```

   Ardından `appsettings.Local.json` içindeki değerleri kendi ortamınıza göre doldurun:

   ```json
   {
     "ConnectionStrings": {
       "DefaultConnection": "Data Source=SUNUCU_ADI;Initial Catalog=VERITABANI_ADI;Integrated Security=True;Trust Server Certificate=True"
     },
     "PandaScore": {
       "ApiKey": "PANDASCORE_TOKEN"
     },
     "Twitch": { "ClientId": "TWITCH_CLIENT_ID", "ClientSecret": "TWITCH_CLIENT_SECRET" },
     "Kick": { "ClientId": "KICK_CLIENT_ID", "ClientSecret": "KICK_CLIENT_SECRET" },
     "Anthropic": { "ApiKey": "" }
   }
   ```

   Kullanmadığınız bölümleri (ör. Twitch/Kick) silebilir ya da boş bırakabilirsiniz; o servis devreye girmez.

   Bağlantı cümlesi örnekleri:

   ```jsonc
   // Windows kimlik doğrulaması
   "Data Source=SUNUCU_ADI;Initial Catalog=VERITABANI_ADI;Integrated Security=True;Trust Server Certificate=True"
   // LocalDB
   "Server=(localdb)\\MSSQLLocalDB;Database=VERITABANI_ADI;Trusted_Connection=True"
   // SQL kullanıcı adı / şifre
   "Server=SUNUCU_ADI,1433;Database=VERITABANI_ADI;User Id=KULLANICI;Password=...;TrustServerCertificate=True"
   ```

2. **PandaScore API anahtarı alın (isteğe bağlı ama önerilir).** https://app.pandascore.co adresinde ücretsiz hesap
   açın ve token'ı `appsettings.Local.json` içindeki `PandaScore:ApiKey` alanına yazın. Anahtar yoksa site
   başlangıç verisiyle çalışır, senkron servisi devreye girmez.

3. **Twitch ve Kick uygulaması oluşturun (isteğe bağlı, canlı izleyici sayıları için).**
   - **Twitch:** https://dev.twitch.tv/console/apps adresinde "Register Your Application" deyin. OAuth Redirect URL
     olarak `http://localhost` yazmanız yeterli, kategori "Website Integration". Oluşan **Client ID** ve
     **New Secret** ile alınan değeri `Twitch:ClientId` ve `Twitch:ClientSecret` alanlarına yazın.
   - **Kick:** https://kick.com/settings/developer adresinden bir uygulama oluşturun (hesapta iki adımlı doğrulama
     açık olmalı). **Client ID** ve **Client Secret** değerlerini `Kick:ClientId` ve `Kick:ClientSecret` alanlarına yazın.

   İkisi de sadece "app access token" (client credentials) kullanır; kullanıcı girişi gerekmez. Anahtar girilmeyen
   platform atlanır ve konsola bir uyarı düşer.

   **Anthropic API anahtarı (isteğe bağlı, Türkçe haber özetleri için).** https://platform.claude.com adresinde
   hesap açıp bir API anahtarı oluşturun ve `Anthropic:ApiKey` alanına (ya da `ANTHROPIC_API_KEY` ortam değişkenine)
   yazın. Anahtar yoksa haberler yine toplanır ama akıştaki İngilizce başlık ve kısa metinle gösterilir.

4. **Uygulamayı çalıştırın.**

   ```bash
   cd ESPORTSNews
   dotnet run
   ```

   ya da Visual Studio'da `ESPORTSNews.sln` dosyasını açıp **F5**. Varsayılan adresler:
   `http://localhost:5054` ve `https://localhost:7080`.

   Development ortamında uygulama açılırken migration'ları kendisi uygular ve veritabanı boşsa başlangıç verisini
   (oyunlar, takımlar, örnek turnuvalar) ekler. Elle uygulamak isterseniz:

   ```bash
   dotnet ef database update
   ```

5. **Kontrol edin.** `/Games`, `/Teams`, `/Tournament` sayfalarını ve `/swagger` adresini açın. PandaScore anahtarı
   girdiyseniz birkaç saniye içinde konsolda `PandaScore: Counter-Strike 2 senkronlandı (...)` satırlarını görürsünüz.
   Twitch/Kick anahtarları girildiyse yaklaşık 15 saniye sonra `Twitch: N canlı yayın işlendi, M yayın maçlara bağlı.`
   satırları gelir ve ana sayfadaki "anlık izleyici" sayacı dolar.
6. **Süper admin olun.** Sitede kayıt olup giriş yapın. Hiç süper admin yokken uygulama açılışta konsola
   `Süper admin yok. Kurulum kodu: XXXXXXXXXXXX` yazar; `/Admin/Kurulum` sayfasında bu kodu girin. Diğer rolleri
   (Admin, Moderatör) `/Admin/Users` sayfasından verirsiniz.

### Arayüz adacıkları (isteğe bağlı)

Derlenmiş React dosyaları depoda olduğu için uygulamayı çalıştırmak için Node.js gerekmez.
Sadece `ClientApp/src` altındaki React kodunu değiştirdiğinde yeniden derle (Node.js 20+):

```bash
cd ClientApp
npm install
npm run build     # ESPORTSNews/wwwroot/islands altına yazar
npm run dev       # değişiklikleri izleyip her kayıtta yeniden derler
```

## Yapılandırma

Ayarlar şu sırayla okunur, sonraki öncekini ezer: `appsettings.json` → `appsettings.{Ortam}.json` → user-secrets →
`appsettings.Local.json` → ortam değişkenleri. Gizli ve makineye özel değerler sadece `appsettings.Local.json`'da
(ya da sunucuda ortam değişkenlerinde) tutulmalıdır.
Ortam değişkeninde iki nokta yerine çift alt çizgi kullanılır (ör. `PandaScore__ApiKey`).

| Anahtar | Varsayılan | Açıklama |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | (zorunlu, `appsettings.Local.json`) | SQL Server bağlantı cümlesi |
| `PandaScore:ApiKey` | boş (`appsettings.Local.json`) | PandaScore token'ı. Boşsa senkron çalışmaz. |
| `PandaScore:BaseUrl` | `https://api.pandascore.co/` | API adresi (test için sahte sunucuya yönlendirilebilir) |
| `PandaScore:PageSize` | `100` | Tek istekte alınan kayıt sayısı (en fazla 100) |
| `EsportsSync:Enabled` | `true` | Arka plan senkronunu açar/kapatır |
| `EsportsSync:MatchIntervalMinutes` | `5` | Maç senkronu aralığı (dakika) |
| `EsportsSync:RosterRefreshHours` | `12` | Kadroların yenilenme aralığı (saat) |
| `EsportsSync:CatalogIntervalHours` | `24` | Takım kataloğunun (büyük turnuvalardaki tüm takımlar) yenilenme aralığı |
| `EsportsSync:CatalogTiers` | `["s","a"]` | Kataloğa alınan turnuva seviyeleri |
| `EsportsSync:MaxCatalogTournaments` | `25` | Oyun başına katalog turunda işlenen en fazla turnuva |
| `EsportsSync:MaxTeamLookups` | `20` | Oyun başına adıyla aranıp eşleştirilen en fazla takım |
| `EsportsSync:PinnedTeams` | `["cs2:Aurora Gaming"]` | Maçı ya da S/A turnuvası olmasa da her katalog turunda PandaScore'dan adıyla çekilen takımlar (`oyun-slug:Takım adı`; akademi/genç takımlar elenir) |
| `Twitch:ClientId` / `Twitch:ClientSecret` | boş (`appsettings.Local.json`) | Twitch uygulama bilgileri. Boşsa Twitch atlanır. |
| `Kick:ClientId` / `Kick:ClientSecret` | boş (`appsettings.Local.json`) | Kick uygulama bilgileri. Boşsa Kick atlanır. |
| `LiveStreams:Enabled` | `true` | Yayın toplayıcıyı açar/kapatır |
| `LiveStreams:IntervalSeconds` | `60` | Toplama aralığı (en az 30 sn) |
| `LiveStreams:MaxStreamsPerGame` | `500` | Platform ve oyun başına en fazla çekilecek yayın |
| `LiveStreams:MinViewersToStore` | `50` | Bir maça bağlı olmayan yayınlar bu izleyicinin altındaysa kaydedilmez (toplama yine dahil) |
| `LiveStreams:MatchByTitle` | `true` | Başlığında iki takımın da adı geçen yayınları canlı maça bağlar |
| `LiveStreams:Categories` | cs2, valorant, lol | Oyun slug'ı → Twitch oyun adı / Kick kategori adı |
| `Security:RoleSigningKey` | boş | Rol imzalama anahtarı (base64, en az 32 bayt). Boşsa ilk açılışta `App_Data/role-signing.key` üretilir (git'e girmez). Canlı ortamda ortam değişkeniyle verin; anahtar değişirse tüm roller geçersiz olur |
| `Security:PhoneHashKey` | boş | Telefon numarası özet anahtarı (base64, en az 32 bayt). Boşsa ilk açılışta `App_Data/phone-hash.key` üretilir. Yedekleyin; değişirse kayıtlı numaralarla giriş yapılamaz |
| `News:Feeds` | 4 akış | Haber kaynakları (`Name`, `Url`, isteğe bağlı varsayılan oyun `Game`). RSS 2.0 ve Atom |
| `News:IntervalMinutes` | `30` | Haber toplama aralığı |
| `News:MaxNewPerRun` | `15` | Bir turda özetlenecek en fazla yeni haber (yapay zekâ maliyetini sınırlar) |
| `News:MaxAgeHours` / `News:RetentionDays` | `72` / `90` | Akıştan alınacak en eski haber / veritabanında tutma süresi |
| `News:Ai:Model` | `claude-haiku-5-5` | Özet modeli (hızlı ve düşük maliyetli; daha güçlü model için `claude-opus-5-5`) |
| `News:Ai:Effort` | `low` | Özetleme için düşünme seviyesi (`low`, `medium`, `high`) |
| `Anthropic:ApiKey` | boş (`appsettings.Local.json`) | Claude API anahtarı. Boşsa haber özetleri akıştaki metinden yapılır |
| `Contact:MaxPerHour` | `3` | İletişim formundan saatte gönderilebilecek mesaj (üye başına ya da misafir bağlantısı başına) |
| `Community:BannedWords` | kısa bir liste | Konu ve yorumlarda yıldızlanan kelimeler |
| `Community:MaxCommentsPerMinute` | `5` | Bir üyenin dakikada yazabileceği yorum (moderatörler hariç) |
| `Community:MaxReportsPerDay` | `20` | Bir üyenin günlük rapor sınırı |
| `Pickem:CorrectWinnerPoints` / `Pickem:ExactScorePoints` | `10` / `15` | Kazananı bilme / seri skorunu tam bilme puanı |
| `Pickem:StreakBonusStep` / `Pickem:StreakBonusMax` | `5` / `20` | Her 3'lü doğru tahmin serisinde bonus ve üst sınırı |
| `Pickem:CommentPoints` / `Pickem:CommentDailyCap` | `2` / `10` | Topluluk yorumu puanı ve 24 saatlik üst sınır |
| `Pickem:OpenDaysAhead` | `7` | Tahmine açık maçların en uzak tarihi (gün) |
| `AutoPosts:MatchThreads` / `AutoPosts:MinTier` / `AutoPosts:HoursBefore` | `true` / `b` / `3` | Otomatik maç konuları, en düşük turnuva seviyesi, kaç saat önce açılacağı |
| `AutoPosts:ArenaTournamentThreads` | `true` | Yayımlanan her Arena turnuvası için otomatik topluluk konusu |
| `Pickem:NewAccountWaitHours` | `5` | Yeni hesapların tahmin yapabilmesi için kayıttan sonra geçmesi gereken saat (0 = kısıt yok) |
| `AutoPosts:WeeklyReportLanguages` | `["tr"]` | Her pazartesi "Genel" topluluğunda paylaşılan rapor dilleri |
| `WebPush:PublicKey` / `WebPush:PrivateKey` / `WebPush:Subject` | boş | VAPID anahtarları. Boşsa `App_Data/vapid.json` otomatik üretilir (gitignore'da); canlıda ayarlayın, değişirse abonelikler geçersiz olur. Subject: `mailto:` adresi |
| `LiveStreams:DailyStatRetentionDays` | `180` | Yayıncı raporu için günlük yayın özetlerinin saklanma süresi |
| `Database:MigrateOnStartup` | `false` | Production'da açılışta migration uygulamak için `true` yapın |

## Sayfalar

| Adres | İçerik |
|---|---|
| `/Canli` (`/Live`) | Canlı maç panosu (React): oyun filtresi, sıralama, izleyici dağılımı, grafik, geri sayım |
| `/Tahmin?game=` | Tahmin Ligi: tahmine açık maçlar, puan özeti, haftanın liderleri ve kurallar |
| `/Tahmin/Liderlik?period=week\|month\|all` | Liderlik tablosu (haftalık tablo pazartesi 00:00 TSİ'de sıfırlanır) |
| `/Tahmin/Agac`, `/Tahmin/Agac/{id}` | Turnuva ağacı tahmini: açık ağaçlar, ağaç doldurma, canlı ve sonuç sıralaması |
| `/Tahmin/Tahminlerim` | Üyenin tahminleri, isabet oranı, seri, rozetler ve puan hareketleri |
| `/Admin/Puanlar` | Yönetim: puan düzeltme, tahmin liginden çıkarma, son puan hareketleri |
| `/Rapor?lang=` (`/Report`) | Haftalık yayıncı raporu; dil otomatik (konum izni / tarayıcı dili) ya da elle (`?country=TR` de olur) |
| `/Admin/Rapor` | Yönetim: tüm dillerin haftalık yayıncı karşılaştırması |
| `/Games` | Oyun kataloğu; canlı/yaklaşan maç sayısı, anlık istemci tarafı arama |
| `/Games/Details/{slug}` | Oyunun canlı ve yaklaşan maçları, müsabakadaki takımlar ve kadroları (örn. `/Games/Details/cs2`) |
| `/Teams?game=&q=&page=` | Takım arama ve oyuna göre filtre (örn. `/Teams?game=valorant&q=navi`) |
| `/Teams/Details/{id}` | Takım: oyuncular, koç/ekip, kadro geçmişi (tarihli), organizasyonun diğer takımları, maçlar |
| `/Search?q=&type=&game=` | Birleşik arama. `type`: `All`, `Teams`, `Players`, `Coaches`, `Tournaments`, `Organizations` |
| `/Tournament?game=&status=&q=` | Turnuvalar ve maçları; oyun, durum (`Upcoming`, `Running`, `Finished`) ve metin filtresi |
| `/Arena` | Arena: takımlar, ilanlar ve yakında açılacak topluluk turnuvaları |
| `/Arena/Takimlarim` | Üyenin takımları, gelen davetler ve gönderdiği katılma istekleri (giriş gerekir) |
| `/Arena/Takim/Yeni`, `/Arena/Takim/{id}` | Takım kurma; takım sayfası (kadro, davetler, istekler, kaptan işlemleri) |
| `/Arena/Davet/{token}` | E-postayla gönderilen takım davetinin bağlantısı |
| `/Arena/Hesaplarim` | Oyun hesapları (oyun içi adlar) |
| `/Arena/TakimBul?kind=&game=` | Takım bul panosu: takım arayan oyuncular ve oyuncu arayan takımlar |
| `/Arena/Turnuvalar?game=&prize=&status=` | Arena turnuvaları listesi (oyun, ödül ve duruma göre süzme) |
| `/Arena/Turnuva/{id}/{slug}` | Turnuva sayfası: bilgiler, kurallar, ödül, kayıtlı takımlar, turnuva ağacı, şampiyon |
| `/Arena/Turnuva/{id}/Kayit` | Kaptanın takımıyla kayıt olması ve kadro seçimi (giriş gerekir) |
| `/Arena/Mac/{id}` | Maç sayfası: check-in, harita seçimi, lobi bilgisi, skor bildirme ve onay, itiraz, kadrolar (canlı yenilenir) |
| `/Arena/Sezonlar`, `/Arena/Sezon/{id}` | Aylık sezonlar: sezon sıralaması, sezonun turnuvaları, sezon finali ve şampiyonu |
| `/Admin/Sezonlar` | Yönetim: sezon açma/düzenleme, sonraki ayın sezonu, sezon finalini oluşturma |
| `/Admin/Turnuvalar` | Yönetim: turnuva açma/düzenleme, kaydı açma/kapama, davet, diskalifiye, başlatma, itiraz kararı |
| `/Favorites` | Favori takımlar ve maçları (giriş gerekir) |
| `/Notifications` | Bildirimler; tümünü okundu sayma (giriş gerekir) |
| `/Community?sort=&feed=&q=` | Topluluk akışı. `sort`: `Active`, `New`, `Top`; `feed=joined` üye olunan topluluklar |
| `/Community/{slug}` | Tek topluluk (ör. `/Community/cs2`), katıl/ayrıl |
| `/Etkinlikler` | Etkinlikler merkezi: öne çıkan etkinlikler, etkinlik kartları, yaklaşan takvimi ve katıldıklarım |
| `/OrtakYayin` | Ortak yayınlar: yaklaşan, canlı ve geçmiş yayınlar |
| `/OrtakYayin/{id}/{slug}` | Ortak yayın sayfası: oynatıcı, canlı sohbet, maç skoru ve mini tahminler |
| `/Admin/OrtakYayinlar` | Yönetim: ortak yayın oluşturma, yayınlama, iptal ve mini tahmin yönetimi |
| `/Admin/OneCikanlar` | Yönetim: öne çıkan etkinlikleri seçme, sıralama, açma/kapama ve gösterim aralığı |
| `/Quiz`, `/Quiz/{id}/{slug}` | Quiz geceleri: yaklaşan, canlı ve geçmiş quizler; canlı yarışma, sıralama ve sonuçlar |
| `/Admin/Quiz` | Yönetim: quiz ve soru hazırlama, toplu soru ekleme, yayınlama, iptal |
| `/Klipler?sort=&game=` | Haftanın klibi: bu haftanın klipleri, paylaşma ve oy verme (paylaşma ve oy için giriş gerekir) |
| `/Klipler/Gecmis`, `/Klipler/{id}` | Geçmiş haftaların kazananları; tek klip sayfası |
| `/Community/Post/{id}` | Konu, anket, yorumlar ve yanıtlar |
| `/Community/New` | Yeni konu (Moderatör ve üstü) |
| `/Contact` | İletişim formu; `?type=EditorApplication` editör başvurusu |
| `/News?game=&tag=&q=` | Haberler: oyun, etiket ve arama filtresi |
| `/News/{id}/{slug}` | Haber: özet, öne çıkanlar, etiketler, kaynak bağlantısı ve ilgili haberler |
| `/Admin` | Raporlar, mesajlar ve başvurular, üyeler (Admin ve üstü; rol verme, başvuru onayı ve topluluklar Süper Admin) |
| `/Admin/Kurulum` | İlk süper admin kurulumu (yalnızca hiç süper admin yokken açılır, konsoldaki tek kullanımlık kodla) |
| `/Sidebar` | Yalnızca kenar çubuğunun içeriği (HTML); sayfa canlı veri değişince bununla yeniler |
| `/hubs/live` | SignalR kanalı: `liveUpdated` (herkese) ve `notification` (yalnızca ilgili kullanıcıya) olayları |

## API

Development ortamında etkileşimli belgeler `/swagger` adresindedir. Tüm uçlar `GET`'tir ve JSON döner.

| Uç | Parametreler | Açıklama |
|---|---|---|
| `/api/v1/news` | `game`, `tag`, `q`, `take` | Son haberler: Türkçe başlık, özet, öne çıkanlar, etiketler, kaynak |
| `/api/v1/search` | `q`, `type`, `game`, `take` | Takım, oyuncu, koç, turnuva ve organizasyonlarda ortak arama |
| `/api/v1/games` | | Oyunlar, takım ve maç sayılarıyla |
| `/api/v1/games/{slug}/teams` | | Oyunda müsabakadaki takımlar + güncel kadrolar |
| `/api/v1/teams` | `game`, `q`, `page`, `pageSize` | Takım arama |
| `/api/v1/teams/{id}` | | Takım, kadro, organizasyon ve son 20 maç |
| `/api/v1/organizations/{slug}` | | Organizasyonun tüm oyunlardaki takımları ve kadroları |
| `/api/v1/tournaments` | `game`, `status`, `q` | Turnuvalar ve maçları |
| `/api/v1/matches` | `game`, `status`, `take` | Maçlar, yayın linkleri ve canlı maçlarda izleyici toplamı |
| `/api/v1/matches/{id}/streams` | | Maçın yayınları, izleyici sayıları ve platform toplamları |
| `/api/v1/live` | | Şu an canlı maçlar izleyiciye göre sıralı, toplam ve platform kırılımı |
| `/api/v1/matches/{id}/viewers` | `hours` (1-168) | Maçın izleyici geçmişi (platform kırılımıyla) ve tepe izleyici |
| `/api/v1/games/{slug}/viewers` | `hours` (1-168), `top` | Oyunun anlık izleyicisi, en popüler yayınlar ve dakikalık izleyici geçmişi |

`status` değerleri: maçlar için `Upcoming`, `Live`, `Finished`, `Canceled`, `Postponed`; turnuvalar için
`Upcoming`, `Running`, `Finished`.

### Örnekler

```bash
# Şu an canlı CS2 maçları ve yayın linkleri
curl "https://localhost:7080/api/v1/matches?game=cs2&status=Live"

# NAVI organizasyonunun tüm oyunlardaki kadroları
curl "https://localhost:7080/api/v1/organizations/natus-vincere"
```

Örnek yanıt (`/api/v1/matches?status=Live`, test verisiyle):

```json
[
  {
    "match": {
      "id": 9,
      "name": "EF vs NAVI",
      "status": "Live",
      "bestOf": 3,
      "beginAt": "2026-12-08T19:02:38Z",
      "opponents": [
        { "teamId": 1, "name": "Eternal Fire", "score": 1 },
        { "teamId": 6, "name": "Natus Vincere", "score": 0 }
      ]
    },
    "tournament": { "id": 3, "displayName": "BLAST Premier World Final 2026 Playoffs", "game": "cs2" },
    "streams": [
      { "platform": "Twitch", "channel": "blastpremier", "url": "https://www.twitch.tv/blastpremier", "language": "en", "isOfficial": true },
      { "platform": "Kick", "channel": "turkcecs", "url": "https://kick.com/turkcecs", "language": "tr", "isOfficial": false }
    ]
  }
]
```

## Veri senkronu nasıl çalışır?

Her turda (varsayılan 5 dakika), `PandaScoreSlug` alanı dolu olan her oyun için:

1. `/{oyun}/matches/running`, `/upcoming` ve `/past` uçlarından maçlar çekilir.
2. Her maç için turnuva, takımlar, maç, skorlar ve yayın linkleri veritabanına **upsert** edilir. Kayıt daha önce
   görülmüşse `ExternalId` ile bulunur ve güncellenir; görülmemişse oluşturulur.
3. Başlangıç verisindeki bir takımla aynı isimde gelen takım (ör. "Eternal Fire"), yeni kayıt açılmadan mevcut
   kayda bağlanır.
4. Turnuva durumları (yaklaşan / devam ediyor / bitti) maçlara ve tarihlere göre yeniden hesaplanır.
5. Bu turda görülen ve kadrosu `RosterRefreshHours` süresinden eski olan takımların kadroları `/{oyun}/teams`
   ucundan yenilenir. Listeden çıkan oyuncular silinmez, `EndDate` alarak "eski kadro"ya geçer.

**Takım kataloğu (günde bir):** Son maçlarda görünmeyen büyük takımların da sitede olması için devam eden ve
yaklaşan S/A seviye turnuvaların katılımcıları (`/tournaments/{id}/rosters`) kadrolarıyla eklenir. Hiçbir kaynağa
bağlı olmayan yerel takımlar (ör. başlangıç verisi) `/{oyun}/teams?search[name]=` ile adıyla aranıp eşleştirilir ve
kadroları çekilir.

**İstek bütçesi:** 10 oyun × 3 istek × 12 tur ≈ saatte 360 istek + kadro yenilemeleri + günde bir takım kataloğu. Ücretsiz plan saatte 1.000
istek verdiği için oyun sayısını artırmak mümkündür. Limit aşılırsa (HTTP 429) o tur atlanır ve log'a yazılır.

## Canlı yayın toplayıcı nasıl çalışır?

Her turda (varsayılan 60 saniye), anahtarı girilmiş her platform (Twitch, Kick) ve `LiveStreams:Categories`
listesindeki her oyun için:

1. Kategori kimliği bulunur (Twitch `GET /helix/games?name=`, Kick `GET /public/v2/categories?name=`) ve
   `Games.TwitchGameId` / `Games.KickCategoryId` alanına yazılır; sonraki turlarda tekrar sorulmaz.
2. Kategorideki canlı yayınlar sayfa sayfa çekilir (Twitch `GET /helix/streams?game_id=`, Kick
   `GET /public/v2/livestreams?category_id=`).
3. Oyunun o platformdaki toplam izleyicisi ve yayın sayısı `GameViewerSnapshots` tablosuna yazılır.
4. Yayınlar `Streams` tablosuna upsert edilir. PandaScore'un verdiği resmi yayın linkleri zaten maça bağlıdır
   (`LinkSource = Provider`). Diğer yayınlarda başlıkta canlı bir maçın **iki takımının da** adı, kısaltması ya da
   takma adı geçiyorsa ve bu tek bir maça uyuyorsa yayın o maça bağlanır (`LinkSource = TitleMatch`).
5. Kategori taramasında görünmeyen ama canlı bir maça bağlı kanallar ayrıca kanal adıyla sorgulanır (yayıncı
   kategoriyi yanlış seçmiş olabilir).
6. Bu turda görülmeyen yayınlar `IsLive = false` olur. Maça bağlı canlı yayınlar için `StreamSnapshots` tablosuna
   izleyici kaydı düşer.

Siteye gösterilen izleyici sayıları son 10 dakikadaki en güncel ölçümdür. Token'lar 5 dakika kala yenilenir, 401
dönerse bir kez yeniden alınır. İki platformun da ücretsiz API limitleri dakikalık turlar için fazlasıyla yeterlidir.

## Arama nasıl çalışır?

`EsportsSearchService` takım adı, kısaltma, takma ad (`SearchAliases`), organizasyon, güncel kadrodaki oyuncu, kişi
takma adı ve gerçek adı, turnuva/lig/seri adı ve oyun adında arar. Sonuçlar tam eşleşme, baştan eşleşme, kelime başı
ve içinde geçme sırasıyla sıralanır. LocalDB Full-Text Search desteklemediği için LIKE tabanlıdır; veri büyüdüğünde
SQL Server Full-Text ya da Meilisearch'e geçmek Faz 4'te planlanmıştır.

## Yeni bir oyun ya da veri kaynağı eklemek

**Senkronlanan oyun eklemek:** `Games` tablosunda ilgili oyunun `PandaScoreSlug` alanını PandaScore'daki URL
önekiyle doldurun (ör. `csgo`, `valorant`, `lol`, `dota2`; diğer oyunlar için
[PandaScore belgelerine](https://developers.pandascore.co) bakın).

```sql
UPDATE Games SET PandaScoreSlug = 'dota2' WHERE Slug = 'dota2';
```

Her yeni oyun saatte yaklaşık 36 istek ekler.

**Yeni veri kaynağı eklemek:**

1. `Services/Esports/Providers/` altında `IEsportsDataProvider` arayüzünü uygulayan bir sınıf yazın.
2. Gerekirse `DataProvider` enum'una yeni bir değer ekleyin.
3. `Program.cs` içinde kaydedin:

   ```csharp
   builder.Services.AddHttpClient<YeniProvider>();
   builder.Services.AddTransient<IEsportsDataProvider>(sp => sp.GetRequiredService<YeniProvider>());
   ```

Senkron servisi kayıtlı ve yapılandırılmış tüm sağlayıcıları sırayla çalıştırır; başka bir değişiklik gerekmez.

## Çok dilli site

![Dil menüsü](docs/screenshots/28-dil-menusu.png)

**Nasıl çalışır?**

- Türkçe kök adreste kalır (`/Tahmin`). Diğer diller adres önekiyle açılır (`/en/Tahmin`). `LanguageMiddleware` öneki
  `PathBase`'e taşır; bu yüzden `asp-*`, `Url.Action` ve `~/` ile yazılan tüm bağlantılar dili kendiliğinden korur.
- Öneksiz bir sayfaya gelen ziyaretçi için dil şu sırayla seçilir: dil menüsündeki seçim (`es-lang` çerezi, 1 yıl),
  tarayıcının `Accept-Language` başlığı, o dil sitede yoksa İngilizce. Tarayıcı dili hiç göndermeyen istemciler
  (arama motoru botları) Türkçe sayfayı görür. API, SignalR, push ve statik dosyalar yönlendirilmez.
- Her sayfada `hreflang` bağlantıları ve `<html lang>` vardır; arama motorları her dili ayrı sayfa olarak tanır.
- Bir üye giriş yaptığında ya da dil menüsünden seçim yaptığında dili `Users.PreferredLanguage` alanına yazılır.
  Maç başladı/bitti, tahmin sonucu, hatırlatma, yanıt ve rol bildirimleri (ve aynı metinle giden push) bu dille oluşturulur.
- Yönetim sayfaları Türkçe kalır.

**Çeviri dosyaları:** `Resources/i18n/{dil}.json`. Anahtar, Türkçe metnin kendisidir; Türkçe için dosya yoktur.
Bir dilin dosyası varsa o dil menüde görünür ve adresi açılır. Çevirisi eksik metin Türkçe gösterilir, sayfa bozulmaz.

**Yeni özellik eklerken metinler nasıl yazılır?**

| Nerede | Nasıl |
|---|---|
| Razor görünümü | `@T["Canlı maçlar"]`, değişkenli: `@T["{0} izleyici", sayi]`, HTML içeren sabit metin: `@T.Html("... <strong>{0}</strong>", x)` |
| Denetleyici ve servis (istek içinde) | `L.T("Maç bulunamadı.")` |
| Bildirim, push (alıcının diliyle) | `L.For(user.PreferredLanguage, "Maç başladı: {0}", vs)` |
| Veritabanına Türkçe yazılan sabit adlar | `L.Key("Taktiksel Nişancı")` ile işaretle, görünümde `@T[...]` ile göster |
| JavaScript ve React adacıkları | `esT('Yaklaşan maç bilgisi yok.')` (React: `window.esT(...)`); sözlük sayfaya `window.ES.dict` olarak gömülür |
| JavaScript'te site içi bağlantı | `window.ES.base + '/Teams/...'` (dil önekini korur) |

Sonra araç çalıştırılır (`ESPORTSNews` klasöründe):

```bash
dotnet run -- i18n sync          # koddaki yeni metinleri tüm dil dosyalarına boş olarak ekler, kullanılmayanları siler
dotnet run -- i18n translate     # boş olanları Claude ile çevirir (Anthropic:ApiKey gerekir), "_unreviewed" olarak işaretler
dotnet run -- i18n check         # eksik çeviri varsa hata koduyla çıkar (CI'da kullanılabilir)
```

Anahtar yoksa `translate` çalışmaz; boş değerler elle de doldurulabilir. `_unreviewed` listesindeki metinler bir
insan tarafından kontrol edildikten sonra listeden silinir.

**Etkin diller:** tr, en, ru, pt (Brezilya), es, fr, de, pl, uk, ja, zh (Basitleştirilmiş). Japonca ve Çince sayfalarda
yazı tipi sistemdeki CJK yazı tipine düşer (`theme.css`, `html:lang(ja|zh)`).

**Yeni dil eklemek:** dili `Services/I18n/SiteLanguages.cs` listesine ekleyin (kod, kültür, yerel ad, Türkçe ad),
sonra `dotnet run -- i18n add <kod>` boş dosyayı oluşturur, `i18n translate <kod>` doldurur. Dosya eklendiği anda dil
menüde görünür.

![Japonca ana sayfa](docs/screenshots/30-japonca-anasayfa.png)

![İngilizce canlı maç panosu](docs/screenshots/29-ingilizce-canli.png)

## Veri kaynakları ve lisans

| Kaynak | Durum | Not |
|---|---|---|
| PandaScore | Kullanılıyor | Ücretsiz plan: fikstür, sonuç, takım ve oyuncu bilgisi, 1.000 istek/saat. Canlı skor ve detaylı istatistik ücretli. |
| Liquipedia | Kullanılmıyor | Liquipedia kullanılmasından vazgeçildi (v0.7); entegrasyon kaldırıldı, veri çekilmez. |
| Twitch Helix | Faz 2 | `Get Streams` ile oyun bazında canlı yayın ve izleyici sayısı. Uygulama kaydı gerekir. |
| Kick Public API | Faz 2 | `/public/v2/livestreams` ile kategori bazında canlı yayınlar. Uygulama kaydı gerekir. |
| E-spor haber RSS akışları | Kullanılıyor | Dot Esports, Esports Insider, Dexerto, Esports.gg (ayardan değiştirilebilir). Yalnızca başlık, kısa metin ve bağlantı okunur; tam metin saklanmaz, her haber kaynağına bağlanır. |
| Claude API (Anthropic) | İsteğe bağlı | Haberlerin Türkçe özeti ve etiketleri. Kullanım başına ücretli. |
| HLTV | Kullanılmıyor | Resmi API'si yok ve kullanım koşulları veri çekmeyi (scraping) yasaklıyor. Sadece dış link verilebilir. |

Ayrıntılı değerlendirme proje sahibindeki strateji dokümanında (`STRATEJI.md`) yer alır; bu dosya bilinçli olarak
repoya dahil edilmez (`.gitignore`).

## Güvenlik

- Şifreler ASP.NET Core `PasswordHasher` (PBKDF2) ile hash'lenir, düz metin saklanmaz.
- Eski sürümden kalan düz metin şifreli hesaplar, ilk başarılı girişte otomatik olarak hash'e çevrilir.
- Telefon numaraları gizli anahtarlı HMAC-SHA256 özeti olarak saklanır (`Users.PhoneHash`). Eski kayıtlardaki düz metin
  numaralar uygulama açılışında özete çevrilip silinir. Anahtar `Security:PhoneHashKey`, boşsa `App_Data/phone-hash.key`.
  **Bu anahtarı yedekleyin:** kaybolursa telefonla giriş çalışmaz (e-posta ve kullanıcı adıyla giriş etkilenmez).
- Giriş, kayıt ve çıkış formları anti-forgery token ile korunur; çıkış yalnızca POST ile yapılır. Dönüş adresi yalnızca
  site içi olabilir (açık yönlendirme yok).
- Sunucu adı, veritabanı adı, şifreler ve API anahtarları yalnızca `appsettings.Local.json` (geliştirme) ya da
  ortam değişkenleri (sunucu) ile verilir. Bu dosya `.gitignore`'dadır; `appsettings.json` içine gizli bilgi
  yazılmamalıdır.
- Kullanıcı adı ve e-posta veritabanında benzersizdir.
- Topluluk içeriği Markdown olarak saklanır; gösterilirken ham HTML kapalı Markdig ile çevrilip HtmlSanitizer'dan
  geçirilir (yalnızca `http`/`https` bağlantılar, `rel="nofollow ugc"`). Tüm form işlemleri anti-forgery token'lıdır.
- Yetki kontrolleri sunucudadır: konu açma Moderatör, gizleme/kilitleme/susturma ve başvuru inceleme Admin, rol
  verme Süper Admin ister.
- Yönetici adları yapılandırma dosyasında tutulmaz. Rol, kullanıcı kimliği ve kullanıcı adıyla birlikte sunucudaki gizli
  anahtarla HMAC-SHA256 imzalanır; imza tutmazsa yetki verilmez. İlk süper admin, açılışta sunucu konsoluna yazılan
  tek kullanımlık kodla `/Admin/Kurulum` sayfasından atanır (5 hatalı denemede kod yenilenir).
- İletişim formunda gönderenin IP adresi saklanmaz; hız sınırı için yalnızca anahtarlı özeti tutulur.

## Yol haritası

| Faz | Kapsam | Durum |
|---|---|---|
| 0 | Şifre hash'leme, yapılandırma temizliği, Swagger | ✅ Tamamlandı |
| 1 | Veri modeli, PandaScore senkronu, veritabanına bağlı sayfalar ve API | ✅ Tamamlandı |
| 2 | Twitch + Kick canlı yayın toplayıcı, maç eşleştirme, izleyici toplamı, "Şu an canlı" bölümü | ✅ Tamamlandı |
| 3 | Birleşik arama sayfası ve API, örnek verinin temizlenmesi (Liquipedia entegrasyonu v0.7'de kaldırıldı) | ✅ Tamamlandı |
| 4 | SignalR canlı güncelleme, izleyici grafikleri, favori takımlar ve bildirimler | ✅ Tamamlandı |
| 5 | Topluluk: editör konuları, üye takibi ve yorumları, anket ve oylamalar, moderasyon | ✅ Tamamlandı |
| 6 | Animasyon ve UX cilası: sayfa geçişleri, beliren kartlar, iskelet yükleyiciler, sayaçlar | ✅ Tamamlandı |
| 7 | React + Vite adacıkları: canlı maç panosu (`/Canli`) | ✅ Tamamlandı |
| 8 | Pick'em tahmin ligi, liderlik tablosu ve sadakat puanları (para yatırma ya da bahis yok) | ✅ Tamamlandı |
| 9 | Otomatik maç konuları, PWA bildirimleri, bölgeye göre haftalık yayıncı raporu | ✅ Tamamlandı |
| 9b | Sol kenar çubuğu: canlı maç logoları, takımlar, oyunlar, turnuvalar (aç/kapa) | ✅ Tamamlandı |
| 9c | Çok dilli site: altyapı, Türkçe ve İngilizce | ✅ Tamamlandı |
| 9c-2 | Diğer diller: Rusça, Portekizce, İspanyolca, Fransızca, Almanca, Lehçe, Ukraynaca, Japonca, Çince | ✅ Tamamlandı |
| 9c-3 | Çok dilli haber özetleri (Claude API anahtarı girilince) | Sırada |
| 10a | Arena (v0.9'a dahil): site takımları, davetler, oyun hesapları, takım bul panosu | ✅ Tamamlandı |
| 10b | Arena turnuvaları: yönetici turnuva açar, takımla kayıt, tek eleme ağacı, maç sayfası, skor bildirme ve itiraz | ✅ Tamamlandı |
| 10c | Check-in, harita seçimi (yasakla/seç, taraf), süre sayacı, maç ve turnuva sayfasının canlı güncellenmesi | ✅ Tamamlandı |
| 10d | Turnuva puanları, ücretli seyirci tahminleri, yeni hesap kısıtı, rozetler, otomatik topluluk konusu, ana sayfa ve kenar çubuğu | ✅ Tamamlandı |
| 10e | Çift eleme ✅, grup aşaması ✅, EA SPORTS FC: tek kişilik kayıt ve gol skoru ✅, LoL taraf seçimi ve fearless draft ✅, battle royale (Warzone / PUBG MOBILE) ✅, Discord duyuruları ✅ | Tamamlandı |
| 11a | Etkinlikler: turnuva ağacı tahmini ✅, aylık sezon ✅, haftanın klibi ✅, quiz geceleri ✅, etkinlikler merkezi ve öne çıkanlar ✅, ortak yayınlar ve mini tahminler ✅ | ✅ Tamamlandı |
| 11b | Topluluk araçları: herkese açık profil, çoklu hesap önlemi, takım sıralaması (ELO), haftalık otomatik kupa, rozet bildirimi | Planlandı |
| 12 | Yayına hazırlık: hosting, e-posta, hata takibi, KVKK, SEO; canlıya çıkış v1.0 | Planlandı |

## Sorun giderme

| Belirti | Olası neden ve çözüm |
|---|---|
| `ConnectionStrings:DefaultConnection tanımlı değil` | `appsettings.Local.json` yok ya da bağlantı cümlesi eksik. Şablondan kopyalayıp doldurun. |
| Açılışta SQL bağlantı hatası | SQL Server çalışmıyor ya da sunucu adı yanlış. SQL Server Configuration Manager'dan servisi kontrol edin. |
| Konsolda "Hiçbir e-spor veri sağlayıcısı yapılandırılmamış" | PandaScore anahtarı girilmemiş. Site başlangıç verisiyle çalışır; anahtarı `appsettings.Local.json`'a ekleyin. |
| `PandaScore isteği reddedildi (Unauthorized)` | Token yanlış ya da süresi dolmuş. Yeni token alıp `appsettings.Local.json`'ı güncelleyin. |
| `PandaScore rate limit aşıldı` | Saatlik istek limiti doldu. `EsportsSync:MatchIntervalMinutes` değerini artırın ya da oyun sayısını azaltın. |
| Konsolda "Twitch ve Kick kimlik bilgileri tanımlı değil" | `appsettings.Local.json`'a Twitch ya da Kick ClientId/ClientSecret ekleyin. |
| `Twitch token alınamadı (400/403)` ya da `Kick token alınamadı` | ClientId/ClientSecret yanlış ya da secret yenilenmiş. Geliştirici panelinden yeni secret alın. |
| "Kategori bulunamadı" uyarısı | Twitch/Kick'teki kategori adı farklı. `LiveStreams:Categories` altında adı düzeltin ya da `Games` tablosuna kimliği elle yazın. |
| Bir yayın yanlış maça bağlandı ya da bağlanmadı | Başlık eşleştirmesi takım adı, kısaltma ve `SearchAliases` alanını kullanır. Takımın takma adlarını ekleyin. |
| Koç bölümleri boş | PandaScore'un ücretsiz planı koç ve teknik ekip bilgisi vermiyor. |
| Eski 2024 örnek turnuvaları görünüyor | v0.4 ile açılışta otomatik silinir. Production'da `Database:MigrateOnStartup` açık olmalı. |
| Takım logoları görünmüyor | Logo harici bir adresten geliyor ve erişilemiyor; sayfa otomatik olarak yer tutucu gösterir. |
| Eski hesapla giriş yapılamıyor | Şifre büyük/küçük harf duyarlıdır. Sorun sürerse `Users` tablosundaki kaydı kontrol edin. |

## Lisans

Copyright (C) 2024-2026 İbrahim Altın

Bu proje [Business Source License 1.1](LICENSE) (BUSL-1.1) ile lisanslanmıştır. Kaynak kodu herkese açıktır:
okuyabilir, inceleyebilir, kendi bilgisayarınızda çalıştırıp deneyebilir ve değiştirebilirsiniz. Ancak kodun ya da
değiştirilmiş bir sürümünün **canlı (üretim) ortamda kullanılması**, örneğin herkese açık bir web sitesi olarak
yayınlanması ya da ticari bir üründe kullanılması, proje sahibinin yazılı izni olmadan yapılamaz.

Her sürüm, yayınlanmasından dört yıl sonra (en geç `LICENSE` dosyasındaki Change Date tarihinde) GNU GPL v2.0 ya da
sonraki bir sürümle açık kaynak hâline gelir. Ticari ya da canlı kullanım lisansı için proje sahibiyle iletişime geçin.

PandaScore, Twitch ve Kick verileri kendi kullanım koşullarına tabidir (bkz. [Veri kaynakları ve lisans](#veri-kaynakları-ve-lisans)).
