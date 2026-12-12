namespace GeziRota.Models;

public class User
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
}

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

    public string StarText => new string('★', Stars);
    // Arama sırasında doldurulur
    public int Nights { get; set; }
    public decimal TotalPrice { get; set; }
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
}

public class TravelPlan
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string CityName { get; set; } = "";
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string PlanText { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

/// <summary>Kullanıcının sepete koyduğu tek kalem (bilet ya da otel).</summary>
public class CartItem
{
    public Trip? Trip { get; set; }
    public Hotel? Hotel { get; set; }
    public DateTime CheckIn { get; set; }
    public DateTime CheckOut { get; set; }
    public int People { get; set; } = 1;

    public decimal Total => Trip != null
        ? Trip.Price * People
        : (Hotel!.PricePerNight * Math.Max(1, (CheckOut - CheckIn).Days) * RoomCount);
    public int RoomCount => Math.Max(1, (People + 1) / 2);
    public string Title => Trip != null
        ? $"{Trip.Icon} {Trip.Direction}: {Trip.Company} {Trip.Code}"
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

public class TripRequest
{
    public City Origin { get; set; } = null!;
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
    public int People { get; set; } = 1;
    public decimal Budget { get; set; }
    public List<string> Interests { get; set; } = new();
    public string Note { get; set; } = "";
    public bool DomesticOnly { get; set; }
    public bool Surprise { get; set; }
    public int Nights => Math.Max(1, (End.Date - Start.Date).Days);
}
