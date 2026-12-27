# BiletRota web sitesi (ek çalışma)

> Bu klasör ödev kapsamında istenmemiştir; masaüstü uygulamasına sonradan eklenmiş isteğe bağlı bir çalışmadır.
> Ödev projesi [GeziRota](../GeziRota) klasöründeki DevExpress WinForms uygulamasıdır ve bu klasör olmadan da çalışır.

## Çalıştırma

```powershell
dotnet run --project GeziRota.Web
```

Komut deponun ana klasöründen çalıştırılır. Tarayıcıda <http://localhost:5080> açılır. Visual Studio'da `GeziRota.Web` projesini başlangıç projesi yapıp F5 de olur. DevExpress gerekmez.

- **Ortak veritabanı:** Site de `%LOCALAPPDATA%\GeziRota\gezirota.db` dosyasını kullanır. Sitede açılan hesapla masaüstünden girilir; bir yerde
  alınan bilet, dolan koltuk, değişen fiyat ya da iptal edilen sefer diğerinde de görünür. İkisi aynı anda açık olabilir.
- **Ortak kod:** `Models`, `Data` ve `Services` klasörleri siteye bağlantıyla eklenir (`GeziRota.Web.csproj`); kurallar iki kez yazılmaz
- **Sayfalar:** ana sayfa (81 ilin göründüğü tıklanabilir harita), Keşfet, Bilet, Otel, şehir sayfaları (hava durumu, gezilecek yerler), AI Asistan, satın alma
  (koltuk seçimi, taksit), Seyahatlerim, Gezi planlarım, Hesabım ve yalnızca admine görünen Yönetim
- **Güvenlik:** Fiyat ve koltuk her istekte veritabanından okunur, sayfadan gelen fiyata güvenilmez; formlar CSRF belirteciyle korunur; oturum çerezinde
  yalnızca kullanıcı numarası ve şifre damgası durur (şifre değişince diğer oturumlar kapanır)
- API anahtarları ve e-posta hesabı siteden değiştirilemez; masaüstünde yapılan değişikliği site kendiliğinden okur
- Site kendiliğinden yalnızca çalıştığı bilgisayardan açılır. İnternete bir tünelle açılırsa (`PublicAccess.cs`): Yönetim internetten kapalıdır, giriş,
  kayıt ve yapay zekâ istekleri sınırlıdır, misafir aramaları uçuş ve otobüs servislerinin istek hakkını harcamaz

## Siteyi bir sunucuda çalıştırmak (Windows / IIS)

`dotnet publish GeziRota.Web -c Release -p:UseAppHost=false -p:DebugType=none` çıktısı `wwwroot` klasörüne yüklenir. Ayarlar dosyaya değil,
sunucu panelindeki ortam değişkenlerine yazılır:

| Ad | Değer |
|---|---|
| `BILETROTA_DB` | SQL Server bağlantı bilgisi (zorunlu) |
| `BILETROTA_MAIL`, `BILETROTA_MAIL_SIFRE` | Doğrulama kodlarını gönderen Gmail hesabı ve uygulama şifresi |
| `BILETROTA_GEMINI`, `BILETROTA_IGNAV`, `BILETROTA_COLLECTAPI` | API anahtarları |

Sunucuda Yönetim sayfası yalnızca admin hesabına ve https ile açılır (API anahtarları siteden değiştirilemez); giriş ve kayıt yalnızca https ile çalışır, saatler Türkiye'ye göredir.

## Dosyalar

```
GeziRota.Web/
  Program.cs                    Sitenin başlangıcı: ortak servisler, çerez, güvenlik başlıkları
  WebSession.cs                 Ziyaretçiye özel oturum
  Cart.cs                       Sepet: numaralardan kurulur, fiyat ve yer veritabanından okunur
  Ui.cs                         Sayfa tabanı, biçimlendirme ve simgeler
  Pages/                        Sayfalar (Razor Pages) ve ortak parçalar
  wwwroot/                      Tasarım (site.css), etkileşim (site.js) ve logo
  PublicAccess.cs               İnternete açıldığında geçerli korumalar
  TripPreparer.cs               Arka planda İstanbul ile her şehir arasında iki yönlü seferleri (yarın ve sonraki gün) hazırlar
  MapLabels.cs                  Haritadaki il adlarını çakışmayacak biçimde yerleştirir
  StartupProblem.cs             Veritabanına ulaşılamazsa nedenini yazan sayfa
```
