using System.Globalization;
using GeziRota.Data;
using GeziRota.Models;
using Microsoft.Data.Sqlite;

namespace GeziRota.Services;

/// <summary>Sefer, otel, rezervasyon ve plan işlemleri.</summary>
public static class TravelRepository
{
    private static List<City>? _cities;

    public static IReadOnlyList<City> Cities => _cities ??= LoadCities();
    public static City? CityById(int id) => Cities.FirstOrDefault(c => c.Id == id);

    private static List<City> LoadCities()
    {
        using var con = Database.Open();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT Id,Name,Country,Region,Lat,Lon,HasAirport,HasTrain,Tags,BestSeason,Description,Attractions FROM Cities ORDER BY Country <> 'Türkiye', Name";
        using var r = cmd.ExecuteReader();
        var list = new List<City>();
        while (r.Read())
            list.Add(new City
            {
                Id = r.GetInt32(0), Name = r.GetString(1), Country = r.GetString(2), Region = r.GetString(3),
                Lat = r.GetDouble(4), Lon = r.GetDouble(5), HasAirport = r.GetInt32(6) == 1, HasTrain = r.GetInt32(7) == 1,
                Tags = r.GetString(8), BestSeason = r.GetString(9), Description = r.GetString(10), Attractions = r.GetString(11)
            });
        return list;
    }

    // ---------------------------------------------------------------- Seferler

    public static List<Trip> SearchTrips(int fromId, int toId, DateTime day, string? type = null)
    {
        if (fromId == toId) return new();
        EnsureTrips(fromId, toId, day.Date);

        using var con = Database.Open();
        using var cmd = con.CreateCommand();
        cmd.CommandText = """
            SELECT t.Id,t.Code,t.Type,t.Company,t.FromCityId,t.ToCityId,f.Name,d.Name,t.DepartTime,t.ArriveTime,t.Price,t.TotalSeats,
                   IFNULL((SELECT SUM(b.People) FROM Bookings b WHERE b.TripId = t.Id AND b.Status = 'Aktif'),0)
            FROM Trips t JOIN Cities f ON f.Id = t.FromCityId JOIN Cities d ON d.Id = t.ToCityId
            WHERE t.FromCityId = $f AND t.ToCityId = $t AND t.DepartTime >= $d1 AND t.DepartTime < $d2
            ORDER BY t.DepartTime
            """;
        cmd.Parameters.AddWithValue("$f", fromId);
        cmd.Parameters.AddWithValue("$t", toId);
        cmd.Parameters.AddWithValue("$d1", day.Date.ToString("s"));
        cmd.Parameters.AddWithValue("$d2", day.Date.AddDays(1).ToString("s"));
        var list = new List<Trip>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var t = new Trip
            {
                Id = r.GetInt32(0), Code = r.GetString(1), Type = r.GetString(2), Company = r.GetString(3),
                FromCityId = r.GetInt32(4), ToCityId = r.GetInt32(5), FromCity = r.GetString(6), ToCity = r.GetString(7),
                DepartTime = DateTime.Parse(r.GetString(8), CultureInfo.InvariantCulture),
                ArriveTime = DateTime.Parse(r.GetString(9), CultureInfo.InvariantCulture),
                Price = (decimal)r.GetDouble(10), TotalSeats = r.GetInt32(11), SoldSeats = r.GetInt32(12)
            };
            if (type == null || type == "Tümü" || t.Type == type) list.Add(t);
        }
        return list;
    }

    /// <summary>
    /// Bir güzergâh için o günün seferleri yoksa üretir. Aynı gün/güzergâh için hep aynı seferler çıkar
    /// (tohum sabit), satılan koltuklar veritabanında tutulur.
    /// </summary>
    private static void EnsureTrips(int fromId, int toId, DateTime day)
    {
        using var con = Database.Open();
        using (var chk = con.CreateCommand())
        {
            chk.CommandText = "SELECT COUNT(*) FROM GeneratedRoutes WHERE FromCityId=$f AND ToCityId=$t AND Day=$d";
            chk.Parameters.AddWithValue("$f", fromId);
            chk.Parameters.AddWithValue("$t", toId);
            chk.Parameters.AddWithValue("$d", day.ToString("yyyy-MM-dd"));
            if (Convert.ToInt32(chk.ExecuteScalar()) > 0) return;
        }

        var from = CityById(fromId)!;
        var to = CityById(toId)!;
        var km = Distance(from, to);
        var rnd = new Random(unchecked(fromId * 7919 + toId * 104729 + day.DayOfYear * 31 + day.Year));
        var trips = new List<Trip>();
        bool domestic = from.IsDomestic && to.IsDomestic;

        if (from.HasAirport && to.HasAirport && km > 250)
        {
            string[] airlines = domestic ? ["THY", "Pegasus", "AJet", "SunExpress"] : ["THY", "Pegasus", "AJet"];
            int count = rnd.Next(2, 5);
            for (int i = 0; i < count; i++)
            {
                var airline = airlines[rnd.Next(airlines.Length)];
                var dep = day.AddHours(6 + i * (15.0 / count) + rnd.NextDouble() * 1.5);
                dep = RoundTo5(dep);
                var hours = 0.75 + km / 780.0;
                var price = domestic ? 850 + km * 1.6 : 3200 + km * 2.1;
                trips.Add(new Trip
                {
                    Type = "Uçak", Company = airline,
                    Code = airline switch { "THY" => "TK", "Pegasus" => "PC", "AJet" => "VF", _ => "XQ" } + rnd.Next(100, 999),
                    DepartTime = dep, ArriveTime = RoundTo5(dep.AddHours(hours)),
                    Price = Math.Round((decimal)(price * (0.8 + rnd.NextDouble() * 0.6)) / 10m) * 10m,
                    TotalSeats = 180
                });
            }
        }

        if (domestic && km < 1600)
        {
            string[] firms = ["Metro Turizm", "Kamil Koç", "Pamukkale Turizm", "Ulusoy", "Varan"];
            int count = rnd.Next(3, 6);
            for (int i = 0; i < count; i++)
            {
                var dep = RoundTo5(day.AddHours(7 + i * (16.0 / count) + rnd.NextDouble()));
                var hours = Math.Max(1, km / 68.0);
                trips.Add(new Trip
                {
                    Type = "Otobüs", Company = firms[rnd.Next(firms.Length)], Code = "OT" + rnd.Next(1000, 9999),
                    DepartTime = dep, ArriveTime = RoundTo5(dep.AddHours(hours)),
                    Price = Math.Round((decimal)((250 + km * 1.05) * (0.9 + rnd.NextDouble() * 0.25)) / 10m) * 10m,
                    TotalSeats = 40
                });
            }
        }

        if (domestic && from.HasTrain && to.HasTrain)
        {
            bool yht = km < 700;
            int count = yht ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                var dep = RoundTo5(day.AddHours(yht ? 7 + i * 8 : 17.5));
                var hours = km / (yht ? 160.0 : 45.0);
                trips.Add(new Trip
                {
                    Type = "Tren", Company = yht ? "TCDD YHT" : "TCDD Doğu Ekspresi", Code = (yht ? "YHT" : "DE") + rnd.Next(10, 99),
                    DepartTime = dep, ArriveTime = RoundTo5(dep.AddHours(hours)),
                    Price = Math.Round((decimal)(yht ? 300 + km * 0.9 : 500 + km * 0.6) / 10m) * 10m,
                    TotalSeats = yht ? 400 : 220
                });
            }
        }

        using var tx = con.BeginTransaction();
        foreach (var t in trips)
        {
            using var ins = con.CreateCommand();
            ins.Transaction = tx;
            ins.CommandText = """
                INSERT INTO Trips(Code,Type,Company,FromCityId,ToCityId,DepartTime,ArriveTime,Price,TotalSeats)
                VALUES($c,$ty,$co,$f,$t,$d,$a,$p,$s)
                """;
            ins.Parameters.AddWithValue("$c", t.Code);
            ins.Parameters.AddWithValue("$ty", t.Type);
            ins.Parameters.AddWithValue("$co", t.Company);
            ins.Parameters.AddWithValue("$f", fromId);
            ins.Parameters.AddWithValue("$t", toId);
            ins.Parameters.AddWithValue("$d", t.DepartTime.ToString("s"));
            ins.Parameters.AddWithValue("$a", t.ArriveTime.ToString("s"));
            ins.Parameters.AddWithValue("$p", (double)t.Price);
            ins.Parameters.AddWithValue("$s", t.TotalSeats);
            ins.ExecuteNonQuery();
        }
        using (var mark = con.CreateCommand())
        {
            mark.Transaction = tx;
            mark.CommandText = "INSERT INTO GeneratedRoutes(FromCityId,ToCityId,Day) VALUES($f,$t,$d)";
            mark.Parameters.AddWithValue("$f", fromId);
            mark.Parameters.AddWithValue("$t", toId);
            mark.Parameters.AddWithValue("$d", day.ToString("yyyy-MM-dd"));
            mark.ExecuteNonQuery();
        }
        tx.Commit();
    }

    private static DateTime RoundTo5(DateTime d) => new(d.Year, d.Month, d.Day, d.Hour, d.Minute / 5 * 5, 0);

    public static double Distance(City a, City b)
    {
        const double R = 6371;
        double dLat = (b.Lat - a.Lat) * Math.PI / 180, dLon = (b.Lon - a.Lon) * Math.PI / 180;
        double h = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                   Math.Cos(a.Lat * Math.PI / 180) * Math.Cos(b.Lat * Math.PI / 180) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return R * 2 * Math.Atan2(Math.Sqrt(h), Math.Sqrt(1 - h)) * 1.15; // karayolu/rota payı
    }

    // ---------------------------------------------------------------- Oteller

    public static List<Hotel> SearchHotels(int cityId, DateTime checkIn, DateTime checkOut, int people)
    {
        int nights = Math.Max(1, (checkOut.Date - checkIn.Date).Days);
        int rooms = Math.Max(1, (people + 1) / 2);
        using var con = Database.Open();
        using var cmd = con.CreateCommand();
        cmd.CommandText = """
            SELECT h.Id,h.CityId,c.Name,h.Name,h.Stars,h.PricePerNight,h.Rating,h.Features
            FROM Hotels h JOIN Cities c ON c.Id = h.CityId WHERE h.CityId = $c ORDER BY h.Rating DESC
            """;
        cmd.Parameters.AddWithValue("$c", cityId);
        using var r = cmd.ExecuteReader();
        var list = new List<Hotel>();
        // Yaz/kış sezonu fiyat etkisi
        var season = checkIn.Month is 6 or 7 or 8 ? 1.25m : checkIn.Month is 12 or 1 or 2 ? 0.9m : 1m;
        while (r.Read())
        {
            var price = Math.Round((decimal)r.GetDouble(5) * season / 10m) * 10m;
            list.Add(new Hotel
            {
                Id = r.GetInt32(0), CityId = r.GetInt32(1), CityName = r.GetString(2), Name = r.GetString(3),
                Stars = r.GetInt32(4), PricePerNight = price, Rating = r.GetDouble(6), Features = r.GetString(7),
                Nights = nights, TotalPrice = price * nights * rooms
            });
        }
        return list;
    }

    // ---------------------------------------------------------------- Paket önerisi

    /// <summary>
    /// "Bu bileti alırsan burada kalırsın": gidiş + dönüş + otelden oluşan en uygun paketi seçer.
    /// </summary>
    public static (Trip? outbound, Trip? inbound, Hotel? hotel) SuggestPackage(TripRequest req, City dest,
        List<Trip> outTrips, List<Trip> backTrips, List<Hotel> hotels)
    {
        int people = req.People;
        // Uçak varsa ve mesafe uzunsa uçağı, değilse en ucuz/rahat seçeneği tercih et
        Trip? Pick(List<Trip> trips, bool outbound) => trips
            .Where(t => t.FreeSeats >= people)
            .OrderBy(t => (double)t.Price + (t.ArriveTime - t.DepartTime).TotalHours * 250
                          + (outbound ? (t.DepartTime.Hour < 7 ? 400 : 0) : (t.DepartTime.Hour < 10 ? 300 : 0)))
            .FirstOrDefault();

        var o = Pick(outTrips, true);
        var b = Pick(backTrips, false);
        var transport = (o?.Price ?? 0) * people + (b?.Price ?? 0) * people;

        Hotel? h;
        if (req.Budget > 0)
        {
            var left = req.Budget - transport;
            h = hotels.Where(x => x.TotalPrice <= left).OrderByDescending(x => x.Rating).ThenBy(x => x.TotalPrice).FirstOrDefault()
                ?? hotels.OrderBy(x => x.TotalPrice).FirstOrDefault();
        }
        else
        {
            h = hotels.OrderByDescending(x => x.Rating / (double)Math.Max(1, x.PricePerNight) * 1000 + x.Rating).FirstOrDefault();
        }
        return (o, b, h);
    }

    // ---------------------------------------------------------------- Rezervasyon

    public static string CreateBookings(int userId, IEnumerable<CartItem> items)
    {
        var list = items.ToList();
        var packageCode = list.Count > 1 ? "PKT-" + NewCode(6) : "";
        string firstPnr = "";

        using var con = Database.Open();
        using var tx = con.BeginTransaction();
        foreach (var item in list)
        {
            if (item.Trip != null)
            {
                using var chk = con.CreateCommand();
                chk.Transaction = tx;
                chk.CommandText = "SELECT TotalSeats - IFNULL((SELECT SUM(People) FROM Bookings WHERE TripId=$t AND Status='Aktif'),0) FROM Trips WHERE Id=$t";
                chk.Parameters.AddWithValue("$t", item.Trip.Id);
                var free = Convert.ToInt32(chk.ExecuteScalar());
                if (free < item.People)
                    throw new InvalidOperationException($"{item.Trip.Code} seferinde yeterli boş koltuk kalmadı ({free} koltuk).");
            }

            var pnr = NewCode(6);
            if (firstPnr == "") firstPnr = pnr;
            using var cmd = con.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO Bookings(UserId,Pnr,Kind,TripId,HotelId,StartDate,EndDate,People,Seats,TotalPrice,Status,PackageCode,CreatedAt)
                VALUES($u,$p,$k,$t,$h,$s,$e,$pe,$se,$tp,'Aktif',$pk,$c)
                """;
            cmd.Parameters.AddWithValue("$u", userId);
            cmd.Parameters.AddWithValue("$p", pnr);
            cmd.Parameters.AddWithValue("$k", item.Trip != null ? "Bilet" : "Otel");
            cmd.Parameters.AddWithValue("$t", (object?)item.Trip?.Id ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$h", (object?)item.Hotel?.Id ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$s", (item.Trip?.DepartTime ?? item.CheckIn).ToString("s"));
            cmd.Parameters.AddWithValue("$e", item.Trip != null ? DBNull.Value : item.CheckOut.ToString("s"));
            cmd.Parameters.AddWithValue("$pe", item.People);
            cmd.Parameters.AddWithValue("$se", item.Trip != null ? AssignSeats(con, tx, item.Trip, item.People) : DBNull.Value);
            cmd.Parameters.AddWithValue("$tp", (double)item.Total);
            cmd.Parameters.AddWithValue("$pk", packageCode);
            cmd.Parameters.AddWithValue("$c", DateTime.Now.ToString("s"));
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
        return packageCode != "" ? packageCode : firstPnr;
    }

    private static string AssignSeats(SqliteConnection con, SqliteTransaction tx, Trip trip, int people)
    {
        using var cmd = con.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT IFNULL(SUM(People),0) FROM Bookings WHERE TripId=$t AND Status='Aktif'";
        cmd.Parameters.AddWithValue("$t", trip.Id);
        int sold = Convert.ToInt32(cmd.ExecuteScalar());
        int perRow = trip.Type == "Otobüs" ? 3 : trip.Type == "Tren" ? 4 : 6;
        var seats = new List<string>();
        for (int i = 0; i < people; i++)
        {
            int n = sold + i;
            seats.Add($"{n / perRow + 1}{(char)('A' + n % perRow)}");
        }
        return string.Join(", ", seats);
    }

    private static string NewCode(int len)
    {
        const string chars = "ABCDEFGHJKLMNPRSTUVYZ23456789";
        return new string(Enumerable.Range(0, len).Select(_ => chars[System.Security.Cryptography.RandomNumberGenerator.GetInt32(chars.Length)]).ToArray());
    }

    public static List<Booking> GetBookings(int userId)
    {
        using var con = Database.Open();
        using var cmd = con.CreateCommand();
        cmd.CommandText = """
            SELECT b.Id,b.Pnr,b.Kind,b.StartDate,b.EndDate,b.People,b.Seats,b.TotalPrice,b.Status,IFNULL(b.PackageCode,''),b.CreatedAt,
                   t.Type,t.Company,t.Code,f.Name,d.Name,t.ArriveTime, h.Name,h.Stars,hc.Name
            FROM Bookings b
            LEFT JOIN Trips t ON t.Id=b.TripId LEFT JOIN Cities f ON f.Id=t.FromCityId LEFT JOIN Cities d ON d.Id=t.ToCityId
            LEFT JOIN Hotels h ON h.Id=b.HotelId LEFT JOIN Cities hc ON hc.Id=h.CityId
            WHERE b.UserId=$u ORDER BY b.StartDate DESC
            """;
        cmd.Parameters.AddWithValue("$u", userId);
        using var r = cmd.ExecuteReader();
        var list = new List<Booking>();
        while (r.Read())
        {
            var b = new Booking
            {
                Id = r.GetInt32(0), Pnr = r.GetString(1), Kind = r.GetString(2),
                StartDate = DateTime.Parse(r.GetString(3), CultureInfo.InvariantCulture),
                EndDate = r.IsDBNull(4) ? null : DateTime.Parse(r.GetString(4), CultureInfo.InvariantCulture),
                People = r.GetInt32(5), TotalPrice = (decimal)r.GetDouble(7), Status = r.GetString(8),
                PackageCode = r.GetString(9), CreatedAt = DateTime.Parse(r.GetString(10), CultureInfo.InvariantCulture)
            };
            if (b.Kind == "Bilet")
            {
                b.Title = $"{r.GetString(11)} • {r.GetString(12)} {r.GetString(13)}";
                b.Detail = $"{r.GetString(14)} → {r.GetString(15)}, koltuk: {(r.IsDBNull(6) ? "-" : r.GetString(6))}";
                b.EndDate = DateTime.Parse(r.GetString(16), CultureInfo.InvariantCulture);
            }
            else
            {
                b.Title = $"Otel • {r.GetString(17)} {new string('★', r.GetInt32(18))}";
                b.Detail = $"{r.GetString(19)}, {((b.EndDate ?? b.StartDate) - b.StartDate).Days} gece";
            }
            list.Add(b);
        }
        return list;
    }

    public static void CancelBooking(int userId, int bookingId)
    {
        using var con = Database.Open();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "UPDATE Bookings SET Status='İptal' WHERE Id=$i AND UserId=$u";
        cmd.Parameters.AddWithValue("$i", bookingId);
        cmd.Parameters.AddWithValue("$u", userId);
        cmd.ExecuteNonQuery();
    }

    // ---------------------------------------------------------------- Planlar

    public static void SavePlan(int userId, Recommendation rec, TripRequest req)
    {
        using var con = Database.Open();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "INSERT INTO Plans(UserId,Title,CityId,StartDate,EndDate,PlanText,CreatedAt) VALUES($u,$t,$c,$s,$e,$p,$n)";
        cmd.Parameters.AddWithValue("$u", userId);
        cmd.Parameters.AddWithValue("$t", rec.Title);
        cmd.Parameters.AddWithValue("$c", rec.CityId);
        cmd.Parameters.AddWithValue("$s", req.Start.ToString("s"));
        cmd.Parameters.AddWithValue("$e", req.End.ToString("s"));
        cmd.Parameters.AddWithValue("$p", rec.PlanText());
        cmd.Parameters.AddWithValue("$n", DateTime.Now.ToString("s"));
        cmd.ExecuteNonQuery();
    }

    public static List<TravelPlan> GetPlans(int userId)
    {
        using var con = Database.Open();
        using var cmd = con.CreateCommand();
        cmd.CommandText = """
            SELECT p.Id,p.Title,c.Name,p.StartDate,p.EndDate,p.PlanText,p.CreatedAt
            FROM Plans p JOIN Cities c ON c.Id=p.CityId WHERE p.UserId=$u ORDER BY p.StartDate DESC
            """;
        cmd.Parameters.AddWithValue("$u", userId);
        using var r = cmd.ExecuteReader();
        var list = new List<TravelPlan>();
        while (r.Read())
            list.Add(new TravelPlan
            {
                Id = r.GetInt32(0), Title = r.GetString(1), CityName = r.GetString(2),
                StartDate = DateTime.Parse(r.GetString(3), CultureInfo.InvariantCulture),
                EndDate = DateTime.Parse(r.GetString(4), CultureInfo.InvariantCulture),
                PlanText = r.GetString(5), CreatedAt = DateTime.Parse(r.GetString(6), CultureInfo.InvariantCulture)
            });
        return list;
    }

    public static void DeletePlan(int userId, int planId)
    {
        using var con = Database.Open();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "DELETE FROM Plans WHERE Id=$i AND UserId=$u";
        cmd.Parameters.AddWithValue("$i", planId);
        cmd.Parameters.AddWithValue("$u", userId);
        cmd.ExecuteNonQuery();
    }
}
