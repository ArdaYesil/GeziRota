using GeziRota.Models;

namespace GeziRota.Data;

/// <summary>Uygulamanın ilk açılışında veritabanına yazılan şehir kataloğu.</summary>
public static partial class SeedData
{
    // Etiketler: deniz, tarih, doğa, kültür, gece, kayak, gastronomi, macera, alışveriş, sakin
    public static List<City> Cities() => [.. FirstCatalog(), .. OtherProvinces()];

    private static List<City> FirstCatalog() => new()
    {
        C("İstanbul", "Türkiye", "Marmara", 41.01, 28.97, true, true, "tarih,kültür,gastronomi,gece,alışveriş", "İlkbahar, Sonbahar",
          "İki kıtayı birleştiren, imparatorluk başkenti olmuş dev şehir; boğaz manzarası, çarşıları ve sokak lezzetleriyle bitmeyen bir keşif.",
          "Ayasofya|Topkapı Sarayı|Kapalıçarşı|Boğaz turu|Balat ve Fener sokakları|Kadıköy çarşısı|Galata Kulesi"),
        C("Ankara", "Türkiye", "İç Anadolu", 39.93, 32.86, true, true, "tarih,kültür,sakin", "İlkbahar, Sonbahar",
          "Başkent; Anıtkabir, Anadolu Medeniyetleri Müzesi ve Hamamönü'nün tarihi sokaklarıyla sakin bir kültür rotası.",
          "Anıtkabir|Anadolu Medeniyetleri Müzesi|Ankara Kalesi|Hamamönü|Atakule|Eymir Gölü"),
        C("İzmir", "Türkiye", "Ege", 38.42, 27.14, true, false, "deniz,gastronomi,gece,kültür", "İlkbahar, Yaz, Sonbahar",
          "Ege'nin incisi; Kordon'da gün batımı, boyoz-gevrek kahvaltısı ve yakındaki Çeşme, Alaçatı, Efes ile dolu dolu.",
          "Kordon|Kemeraltı Çarşısı|Saat Kulesi|Efes Antik Kenti|Alaçatı|Şirince köyü"),
        C("Antalya", "Türkiye", "Akdeniz", 36.90, 30.70, true, false, "deniz,tarih,doğa,gece", "Yaz, Sonbahar",
          "Turkuaz koylar, Kaleiçi'nin taş sokakları, antik kentler ve şelaleler; Akdeniz tatilinin başkenti.",
          "Kaleiçi|Düden Şelalesi|Konyaaltı Plajı|Aspendos|Perge|Köprülü Kanyon rafting"),
        C("Bodrum", "Türkiye", "Ege", 37.03, 27.43, true, false, "deniz,gece,gastronomi", "Yaz",
          "Beyaz badanalı evler, mavi yolculuk, koylar ve canlı gece hayatıyla Ege'nin en hareketli tatil beldesi.",
          "Bodrum Kalesi|Gümüşlük gün batımı|Yalıkavak Marina|Mavi yolculuk tekne turu|Bitez koyu"),
        C("Fethiye", "Türkiye", "Ege", 36.62, 29.12, true, false, "deniz,doğa,macera", "Yaz, Sonbahar",
          "Ölüdeniz'de yamaç paraşütü, Kelebekler Vadisi ve 12 adalar tekne turu; doğa ile denizin buluştuğu yer.",
          "Ölüdeniz|Babadağ yamaç paraşütü|Kelebekler Vadisi|Saklıkent Kanyonu|Kayaköy|12 Adalar tekne turu"),
        C("Kaş", "Türkiye", "Akdeniz", 36.20, 29.64, false, false, "deniz,doğa,sakin,macera", "Yaz, Sonbahar",
          "Bohem bir Akdeniz kasabası; dalış, Kekova batık şehri ve Kaputaş plajı ile sakin ama dolu dolu.",
          "Kaputaş Plajı|Kekova batık şehir turu|Tüplü dalış|Likya Yolu yürüyüşü|Meis adası günübirlik"),
        C("Kapadokya", "Türkiye", "İç Anadolu", 38.64, 34.83, true, false, "doğa,tarih,macera,kültür", "İlkbahar, Sonbahar",
          "Peri bacaları, sıcak hava balonları, yeraltı şehirleri ve mağara otelleriyle masalsı bir coğrafya.",
          "Sıcak hava balonu|Göreme Açık Hava Müzesi|Derinkuyu yeraltı şehri|Uçhisar Kalesi|Ihlara Vadisi|ATV turu"),
        C("Pamukkale", "Türkiye", "Ege", 37.92, 29.12, true, false, "doğa,tarih,sakin", "İlkbahar, Sonbahar",
          "Bembeyaz travertenler, Kleopatra havuzu ve Hierapolis antik kenti; Denizli'nin doğa harikası.",
          "Travertenler|Hierapolis|Antik havuz|Karahayıt kırmızı su|Laodikya"),
        C("Trabzon", "Türkiye", "Karadeniz", 41.00, 39.72, true, false, "doğa,gastronomi,kültür", "Yaz",
          "Sümela Manastırı, Uzungöl ve yemyeşil yaylalarıyla Karadeniz'in kalbi; hamsi ve kuymak şart.",
          "Sümela Manastırı|Uzungöl|Atatürk Köşkü|Boztepe|Ayasofya Camii"),
        C("Rize", "Türkiye", "Karadeniz", 41.02, 40.52, true, false, "doğa,macera,sakin", "Yaz",
          "Ayder yaylası, çay bahçeleri, Fırtına Deresi'nde rafting ve bulutların üstünde yayla evleri.",
          "Ayder Yaylası|Fırtına Deresi rafting|Zil Kale|Pokut Yaylası|Çay bahçeleri"),
        C("Mardin", "Türkiye", "Güneydoğu", 37.31, 40.74, true, false, "tarih,kültür,gastronomi,sakin", "İlkbahar, Sonbahar",
          "Mezopotamya'ya bakan taş konaklar, manastırlar ve tarihi çarşı; zamanın durduğu şehir.",
          "Eski Mardin sokakları|Deyrulzafaran Manastırı|Zinciriye Medresesi|Dara Antik Kenti|Midyat"),
        C("Gaziantep", "Türkiye", "Güneydoğu", 37.07, 37.38, true, false, "gastronomi,tarih,kültür", "İlkbahar, Sonbahar",
          "UNESCO gastronomi şehri; baklava, beyran ve Zeugma mozaikleri için yolculuğa değer.",
          "Zeugma Mozaik Müzesi|Bakırcılar Çarşısı|Gaziantep Kalesi|Baklava turu|Beyran kahvaltısı"),
        C("Şanlıurfa", "Türkiye", "Güneydoğu", 37.16, 38.79, true, false, "tarih,kültür,gastronomi", "İlkbahar, Sonbahar",
          "Dünyanın en eski tapınağı Göbeklitepe, Balıklıgöl ve sıra gecesi kültürüyle bir zaman yolculuğu.",
          "Göbeklitepe|Balıklıgöl|Harran konik evleri|Halfeti|Sıra gecesi"),
        C("Erzurum", "Türkiye", "Doğu Anadolu", 39.90, 41.27, true, true, "kayak,tarih,gastronomi", "Kış",
          "Palandöken'de kayak, Çifte Minareli Medrese ve cağ kebabı; kışın gerçek adresi.",
          "Palandöken kayak merkezi|Çifte Minareli Medrese|Üç Kümbetler|Cağ kebabı|Tortum Şelalesi"),
        C("Kars", "Türkiye", "Doğu Anadolu", 40.60,43.10, true, true, "tarih,kültür,doğa,kayak", "Kış",
          "Doğu Ekspresi'nin son durağı; Ani Harabeleri, Baltık mimarisi, kaşarı ve karlı Sarıkamış.",
          "Ani Harabeleri|Doğu Ekspresi|Sarıkamış kayak|Çıldır Gölü atlı kızak|Kars Kalesi"),
        C("Bursa", "Türkiye", "Marmara", 40.19, 29.06, true, false, "tarih,kayak,gastronomi,doğa", "Kış, İlkbahar",
          "İlk Osmanlı başkenti; Uludağ'da kayak, Cumalıkızık köyü ve İskender kebabın memleketi.",
          "Uludağ|Ulu Cami|Cumalıkızık|Koza Han|Teleferik|İskender kebap"),
        C("Eskişehir", "Türkiye", "İç Anadolu", 39.78, 30.52, false, true, "kültür,gece,sakin", "Tüm yıl",
          "Porsuk'ta gondol, Odunpazarı'nın renkli evleri ve öğrenci şehri enerjisi.",
          "Odunpazarı evleri|Porsuk Çayı gondol|Sazova Parkı|Çibörek tadımı|Kent Park"),
        C("Konya", "Türkiye", "İç Anadolu", 37.87, 32.48, true, true, "tarih,kültür,gastronomi,sakin", "İlkbahar, Sonbahar",
          "Mevlana'nın şehri; sema töreni, Selçuklu eserleri ve etli ekmek.",
          "Mevlana Müzesi|Sema töreni|Alaaddin Tepesi|Çatalhöyük|Sille köyü"),
        C("Çanakkale", "Türkiye", "Marmara", 40.15, 26.41, true, false, "tarih,deniz,kültür", "İlkbahar, Yaz",
          "Truva antik kenti, Gelibolu tarihi alanı ve Bozcaada'ya açılan kapı.",
          "Truva Antik Kenti|Gelibolu Yarımadası|Truva Atı|Bozcaada|Assos"),
        C("Safranbolu", "Türkiye", "Karadeniz", 41.25, 32.69, false, false, "tarih,sakin,kültür", "Sonbahar",
          "UNESCO listesindeki Osmanlı konakları, lokumu ve dar arnavut kaldırımlı sokakları.",
          "Çarşı bölgesi|Cinci Han|Kristal Teras|Yörük Köyü|Safran lokumu"),
        C("Van", "Türkiye", "Doğu Anadolu", 38.50, 43.38, true, false, "doğa,tarih,gastronomi", "Yaz",
          "Dünyaca ünlü Van kahvaltısı, Akdamar Adası ve uçsuz bucaksız Van Gölü.",
          "Akdamar Adası|Van Kalesi|Van kahvaltısı|Muradiye Şelalesi|Van kedisi evi"),

        // Yurt dışı (yalnızca uçak)
        C("Roma", "İtalya", "Avrupa", 41.90, 12.50, true, false, "tarih,kültür,gastronomi", "İlkbahar, Sonbahar",
          "Kolezyum, Vatikan ve trattorialar; her köşesi bir açık hava müzesi.",
          "Kolezyum|Vatikan Müzeleri|Trevi Çeşmesi|Pantheon|Trastevere"),
        C("Paris", "Fransa", "Avrupa", 48.86, 2.35, true, false, "kültür,gastronomi,alışveriş,tarih", "İlkbahar, Sonbahar",
          "Eyfel, Louvre, Montmartre ve Seine kıyısında kruvasan; klasik ama hep taze.",
          "Eyfel Kulesi|Louvre|Montmartre|Seine tekne turu|Versailles"),
        C("Barselona", "İspanya", "Avrupa", 41.39, 2.17, true, false, "deniz,kültür,gece,gastronomi", "İlkbahar, Yaz",
          "Gaudi mimarisi, tapas barları ve şehir içinde plaj; enerjisi yüksek bir Akdeniz şehri.",
          "Sagrada Familia|Park Güell|La Rambla|Barceloneta plajı|Gotik Mahalle"),
        C("Amsterdam", "Hollanda", "Avrupa", 52.37, 4.90, true, false, "kültür,gece,sakin", "İlkbahar",
          "Kanallar, bisikletler, Van Gogh ve lale tarlaları.",
          "Kanal turu|Van Gogh Müzesi|Anne Frank Evi|Keukenhof|Jordaan"),
        C("Prag", "Çekya", "Avrupa", 50.08, 14.44, true, false, "tarih,kültür,gece", "İlkbahar, Kış",
          "Masalsı kale, Karl Köprüsü ve astronomik saat; uygun fiyatlı Avrupa klasiği.",
          "Prag Kalesi|Karl Köprüsü|Astronomik Saat|Eski Şehir Meydanı|Vltava tekne turu"),
        C("Viyana", "Avusturya", "Avrupa", 48.21, 16.37, true, false, "kültür,tarih,sakin", "Kış, İlkbahar",
          "Saraylar, opera ve kahvehane kültürü; zarif ve sakin bir başkent.",
          "Schönbrunn Sarayı|Viyana Devlet Operası|Belvedere|Naschmarkt|Sacher kafe"),
        C("Atina", "Yunanistan", "Avrupa", 37.98, 23.73, true, false, "tarih,deniz,gastronomi", "İlkbahar, Sonbahar",
          "Akropolis'in gölgesinde Plaka sokakları ve adalara açılan liman.",
          "Akropolis|Plaka|Akropolis Müzesi|Sounion gün batımı|Pire'den ada turu"),
        C("Saraybosna", "Bosna-Hersek", "Balkanlar", 43.86, 18.41, true, false, "tarih,kültür,doğa,sakin", "İlkbahar, Sonbahar",
          "Başçarşı, köprüler ve Osmanlı mirası; vizesiz ve sıcak bir Balkan şehri.",
          "Başçarşı|Latin Köprüsü|Mostar günübirlik|Tünel müzesi|Trebević teleferik"),
        C("Tiflis", "Gürcistan", "Kafkasya", 41.72, 44.79, true, false, "kültür,gastronomi,gece,doğa", "İlkbahar, Sonbahar",
          "Kükürt hamamları, şarap mahzenleri ve haçapuri; kimlikle gidilebilen yakın kaçamak.",
          "Eski Tiflis|Narikala Kalesi|Kükürt hamamları|Kazbegi günübirlik|Kakheti şarap turu"),
        C("Bakü", "Azerbaycan", "Kafkasya", 40.41, 49.87, true, false, "kültür,alışveriş,gastronomi", "İlkbahar, Sonbahar",
          "Alev Kuleleri, İçerişehir ve Hazar kıyısında modern bir başkent.",
          "İçerişehir|Alev Kuleleri|Haydar Aliyev Merkezi|Yanardağ|Bulvar"),
        C("Dubai", "BAE", "Orta Doğu", 25.20, 55.27, true, false, "alışveriş,macera,deniz,gece", "Kış",
          "Burj Khalifa, çöl safarisi ve dev alışveriş merkezleri; kışın güneş garantili.",
          "Burj Khalifa|Çöl safarisi|Dubai Mall|Palm Jumeirah|Eski Dubai ve souk"),
        C("Londra", "Birleşik Krallık", "Avrupa", 51.51, -0.13, true, false, "kültür,alışveriş,tarih,gece", "Yaz",
          "Müzeleri ücretsiz dev metropol; Big Ben, Camden ve West End müzikalleri.",
          "British Museum|Westminster ve Big Ben|Tower Bridge|Camden Market|West End müzikali"),
    };

    private static City C(string name, string country, string region, double lat, double lon, bool airport, bool train,
        string tags, string season, string desc, string attractions) => new()
    {
        Name = name, Country = country, Region = region, Lat = lat, Lon = lon, HasAirport = airport, HasTrain = train,
        Tags = tags, BestSeason = season, Description = desc, Attractions = attractions
    };

    /// <summary>Şehre ve yıldıza göre ortalama gecelik fiyat (TL).</summary>
    private static decimal PriceLevel(City city, int stars)
    {
        decimal basePrice = city.IsDomestic ? 1100m : 2600m;
        if (city.Name is "İstanbul" or "Bodrum" or "Kapadokya") basePrice *= 1.4m;
        if (city.Name is "Londra" or "Paris" or "Dubai" or "Amsterdam") basePrice *= 1.5m;
        return basePrice * (0.45m + stars * 0.38m);
    }

    /// <summary>Gerçek otel için tahmini gecelik fiyat; yıldızı bilinmiyorsa 3 yıldız sayılır. Aynı otel hep aynı fiyatı alır.</summary>
    public static decimal EstimatePrice(City city, int stars, string hotelName)
    {
        var rnd = new Random(hotelName.Aggregate(17, (h, ch) => h * 31 + ch));
        return Math.Round(PriceLevel(city, stars == 0 ? 3 : stars) * (decimal)(0.85 + rnd.NextDouble() * 0.3) / 50m) * 50m;
    }

    /// <summary>Her şehre 4-5 otel üretir (sabit tohumla, her kurulumda aynı sonuç).</summary>
    public static IEnumerable<Hotel> HotelsFor(City city)
    {
        var rnd = new Random(city.Name.Aggregate(17, (h, ch) => h * 31 + ch));
        var tags = city.TagList;
        var names = new List<(string name, int stars, string features)>();

        if (tags.Contains("deniz"))
        {
            names.Add(($"{city.Name} Blue Bay Resort & Spa", 5, "Denize sıfır, Her şey dahil, Spa, Havuz"));
            names.Add(($"Sahil {city.Name} Butik Otel", 3, "Denize 200 m, Kahvaltı dahil, Teras"));
        }
        if (tags.Contains("kayak"))
            names.Add(($"{city.Name} Ski Lodge", 4, "Pistlere yürüme mesafesi, Şömine, Kayak dolabı, Yarım pansiyon"));
        if (city.Name == "Kapadokya")
            names.Add(("Peri Bacası Mağara Otel", 4, "Mağara oda, Balon manzaralı teras, Kahvaltı dahil"));
        if (tags.Contains("tarih") && city.IsDomestic)
            names.Add(($"Tarihi {city.Name} Konağı", 3, "Restore edilmiş konak, Avlu, Kahvaltı dahil"));
        if (tags.Contains("doğa"))
            names.Add(($"{city.Name} Doğa Evleri", 3, "Bungalov, Doğa yürüyüşü, Organik kahvaltı"));

        names.Add(($"Grand {city.Name} Hotel", 5, "Şehir merkezi, Spa, Fitness, Restoran"));
        names.Add(($"{city.Name} City Hotel", 4, "Merkezi konum, Kahvaltı dahil, Ücretsiz Wi-Fi"));
        names.Add(($"{city.Name} Hostel & Suites", 2, "Ekonomik, Ortak mutfak, Ücretsiz Wi-Fi"));

        foreach (var (name, stars, features) in names.Take(5))
        {
            var price = PriceLevel(city, stars) * (decimal)(0.85 + rnd.NextDouble() * 0.3);
            yield return new Hotel
            {
                CityId = city.Id,
                Name = name,
                Stars = stars,
                PricePerNight = Math.Round(price / 50m) * 50m,
                Rating = Math.Min(9.8, Math.Round(6.8 + stars * 0.4 + rnd.NextDouble() * 1.2, 1)),
                Features = features
            };
        }
    }
}
