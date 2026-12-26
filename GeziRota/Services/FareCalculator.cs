using System.Globalization;
using GeziRota.Models;

namespace GeziRota.Services;

/// <summary>
/// Gerçek fiyatı alınamayan seferlerin tahmini kişi başı fiyatı (TL).
/// Aralık 2026 fiyatlarına göre ayarlandı: otobüste bilet sitelerindeki güzergâh fiyatları, trende TCDD tarifesi,
/// uçakta Ignav'dan gelen gerçek fiyatlar ve iç hat tavan ücreti.
/// Aynı sefer için hep aynı fiyat çıkar.
/// </summary>
public static class FareCalculator
{
    /// <summary>Tahmin yöntemi değişince artırılır; kayıtlı tahmini fiyatlar bir kez yenilenir.</summary>
    public const int Version = 1;

    private const double MinBus = 500, MinFlight = 1500, DomesticFlightCap = 6990;

    /// <summary>Sık kullanılan güzergâhlarda otobüs fiyat aralığı (en düşük, olağan en yüksek).</summary>
    private static readonly Dictionary<(string, string), (double low, double high)> BusRoutes = new()
    {
        [("İstanbul", "Ankara")] = (550, 950), [("İstanbul", "Bursa")] = (500, 750),
        [("İstanbul", "İzmir")] = (980, 1500), [("İstanbul", "Antalya")] = (1150, 1750),
        [("İstanbul", "Trabzon")] = (1600, 2200), [("İstanbul", "Erzurum")] = (2400, 2800),
        [("Ankara", "İzmir")] = (600, 850), [("Ankara", "Bursa")] = (500, 700),
        [("Ankara", "Antalya")] = (850, 1100), [("Ankara", "Erzurum")] = (1330, 2000),
        [("Antalya", "İzmir")] = (700, 950), [("Erzurum", "Trabzon")] = (785, 1000),
        [("Erzurum", "Van")] = (1070, 1200)
    };

    /// <summary>TCDD'nin sabit tarifesi: YHT ve Doğu Ekspresi (pulman).</summary>
    private static readonly Dictionary<(string, string), double> TrainRoutes = new()
    {
        [("Ankara", "İstanbul")] = 990, [("Ankara", "Eskişehir")] = 511, [("Ankara", "Konya")] = 458,
        [("Eskişehir", "İstanbul")] = 639, [("Eskişehir", "Konya")] = 708, [("Konya", "İstanbul")] = 1442,
        [("Ankara", "Kars")] = 920,
        // Doğu Ekspresi'nin ara durakları için tarife bulunamadı; mesafeye göre oranlandı
        [("Ankara", "Erzurum")] = 770, [("Erzurum", "Kars")] = 260
    };

    public static decimal Estimate(string type, City from, City to, double km, DateTime depart, string code, DateTime today)
    {
        var rnd = new Random(Seed($"{code}|{from.Name}|{to.Name}|{depart:yyyyMMddHHmm}"));
        var price = type switch
        {
            "Tren" => Train(from, to, km),
            "Otobüs" => Math.Max(MinBus, Bus(from, to, km, rnd) * Demand(depart)),
            _ => Flight(from, to, km, rnd) * Demand(depart) * Closeness(depart, today)
        };
        if (type == "Uçak" && from.IsDomestic && to.IsDomestic) price = Math.Clamp(price, MinFlight, DomesticFlightCap);
        // TCDD tarifesi kuruşu kuruşuna uygulanır, diğerleri 10 TL'ye yuvarlanır
        return type == "Tren" ? Math.Round((decimal)price) : Math.Round((decimal)price / 10m) * 10m;
    }

    private static double Bus(City from, City to, double km, Random rnd)
    {
        var (low, high) = Find(BusRoutes, from, to) ?? ((300 + km * 1.6) * 0.88, (300 + km * 1.6) * 1.15);
        return low + (high - low) * rnd.NextDouble();
    }

    private static double Flight(City from, City to, double km, Random rnd)
    {
        var typical = from.IsDomestic && to.IsDomestic ? 2000 + km * 1.3 : 3200 + km * 2.1;
        return typical * (0.8 + rnd.NextDouble() * 0.5);
    }

    private static double Train(City from, City to, double km)
    {
        if (Find(TrainRoutes, from, to) is { } fare) return fare;
        // Doğu hattına Ankara'da aktarmayla gidilir: iki biletin toplamı
        var ankara = new City { Name = "Ankara" };
        return Find(TrainRoutes, from, ankara) + Find(TrainRoutes, ankara, to) ?? 250 + km * 1.8;
    }

    private static T? Find<T>(Dictionary<(string, string), T> table, City a, City b) where T : struct =>
        table.TryGetValue((a.Name, b.Name), out var v) || table.TryGetValue((b.Name, a.Name), out v) ? v : null;

    /// <summary>Yoğun günler daha pahalıdır: bayram ve yılbaşı çevresi, cuma ve pazar, yaz ayları.</summary>
    private static double Demand(DateTime day)
    {
        if (IsHoliday(day.Date)) return 1.25;
        var factor = day.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Sunday ? 1.1 : 1.0;
        return day.Month is 7 or 8 ? factor * 1.1 : factor;
    }

    private static bool IsHoliday(DateTime day)
    {
        if (day is { Month: 12, Day: >= 30 } or { Month: 1, Day: <= 2 }) return true;
        // Bayramlar hicri takvimden bulunur; öncesi ve sonrasındaki yolculuk günleri de sayılır
        var hijri = new UmAlQuraCalendar();
        if (day < hijri.MinSupportedDateTime.AddDays(5) || day > hijri.MaxSupportedDateTime.AddDays(-5)) return false;
        for (var i = -2; i <= 5; i++)
        {
            var d = day.AddDays(-i);
            var (month, dayOfMonth) = (hijri.GetMonth(d), hijri.GetDayOfMonth(d));
            if (month == 10 && dayOfMonth == 1 || month == 12 && dayOfMonth == 10) return true;
        }
        return false;
    }

    /// <summary>Uçak bileti kalkış yaklaştıkça pahalanır.</summary>
    private static double Closeness(DateTime depart, DateTime today) => (depart.Date - today.Date).Days switch
    {
        <= 3 => 1.3,
        <= 14 => 1.1,
        <= 45 => 1.0,
        _ => 0.9
    };

    /// <summary>string.GetHashCode her çalıştırmada değiştiği için sabit bir özet kullanılır.</summary>
    private static int Seed(string text)
    {
        unchecked
        {
            var h = 17;
            foreach (var c in text) h = h * 31 + c;
            return h;
        }
    }
}
