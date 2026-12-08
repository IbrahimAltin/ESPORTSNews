# Değişiklik Günlüğü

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

**Sıradaki adımlar:** Twitch ve Kick canlı yayın toplayıcı ve izleyici toplamları (Faz 2), Liquipedia ile koç ve
kadro geçmişi, gelişmiş arama (Faz 3).

## v1.0: Üniversite projesi final sürümü

- Oyunlar, Takımlar, Turnuvalar, Hakkında ve Gizlilik sayfaları (statik içerik).
- Kullanıcı kaydı, girişi ve oturum yönetimi.
- Bildirim bileşeni, site ikonu ve takım logoları.
