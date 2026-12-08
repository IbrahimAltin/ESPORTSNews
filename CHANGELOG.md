# Değişiklik Günlüğü

## v2.1 (2026-12-08): Twitch ve Kick canlı izleyici sayıları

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

## v2.0 (2026-12-08): Üniversite projesinden ticari ürüne geçiş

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

**Sıradaki adımlar:** Twitch ve Kick canlı yayın toplayıcı ve izleyici toplamları (Faz 2, v2.1'de geldi), Liquipedia ile koç ve
kadro geçmişi, gelişmiş arama (Faz 3).

## v1.0: Üniversite projesi final sürümü

- Oyunlar, Takımlar, Turnuvalar, Hakkında ve Gizlilik sayfaları (statik içerik).
- Kullanıcı kaydı, girişi ve oturum yönetimi.
- Bildirim bileşeni, site ikonu ve takım logoları.
