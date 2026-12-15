# GeziRota – Bilet & Tatil Planlayıcı (DevExpress WinForms)

Gömülü yapay zekâ ile gezi önerisi veren, önerilen yer için ulaşım biletlerini ve otelleri gösteren,
satın alma için kullanıcı girişi isteyen masaüstü uygulaması.

## Çalıştırma

```powershell
cd GeziRota
dotnet run
```

Ya da `GeziRota.slnx` dosyasını Visual Studio'da açıp F5. DevExpress 26.1 bileşenlerinin bilgisayarda kurulu olması gerekir.

- .NET 10, DevExpress 26.1.7 (WinForms), SQLite
- Veritabanı ilk açılışta otomatik oluşur: `%LOCALAPPDATA%\GeziRota\gezirota.db`
  (silinirse bir sonraki açılışta yeniden kurulur)
- Hazır hesap yoktur: ilk açılışta **Giriş Yap → Kayıt Ol** ile hesap oluşturulur.
  Repoda hiçbir şifre, API anahtarı ya da bağlantı dizesi tutulmaz; API anahtarı yalnızca
  bilgisayardaki `%LOCALAPPDATA%\GeziRota\settings.json` dosyasına yazılır.

## Yapay zekâ (Claude)

Öneriler ve AI Asistan sekmesi **Claude (claude-opus-5-5)** ile çalışır. Kimlik bilgisi sırası:

1. Uygulamada **Ayarlar** → Claude API anahtarı
2. `ANTHROPIC_API_KEY` ortam değişkeni
3. `ant auth login` ile açılmış oturum

Hiçbiri yoksa "Keşfet" ekranı **çevrimdışı öneri motoruna** (ilgi alanı + mevsim + mesafe + bütçe puanlaması)
düşer ve üstte sarı bir uyarı gösterir; uygulama çalışmaya devam eder. AI Asistan sohbeti ise anahtar ister.

## Ekranlar

| Ekran | Ne yapar |
|---|---|
| Keşfet (AI) | Kalkış, tarih, kişi, bütçe, ilgi alanı ve serbest not → AI 3 yer önerir; **Rastgele Bir Yer Öner** sürpriz tek yer seçer. Seçilen yer için *"Bu bileti alırsan burada kalırsın"* paketi (gidiş + dönüş + otel), gün gün plan, tüm biletler ve oteller |
| Bilet Ara | Uçak / otobüs / tren seferi arama ve satın alma |
| Otel Ara | Şehir ve tarihe göre otel arama, rezervasyon |
| AI Asistan | DevExpress **AIChatControl** + Claude ile sohbet |
| Rezervasyonlarım | Satın alınan bilet/oteller, PNR, koltuk, iptal (giriş gerekir) |
| Gezi Planlarım | Kaydedilen AI planları (giriş gerekir) |

Satın alma ve plan kaydetme **giriş yapmadan yapılamaz**; giriş yoksa giriş/kayıt penceresi açılır.
Ödeme demo amaçlıdır, gerçek ödeme alınmaz.

## Proje yapısı

```
GeziRota/
  Program.cs              Başlangıç: tema, veritabanı, AI kaydı
  Models/Models.cs        City, Trip, Hotel, Booking, Recommendation...
  Data/Database.cs        SQLite şeması + ilk veriler
  Data/SeedData.cs        34 şehir (22 yurt içi, 12 yurt dışı) ve otel üretimi
  Services/AuthService.cs Kayıt / giriş (PBKDF2-SHA256 şifre özeti)
  Services/TravelRepository.cs  Sefer üretimi, arama, paket önerisi, rezervasyon
  Services/AiService.cs   Claude ile öneri (JSON şemalı çıktı) + sohbet istemcisi
  Services/OfflineRecommender.cs  İnternetsiz yedek öneri motoru
  UI/                     MainForm (Ribbon), DiscoverView, arama ekranları, giriş, ödeme
```

Seferler gerçek değildir: bir güzergâh/gün ilk arandığında mesafeye göre sabit tohumla üretilip
veritabanına yazılır; satılan koltuklar düşülür.

## Not

DevExpress şu an **deneme (trial) lisansıyla** derleniyor; deneme süresi 08.01.2027'de bitiyor.
