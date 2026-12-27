# BiletRota – Bilet & Tatil Planlayıcı (DevExpress WinForms)

> Uygulamanın adı BiletRota'dır. Proje klasörü, kod ad alanı ve veri klasörü ilk adı olan `GeziRota` ile kalmıştır.

Gömülü yapay zekâ ile gezi önerisi veren, önerilen yer için ulaşım biletlerini ve otelleri gösteren,
satın alma için kullanıcı girişi isteyen **masaüstü uygulaması**.

**Ödev projesi `GeziRota` klasöründeki masaüstü uygulamasıdır.** `GeziRota.Web` klasöründeki web sitesi ödevde istenmemiştir;
sonradan eklenmiş, isteğe bağlı bir ek çalışmadır. Masaüstü uygulaması onsuz derlenir ve çalışır.

## Çalıştırma

```powershell
cd GeziRota
dotnet run
```

Ya da `GeziRota.slnx` dosyasını Visual Studio'da açıp F5. DevExpress 26.1 bileşenlerinin bilgisayarda kurulu olması gerekir.

- .NET 10, DevExpress 26.1.7 (WinForms), SQLite (isteğe bağlı SQL Server)
- Veritabanı ilk açılışta otomatik oluşur: `%LOCALAPPDATA%\GeziRota\gezirota.db`
  (silinirse bir sonraki açılışta yeniden kurulur)
- Hazır hesap yoktur: ilk açılışta **Giriş Yap → Kayıt Ol** ile hesap oluşturulur.
  Repoda hiçbir şifre, API anahtarı ya da bağlantı dizesi tutulmaz; API anahtarları yalnızca
  bilgisayardaki `%LOCALAPPDATA%\GeziRota\settings.json` dosyasına, Windows DPAPI ile **şifreli** yazılır.

## E-posta doğrulaması (Gmail)

Yönetim → **E-posta Ayarları** sayfasına (yalnızca admin görür) bir Gmail adresi ve Google'ın verdiği 16 haneli
**uygulama şifresi** girilirse hesaplar e-postaya gelen 6 haneli kodla doğrulanır.

- Hesap oluşturulunca kod gönderilir. Hesap hemen kullanılabilir ama **doğrulanmadan bilet ve otel satın alınamaz**:
  "Hesabınızı doğrulayın" sayfası açılır, kod onaylanınca satın alma kaldığı yerden devam eder
- Satın alma tamamlanınca **bilet bilgileri** (PNR, güzergâh, saat, koltuk, tutar) doğrulanmış adrese e-postayla gider;
  e-posta gönderilemezse satın alma etkilenmez
- E-posta değişikliği ve "Şifremi unuttum" da kodla onaylanır
- Kod 10 dakika geçerlidir, bir kez kullanılır, 5 yanlış denemede iptal olur; bir adrese saatte en çok 5 kod gider
- Şifre yenileme kodu yalnızca **doğrulanmış** adrese gönderilir; adresin kayıtlı olup olmadığı söylenmez
- Bu özellikten önce açılmış hesaplar doğrulanmış sayılır; örnek kullanıcıların adreslerine hiç e-posta gönderilmez
- Gmail hesabı girilmezse uygulama eskisi gibi çalışır: doğrulama istenmez, bilet e-postası gitmez, "Şifremi unuttum" kapalı kalır
- Adres ve şifre de API anahtarları gibi `settings.json` dosyasında **şifreli** durur, repoda yer almaz

## Yapay zekâ (Gemini)

Öneriler ve AI Asistan sekmesi **Google Gemini (gemini-3.8-flash)** ile çalışır; bu model yoğunsa kendiliğinden gemini-3.5-flash-lite kullanılır. Anahtar
[AI Studio](https://aistudio.google.com/apikey)'dan ücretsiz alınır. Kimlik bilgisi sırası:

1. Uygulamada **Yönetim → API Anahtarları** (yalnızca admin görür; kayıtlı anahtar ekranda gösterilmez)
2. `GEMINI_API_KEY` ortam değişkeni

İkisi de yoksa "Keşfet" ekranı **çevrimdışı öneri motoruna** (ilgi alanı + mevsim + mesafe + bütçe puanlaması)
düşer ve üstte sarı bir uyarı gösterir; uygulama çalışmaya devam eder. AI Asistan sohbeti ise anahtar ister.

Ücretsiz sürümde istek sınırı vardır ve gönderilen metinler Google tarafından ürün geliştirmek için kullanılabilir;
bu yüzden sohbete kişisel bilgi yazılmamalıdır. Uygulama Gemini'ye hesap ya da ödeme bilgisi göndermez.

## Bilet verisi

- **Uçak:** API Anahtarları penceresine bir **Ignav** API anahtarı girilirse uçuşlar havayollarının gerçek fiyat ve saatleriyle gelir
  ([ignav.com](https://www.ignav.com), kayıt yalnızca e-posta ister; 1.000 ücretsiz istek). Aynı gün ve güzergâh yalnızca bir kez sorgulanır,
  sonra veritabanından gelir; böylece kota korunur. Anahtar yoksa, internet yoksa ya da istek başarısız olursa
  uygulamanın ürettiği örnek uçuşlar gösterilir ve ekranda kısa bir uyarı çıkar.
- **Otobüs:** API Anahtarları penceresine bir **CollectAPI** anahtarı girilirse firma, saat ve fiyatlar
  [Seyahat API](https://collectapi.com/tr/api/travel/seyahat-api)'den gelir (ücretsiz pakette ayda 100 istek; her güzergâh haftada bir kez sorgulanır).
  Servis tarih sormaz, güncel sefer listesini verir; seçilen günün saat ve fiyatı farklı olabilir, ekranda da belirtilir.
  Anahtar yoksa ya da istek başarısız olursa örnek seferler gösterilir.
- **Tren:** Herkese açık bir API bulunamadığı için seferler uygulama tarafından üretilir.
- Her seferin **Kaynak** sütununda "Ignav", "CollectAPI" ya da "Simülasyon" yazar.
- **Tahmini fiyatlar** (`FareCalculator`) Aralık 2026 fiyatlarına göre ayarlanmıştır: otobüste bilet sitelerindeki güzergâh
  aralıkları, trende TCDD tarifesi, uçakta iç hat tavan ücreti. Tablodaki güzergâhların dışında fiyat mesafeye göre hesaplanır.
  Otobüs ve uçakta cuma, pazar, yaz ve bayram günleri daha pahalıdır. Bunlar tahmindir, firmanın güncel fiyatı değildir.
- Tasarım: `IFlightProvider` + `IgnavFlightProvider`, `IBusProvider` + `CollectApiBusProvider`; `TripRepository` sağlayıcıyı yapıcıdan alır,
  başka bir uçuş kaynağı eklemek için yalnızca yeni bir sınıf yazmak yeterlidir.

## Otel ve gezilecek yer verisi

- 12 şehrin (İstanbul, Ankara, İzmir, Antalya, Bodrum, Fethiye, Kaş, Kapadokya, Pamukkale, Trabzon, Rize, Mardin)
  otelleri (ad, konum, varsa yıldız ve özellik) ve gezilecek yerleri **OpenStreetMap**'ten alınmıştır:
  © [OpenStreetMap katkıcıları](https://www.openstreetmap.org/copyright), [ODbL](https://opendatacommons.org/licenses/odbl/) lisansı.
- Veri `Data/osm.json` dosyasıyla uygulamanın içinde gelir ve ilk açılışta veritabanına aktarılır; internet gerekmez.
- Diğer şehirlerde uygulamanın ürettiği örnek oteller gösterilir ve ekranda belirtilir.
- OpenStreetMap'te **fiyat ve puan yoktur**: gecelik fiyat şehre ve yıldıza göre **tahmin edilir**, puan uydurulmaz.

## Hava durumu ve tanıtım

- **Hava durumu:** Keşfet'te önerilen yer için gidilecek günlerin havası [Open-Meteo](https://open-meteo.com)'dan gelir (CC BY 4.0).
  Bir güne tıklayınca o günün saatlik tahmini açılır. Tahmin en fazla 16 gün için yapılabilir; daha ileri günlerde "Hava durumu bilinmiyor" yazar.
- **Tanıtım ve fotoğraf:** "Gezilecek yerler" sekmesinde seçilen yerin yazısı Türkçe [Vikipedi](https://tr.wikipedia.org)'den gelir (CC BY-SA 4.0).
- İkisi de anahtar istemez. İnternet yoksa uygulama çalışmaya devam eder, yalnızca bu bölümlerde bilgi notu çıkar.

## Ekranlar

| Ekran | Ne yapar |
|---|---|
| Keşfet (AI) | Kalkış, tarih, kişi, bütçe, ilgi alanı ve serbest not → AI 3 yer önerir; **Rastgele Bir Yer Öner** sürpriz tek yer seçer. Seçilen yer için *"Bu bileti alırsan burada kalırsın"* paketi (gidiş + dönüş + otel), gün gün plan, tüm biletler ve oteller |
| Bilet Ara | Üstteki **Uçak / Otobüs / Tren** düğmeleriyle sefer arama ve satın alma; uçakta **tek yön** ya da **gidiş-dönüş** (iki uçuş seçilip birlikte alınır). Kalkmış seferler listelenmez |
| Otel Ara | Şehir ve tarihe göre otel arama, rezervasyon; her otelin gecelik oda sınırı vardır (yıldıza göre tahmini), dolu otel listelenmez |
| AI Asistan | DevExpress **AIChatControl** + Gemini ile sohbet |
| Admin Paneli | Yalnızca **admin yetkisi** olanlara görünür: seferleri filtreleme, **fiyat güncelleme**, **sefer iptali** (o seferin biletleri de iptal olur, doğrulanmış yolculara e-posta gider), tüm rezervasyonlar, kullanıcı bilgileri ve arama, **geçici şifre oluşturma** (şifreler özet olarak saklanır, admin de göremez), yetki verme / kaldırma, Excel / PDF |
| Ödeme | "Satın Al" deyince açılan sayfa (giriş gerekir): adımlar (Koltuk → Ödeme → Onay), **koltuk planı** (otobüs 2+1, uçak 3+3, tren vagon vagon; dolu koltuklar gri, "Benim yerime seç" yan yana yer bulur), sipariş özeti, kart / havale seçimi, yazdıkça dolan kart önizlemesi, kart numarası (Luhn), son kullanma ve CVV kontrolü, numaranın yalnızca ilk 4 ve son 4 hanesi görünür, taksit sayısına göre artan taksit bedeli; onayda rezervasyon kodu. **Demo ödeme:** gerçek ödeme alınmaz, kart bilgisi saklanmaz |
| Giriş Yap / Kayıt Ol | Misafirin menüsünde görünür; ana pencerede tam ekran sayfa olarak açılır; e-posta koduyla hesap doğrulama ve **Şifremi unuttum** |
| E-posta Ayarları | Kodları ve biletleri gönderen Gmail hesabı ve deneme e-postası (yalnızca admin) |
| Veritabanı | İsteğe bağlı online veritabanına bağlanma ve kayıtları aktarma (yalnızca admin) |
| Hesabım | Profil kartı, gezi özeti (yaklaşan sefer, rezervasyon, plan, toplam harcama), sıradaki sefer; ad soyad / e-posta güncelleme ve şifre değiştirme aynı sayfada (giriş gerekir) |
| Seferlerim | Alınan uçak / otobüs / tren biletleri kart olarak: yaklaşan (kaç gün kaldığıyla), geçmiş ve iptal edilenler; yaklaşan seferi iptal etme (giriş gerekir) |
| Rezervasyonlarım | Satın alınan bilet/oteller, PNR, koltuk, iptal; **Excel / PDF'e aktarma** (giriş gerekir) |
| Gezi Planlarım | Kaydedilen AI planları; başlık, tarih ve metin **düzenleme**, silme, Excel / PDF'e aktarma (giriş gerekir) |

### Arayüz

- Solda koyu turkuaz menü (DevExpress AccordionControl), sağda açık renkli içerik alanı
- Renkler tek yerde, `UI/Theme.cs` içinde: ana renk deniz turkuazı, satın al / rezerve et düğmeleri mercan rengi
- Ekrana göre otomatik ölçek: yazılar, düğmeler ve boşluklar farklı laptop ekranlarında aynı oranda büyüyüp küçülür
- Keşfet ekranındaki öneriler tıklanabilir kartlar; paket önerisi ulaşım ve konaklama kutularıyla gösterilir (DevExpress HtmlContentControl, HTML + CSS)
- **Admin yetkisi:** Koda hiçbir admin hesabı yazılmaz. Bilgisayardaki **ilk hesap** kendiliğinden admin olur (veritabanında hiç kullanıcı yokken açılan hesap); sonrakiler Admin Paneli > Kullanıcılar sekmesinden verilir. Yetki yalnızca menüde gizlenmez, her admin işlemi `AdminService` içinde de kontrol edilir.
- **Yanlış şifre:** Aynı adrese arka arkaya 5 yanlış denemeden sonra 1 dakika beklenir; her yeni yanlışta süre iki katına çıkar (en çok 15 dakika)
- Misafir menüde yalnızca **Giriş Yap / Kayıt Ol** görür; giriş yapınca **Hesabım, Seferlerim, Rezervasyonlarım ve Gezi Planlarım** açılır, çıkış yapılınca gizlenir
- Giriş / kayıt ayrı pencere değil, ana pencerede bir sayfadır (`UI/LoginView.cs`)
- Boyutlar ekran ölçeğine (%100, %125, %150) göre büyür

Satın alma ve plan kaydetme **giriş yapmadan yapılamaz**; giriş yoksa ana pencerede giriş / kayıt sayfası açılır, giriş yapılınca işlem kaldığı yerden devam eder.
Ödeme demo amaçlıdır, gerçek ödeme alınmaz.

## Proje yapısı

```
GeziRota/
  Program.cs                    Başlangıç: tema, servisler, AI kaydı
  Models/Models.cs              City, Trip, Hotel, Booking, TravelPlan, TripRequest (doğrulamalı) ...
  Models/Clock.cs               Türkiye saati ("bugün" ve kalkış saatleri için)
  Models/SeatMap.cs             Koltuk düzeni, dolu koltuklar ve yan yana yer önerisi
  Data/Database.cs              Veritabanı seçimi, SQLite şeması + ilk veriler
  Data/SqlServer.cs             Online veritabanı: bağlantı, şema, aktarım
  Data/SeedData.cs, SeedData.Provinces.cs   99 şehir (81 il, 6 tatil bölgesi, 12 yurt dışı) ve örnek otel üretimi
  Data/osm.json                 Gerçek otel ve gezilecek yerler (OpenStreetMap)
  Data/RealPlaceImporter.cs     osm.json verisini veritabanına aktarır
  Data/RepositoryBase.cs        Tüm repository'lerin soyut tabanı (bağlantı, parametreli komut)
  Data/Repositories/            City, Trip, Hotel, Place, Booking, Plan, User repository sınıfları
  Services/Contracts.cs         Arayüzler: ICityRepository, IBookingRepository, IAuthService, IRecommendationService ...
  Services/AppServices.cs       Nesnelerin kurulduğu yer (composition root)
  Services/AuthService.cs       Kayıt / giriş / profil, PBKDF2-SHA256 şifre özeti
  Services/EmailCodes.cs        6 haneli tek kullanımlık e-posta kodları
  Services/BookingMailer.cs     Satın alma ve sefer iptali e-postaları
  Services/LoginGuard.cs        Yanlış şifre denemelerinde bekletme
  Services/MailSender.cs        Gmail ile e-posta gönderimi (SMTP, TLS)
  Services/RecommendationServiceBase.cs  Öneri motorlarının soyut tabanı + yedekli RecommendationEngine
  Services/GeminiRecommendationService.cs   Gemini ile öneri (JSON şemalı çıktı)
  Services/OfflineRecommendationService.cs  İnternetsiz yedek öneri motoru
  Services/PackageService.cs    "Bu bileti alırsan burada kalırsın" paket seçimi
  Services/GeminiClient.cs      Google Gemini API istemcisi (HTTP, akış, hata açıklamaları)
  Services/AiService.cs         Model ve anahtar seçimi + AI Asistan sohbet istemcisi
  Services/WeatherService.cs    Gezi günlerinin hava durumu (Open-Meteo)
  Services/WikipediaService.cs  Yer ve şehir tanıtımı (Vikipedi)
  Services/FareCalculator.cs    Gerçek fiyatı alınamayan seferlerin tahmini fiyatı
  Services/IgnavFlightProvider.cs   Gerçek uçuş fiyat ve saatleri (Ignav API)
  Services/CollectApiBusProvider.cs  Güncel otobüs seferleri (CollectAPI)
  Services/AdminService.cs      Admin işlemleri: her yöntemde yetki kontrolü
  Services/PaymentService.cs    Demo ödeme, kart doğrulama (Luhn) ve taksit planı
  Services/AppSettings.cs       Bilgisayarda saklanan ayarlar (API anahtarları ve e-posta hesabı şifreli)
  UI/Theme.cs                   Renk paleti, yazı tipi ve ekran ölçeğine göre boyutlandırma
  UI/Ui.cs, Icons.cs, FormFeedback.cs   Ortak bileşenler: tablo, düğme, Excel / PDF çıktısı, simgeler, form uyarıları
  UI/MainForm.cs                Ana pencere ve sol menü
  UI/DiscoverView.cs            Keşfet (AI önerisi, paket, gezi planı)
  UI/WikiCard.cs                Seçilen yerin Vikipedi tanıtım kartı
  UI/SearchViews.cs             Bilet Ara ve Otel Ara
  UI/AssistantView.cs           AI Asistan sohbeti
  UI/LoginView.cs               Giriş / kayıt sayfası
  UI/CheckoutView.cs            Satın alma sayfası (koltuk, ödeme, onay)
  UI/SeatPickerView.cs, SeatPlanControl.cs   Koltuk seçimi ve koltuk planı çizimi
  UI/AccountViews.cs            AccountViewBase, Rezervasyonlarım, Gezi Planlarım
  UI/AccountView.cs, MyTripsView.cs     Hesabım, Seferlerim
  UI/AdminView.cs               Admin Paneli
  UI/MailSettingsView.cs        E-posta Ayarları (admin)
  UI/DatabaseView.cs            Veritabanı sayfası (admin)
  UI/PlanEditForm.cs, SettingsForm.cs   Plan düzenleme ve API anahtarları pencereleri
```

## Nesne yönelimli tasarım

- **Arayüzler ve çok biçimlilik:** `GeminiRecommendationService` ve `OfflineRecommendationService` aynı
  `IRecommendationService` arayüzünü uygular. `RecommendationEngine` hangisinin çalıştığını bilmeden önce
  birincili dener, hata olursa yedeğe geçer.
- **Kalıtım ve soyut sınıflar:** `RepositoryBase` (7 repository), `RecommendationServiceBase` (2 öneri motoru),
  `AccountViewBase` (Hesabım, Seferlerim, Rezervasyonlarım, Gezi Planlarım ve Admin Paneli ekranları) soyut taban sınıflardır; alt sınıflar
  `TableName`, `RecommendAsync`, `LoadData` gibi üyeleri override eder.
- **Kapsülleme:** `TripRequest`, `CartItem` ve `TravelPlan` geçersiz değerleri (kişi sayısı, bütçe, tarih,
  başlık) kabul etmez; şifre özeti `PasswordHash` sınıfında saklanır ve dışarıya yalnızca `Verify` açılır.
- **Bağımlılıkların dışarıdan verilmesi:** Servisler ihtiyaç duydukları repository'yi yapıcıda arayüz olarak alır
  (`AuthService(IUserRepository, IMailSender)`, `TripRepository(ICityRepository)`); hepsi `AppServices` içinde kurulur.

Bir güzergâhın o günkü seferleri ilk aramada hazırlanıp veritabanına yazılır: Ignav anahtarı varsa uçuşlar gerçek
veriyle gelir, otobüs ve tren seferleri mesafeye göre sabit tohumla üretilir. Satılan koltuklar düşülür.

## Online veritabanı (isteğe bağlı)

Hiçbir ayar yapılmazsa kayıtlar bu bilgisayardaki SQLite dosyasında durur. Admin, **Yönetim > Veritabanı** sayfasına bir SQL Server bağlantı bilgisi
yapıştırırsa kayıtlar oradan okunur ve oraya yazılır; aynı veritabanı birden çok bilgisayardan kullanılabilir:

- Online veritabanı boşsa bilgisayardaki bütün kayıtlar tek işlemde aktarılır; yarıda kalırsa hiçbiri yazılmaz, yerel dosya silinmez
- Bağlantı bilgisi `settings.json` içinde şifreli durur, koda yazılmaz.
- İki veritabanında da aynı anda tek yazma işlemi çalışır: aynı koltuk iki kişiye satılamaz

## Ek çalışma: web sitesi (ödev kapsamı dışında)

`GeziRota.Web`, masaüstü uygulamasıyla aynı veritabanını ve aynı iş kurallarını kullanan bir ASP.NET Core sitesidir. Ödevin parçası değildir;
masaüstü uygulamasını çalıştırmak ya da değerlendirmek için gerekmez. Ayrıntılar: [GeziRota.Web/README.md](GeziRota.Web/README.md)

## Not

DevExpress şu an **deneme (trial) lisansıyla** derleniyor; deneme süresi 08.01.2027'de bitiyor.

## Canlı site (ödev dışı ek çalışma)

[biletrota.flyasp.net](https://biletrota.flyasp.net)
