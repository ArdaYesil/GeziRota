namespace GeziRota.Models;

/// <summary>Hesabın e-posta adresinin durumu.</summary>
public enum EmailState
{
    Unverified = 0,
    /// <summary>Adrese gönderilen kodla doğrulandı.</summary>
    Verified = 1,
    /// <summary>Doğrulama özelliğinden önce açılmış (örnek) hesap: doğrulanmış sayılır ama adres uydurma olabileceği için hiç e-posta gönderilmez.</summary>
    NoMail = 2
}

public class User
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public EmailState EmailState { get; set; }

    /// <summary>Admin paneline erişebilir mi?</summary>
    public bool IsAdmin { get; set; }
    public DateTime CreatedAt { get; set; }

    // Admin panelindeki kullanıcı listesi için özet bilgiler
    public int BookingCount { get; set; }
    public decimal TotalSpent { get; set; }
    public string Role => IsAdmin ? "Admin" : "Üye";
}

/// <summary>Admin paneli üst özeti.</summary>
public record AdminStats(int Users, int ActiveBookings, decimal Revenue, int UpcomingTickets, int CancelledTrips);

public class City
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Country { get; set; } = "";
    public string Region { get; set; } = "";
    public double Lat { get; set; }
    public double Lon { get; set; }
    public bool HasAirport { get; set; }
    public bool HasTrain { get; set; }
    public string Tags { get; set; } = "";
    public string BestSeason { get; set; } = "";
    public string Description { get; set; } = "";
    public string Attractions { get; set; } = "";

    public bool IsDomestic => Country == "Türkiye";
    /// <summary>81 ilden biri mi? Katalogdaki 6 tatil bölgesi il değildir.</summary>
    public bool IsProvince => IsDomestic && Name is not ("Bodrum" or "Fethiye" or "Kaş" or "Kapadokya" or "Pamukkale" or "Safranbolu");
    public string Display => IsDomestic ? Name : $"{Name} ({Country})";
    public string[] TagList => Tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    public string[] AttractionList => Attractions.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    public override string ToString() => Display;
}

public class Trip
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Type { get; set; } = "";      // Uçak, Otobüs, Tren
    public string Company { get; set; } = "";
    public int FromCityId { get; set; }
    public int ToCityId { get; set; }
    public string FromCity { get; set; } = "";
    public string ToCity { get; set; } = "";
    public DateTime DepartTime { get; set; }
    public DateTime ArriveTime { get; set; }
    public decimal Price { get; set; }
    public int TotalSeats { get; set; }
    public int SoldSeats { get; set; }

    /// <summary>Verinin nereden geldiği: "Ignav" (gerçek uçuş), "CollectAPI" (güncel otobüs seferi) ya da "Simülasyon" (uygulamanın ürettiği).</summary>
    public string Source { get; set; } = SimulatedSource;
    public const string SimulatedSource = "Simülasyon";

    /// <summary>"Aktif" ya da admin tarafından iptal edildiyse "İptal".</summary>
    public string Status { get; set; } = "Aktif";
    public bool IsCancelled => Status == "İptal";
    public string Occupancy => $"{SoldSeats} / {TotalSeats}";
    public bool IsReal => Source != SimulatedSource;

    public int FreeSeats => TotalSeats - SoldSeats;
    public string Direction { get; set; } = "Gidiş";
    public string Duration
    {
        get
        {
            var t = ArriveTime - DepartTime;
            return t.TotalHours >= 1 ? $"{(int)t.TotalHours} sa {t.Minutes} dk" : $"{t.Minutes} dk";
        }
    }
    public string Icon => Type switch { "Uçak" => "✈", "Tren" => "🚆", _ => "🚌" };
    public string Summary => $"{Icon} {Company} {Code} • {FromCity} → {ToCity} • {DepartTime:dd.MM HH:mm} ({Duration})";
}

public class Hotel
{
    public int Id { get; set; }
    public int CityId { get; set; }
    public string CityName { get; set; } = "";
    public string Name { get; set; } = "";
    public int Stars { get; set; }
    public decimal PricePerNight { get; set; }
    public double Rating { get; set; }
    public string Features { get; set; } = "";

    /// <summary>Gerçek otellerin kaynağı.</summary>
    public const string RealSource = "OpenStreetMap";
    public string Source { get; set; } = "Örnek";
    public bool IsReal => Source == RealSource;
    public double? Lat { get; set; }
    public double? Lon { get; set; }

    /// <summary>Yıldızı bilinmeyen otelde boş kalır.</summary>
    public string StarText => new string('★', Stars);
    /// <summary>Paket seçimindeki sıralama puanı: puan yoksa yıldızdan, o da yoksa ortalama kabul edilir.</summary>
    public double Score => Rating > 0 ? Rating : 6.8 + (Stars == 0 ? 2.5 : Stars) * 0.4;
    // Arama sırasında doldurulur
    public int Nights { get; set; }
    public decimal TotalPrice { get; set; }
    /// <summary>Aranan tarihlerin en dolu gecesinde boş kalan oda.</summary>
    public int FreeRooms { get; set; }

    /// <summary>Otelin satılabilen oda sayısı. Gerçek sayı bilinmediği için yıldıza göre tahmin edilir (3★ 34, 5★ 50).</summary>
    public int TotalRooms => 10 + (Stars == 0 ? 2 : Stars) * 8;
    /// <summary>İki kişiye bir oda.</summary>
    public static int RoomsFor(int people) => Math.Max(1, (people + 1) / 2);
}

/// <summary>Bir şehirdeki gezilecek yer (müze, kale, cami, seyir noktası...).</summary>
public class Place
{
    public int Id { get; set; }
    public int CityId { get; set; }
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "";
    public double Lat { get; set; }
    public double Lon { get; set; }
    /// <summary>Türkçe Vikipedi sayfasının başlığı; yoksa boş.</summary>
    public string Wiki { get; set; } = "";
}

/// <summary>Vikipedi'den kısa tanıtım.</summary>
public record WikiInfo(string Title, string Text, string PageUrl, byte[]? Image);

/// <summary>Bir saatin hava tahmini.</summary>
public record WeatherHour(DateTime Time, double Temp, int RainChance, int Code)
{
    public (string icon, string text) Look =>
        Code == 0 && Time.Hour is (< 7 or >= 19) ? ("🌙", "Açık") : WeatherDay.Describe(Code);
}

/// <summary>Bir günün hava tahmini. Tahmin yapılamayan günlerde Code boştur.</summary>
public record WeatherDay(DateTime Date, double Max, double Min, int RainChance, int? Code, List<WeatherHour> Hours)
{
    public bool IsKnown => Code != null;
    public (string icon, string text) Look => Describe(Code);

    public static WeatherDay Unknown(DateTime date) => new(date, 0, 0, 0, null, []);

    /// <summary>WMO hava kodunun simgesi ve kısa açıklaması.</summary>
    public static (string icon, string text) Describe(int? code) => code switch
    {
        null => ("❔", "Hava durumu bilinmiyor"),
        0 => ("☀", "Açık"),
        1 or 2 => ("⛅", "Parçalı bulutlu"),
        45 or 48 => ("🌫", "Sisli"),
        >= 51 and <= 57 => ("🌦", "Çisenti"),
        >= 61 and <= 67 => ("🌧", "Yağmurlu"),
        >= 71 and <= 77 => ("❄", "Kar yağışlı"),
        >= 80 and <= 82 => ("🌧", "Sağanak"),
        85 or 86 => ("❄", "Kar sağanağı"),
        >= 95 => ("⛈", "Gök gürültülü"),
        _ => ("☁", "Bulutlu")
    };
}

public class Booking
{
    public int Id { get; set; }
    public string Pnr { get; set; } = "";
    public string Kind { get; set; } = "";       // Bilet, Otel
    public string Title { get; set; } = "";
    public string Detail { get; set; } = "";
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public int People { get; set; }
    public decimal TotalPrice { get; set; }
    public string Status { get; set; } = "";
    public string PackageCode { get; set; } = "";
    public DateTime CreatedAt { get; set; }

    // Bilet rezervasyonlarında seferin ayrıntıları ("Seferlerim" kartları için)
    public string TripType { get; set; } = "";
    public string Company { get; set; } = "";
    public string TripCode { get; set; } = "";
    public string FromCity { get; set; } = "";
    public string ToCity { get; set; } = "";
    public string Seats { get; set; } = "";

    // Rezervasyonun sahibi (admin paneli ve iptal e-postası)
    public int UserId { get; set; }
    public EmailState UserEmailState { get; set; }
    public string UserName { get; set; } = "";
    public string UserEmail { get; set; } = "";

    public bool IsTicket => Kind == "Bilet";
    public bool IsCancelled => Status == "İptal";
    public bool IsUpcoming => !IsCancelled && StartDate > Clock.Now;
    public string Icon => TripType switch { "Uçak" => "✈", "Tren" => "🚆", "Otobüs" => "🚌", _ => "🏨" };
}

public class TravelPlan
{
    private string _title = "";

    public int Id { get; set; }
    public string Title
    {
        get => _title;
        set => _title = (value ?? "").Trim();
    }
    public string CityName { get; set; } = "";
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string PlanText { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public int Days => Math.Max(1, (EndDate.Date - StartDate.Date).Days);

    /// <summary>Kaydetmeden önce kuralları denetler; uymuyorsa açıklayıcı mesajla hata fırlatır.</summary>
    public void Validate()
    {
        if (Title.Length < 3) throw new ArgumentException("Plan başlığı en az 3 karakter olmalı.");
        if (Title.Length > 120) throw new ArgumentException("Plan başlığı en fazla 120 karakter olabilir.");
        if (EndDate.Date <= StartDate.Date) throw new ArgumentException("Dönüş tarihi gidişten sonra olmalı.");
        if ((EndDate.Date - StartDate.Date).TotalDays > 21) throw new ArgumentException("En fazla 21 günlük gezi planlanabilir.");
        if (string.IsNullOrWhiteSpace(PlanText)) throw new ArgumentException("Plan metni boş olamaz.");
    }
}

/// <summary>Kullanıcının sepete koyduğu tek kalem (bilet ya da otel).</summary>
public class CartItem
{
    public Trip? Trip { get; set; }
    public Hotel? Hotel { get; set; }
    public DateTime CheckIn { get; set; }
    public DateTime CheckOut { get; set; }
    private int _people = 1;
    /// <summary>Yolcu / misafir sayısı (1-9).</summary>
    public int People
    {
        get => _people;
        set => _people = value is >= TripRequest.MinPeople and <= TripRequest.MaxPeople
            ? value
            : throw new ArgumentOutOfRangeException(nameof(People), $"Kişi sayısı {TripRequest.MinPeople}-{TripRequest.MaxPeople} arasında olmalı.");
    }

    /// <summary>Kullanıcının seçtiği koltuklar (yalnızca bilet). Boşsa koltuğu uygulama verir.</summary>
    public List<string> Seats { get; set; } = [];

    public decimal Total => Trip != null
        ? Trip.Price * People
        : (Hotel!.PricePerNight * Math.Max(1, (CheckOut - CheckIn).Days) * RoomCount);
    public int RoomCount => Hotel.RoomsFor(People);
    /// <summary>Gidiş mi dönüş mü (Bilet Ara'daki uzun yön başlığından da anlaşılır).</summary>
    public string Leg => Trip?.Direction.Contains("Dönüş") == true ? "Dönüş" : "Gidiş";
    public string Title => Trip != null
        ? $"{Trip.Icon} {Leg}: {Trip.Company} {Trip.Code}"
        : $"🏨 {Hotel!.Name} {Hotel.StarText}";
    public string Detail => Trip != null
        ? $"{Trip.FromCity} → {Trip.ToCity}, {Trip.DepartTime:dd.MM.yyyy HH:mm}, {People} yolcu"
        : $"{Hotel!.CityName}, {CheckIn:dd.MM.yyyy} - {CheckOut:dd.MM.yyyy} ({(CheckOut - CheckIn).Days} gece), {RoomCount} oda / {People} kişi";
}

/// <summary>Yapay zekânın (ya da çevrimdışı motorun) döndürdüğü gezi önerisi.</summary>
public class Recommendation
{
    public int CityId { get; set; }
    public City? City { get; set; }
    public string Title { get; set; } = "";
    public string Reason { get; set; } = "";
    public List<string> Highlights { get; set; } = new();
    public List<PlanDay> DailyPlan { get; set; } = new();
    public int EstimatedDailyCost { get; set; }
    public string Source { get; set; } = "";

    public string CityText => City?.Display ?? "";
    public string PlanText()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(Title);
        sb.AppendLine();
        sb.AppendLine(Reason);
        if (Highlights.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Öne çıkanlar:");
            foreach (var h in Highlights) sb.AppendLine("  • " + h);
        }
        if (DailyPlan.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Gün gün plan:");
            foreach (var d in DailyPlan)
            {
                sb.AppendLine($"  {d.Day}. gün – {d.Title}");
                foreach (var a in d.Activities) sb.AppendLine("      - " + a);
            }
        }
        if (EstimatedDailyCost > 0)
        {
            sb.AppendLine();
            sb.AppendLine($"Tahmini günlük harcama (kişi başı, ulaşım/konaklama hariç): ~{EstimatedDailyCost:N0} ₺");
        }
        return sb.ToString();
    }
}

public class PlanDay
{
    public int Day { get; set; }
    public string Title { get; set; } = "";
    public List<string> Activities { get; set; } = new();
}

/// <summary>Kullanıcının Keşfet ekranında doldurduğu gezi isteği.</summary>
public class TripRequest
{
    public const int MinPeople = 1, MaxPeople = 9, MaxDays = 21;

    private int _people = 1;
    private decimal _budget;

    public City Origin { get; set; } = null!;
    public DateTime Start { get; set; }
    public DateTime End { get; set; }

    public int People
    {
        get => _people;
        set => _people = value is >= MinPeople and <= MaxPeople
            ? value
            : throw new ArgumentOutOfRangeException(nameof(People), $"Kişi sayısı {MinPeople}-{MaxPeople} arasında olmalı.");
    }

    /// <summary>Toplam bütçe (TL). 0 = belirtilmedi.</summary>
    public decimal Budget
    {
        get => _budget;
        set => _budget = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(Budget), "Bütçe negatif olamaz.");
    }
    public List<string> Interests { get; set; } = new();
    public string Note { get; set; } = "";
    public bool DomesticOnly { get; set; }
    public bool Surprise { get; set; }
    public int Nights => Math.Max(1, (End.Date - Start.Date).Days);

    /// <summary>İsteğin tutarlı olduğunu denetler; değilse açıklayıcı mesajla hata fırlatır.</summary>
    public void Validate()
    {
        if (Origin == null) throw new ArgumentException("Kalkış şehri seçilmeli.");
        if (End.Date <= Start.Date) throw new ArgumentException("Dönüş tarihi gidişten sonra olmalı.");
        if ((End.Date - Start.Date).TotalDays > MaxDays) throw new ArgumentException($"En fazla {MaxDays} günlük gezi planlanabilir.");
    }
}
