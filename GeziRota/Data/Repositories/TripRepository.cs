using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.Data;

/// <summary>
/// Seferler. Bir güzergâhın o günkü seferleri ilk aramada üretilip veritabanına yazılır;
/// tohum sabit olduğu için aynı gün/güzergâh için hep aynı seferler çıkar.
/// </summary>
public sealed class TripRepository(ICityRepository cities) : RepositoryBase, ITripRepository
{
    protected override string TableName => "Trips";

    public List<Trip> Search(int fromId, int toId, DateTime day, string? type = null)
    {
        if (fromId == toId) return new();
        EnsureTrips(fromId, toId, day.Date);

        using var con = Open();
        using var cmd = Command(con, """
            SELECT t.Id,t.Code,t.Type,t.Company,t.FromCityId,t.ToCityId,f.Name,d.Name,t.DepartTime,t.ArriveTime,t.Price,t.TotalSeats,
                   IFNULL((SELECT SUM(b.People) FROM Bookings b WHERE b.TripId = t.Id AND b.Status = 'Aktif'),0)
            FROM Trips t JOIN Cities f ON f.Id = t.FromCityId JOIN Cities d ON d.Id = t.ToCityId
            WHERE t.FromCityId = $f AND t.ToCityId = $t AND t.DepartTime >= $d1 AND t.DepartTime < $d2
            ORDER BY t.DepartTime
            """, ("$f", fromId), ("$t", toId), ("$d1", ToDb(day.Date)), ("$d2", ToDb(day.Date.AddDays(1))));
        var list = new List<Trip>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var t = new Trip
            {
                Id = r.GetInt32(0), Code = r.GetString(1), Type = r.GetString(2), Company = r.GetString(3),
                FromCityId = r.GetInt32(4), ToCityId = r.GetInt32(5), FromCity = r.GetString(6), ToCity = r.GetString(7),
                DepartTime = ParseDate(r.GetString(8)), ArriveTime = ParseDate(r.GetString(9)),
                Price = (decimal)r.GetDouble(10), TotalSeats = r.GetInt32(11), SoldSeats = r.GetInt32(12)
            };
            if (type == null || type == "Tümü" || t.Type == type) list.Add(t);
        }
        return list;
    }

    private void EnsureTrips(int fromId, int toId, DateTime day)
    {
        var dayKey = day.ToString("yyyy-MM-dd");
        var exists = Convert.ToInt32(Scalar("SELECT COUNT(*) FROM GeneratedRoutes WHERE FromCityId=$f AND ToCityId=$t AND Day=$d",
            ("$f", fromId), ("$t", toId), ("$d", dayKey)));
        if (exists > 0) return;

        var trips = Generate(cities.GetById(fromId)!, cities.GetById(toId)!, day);

        using var con = Open();
        using var tx = con.BeginTransaction();
        foreach (var t in trips)
        {
            using var ins = Command(con, """
                INSERT INTO Trips(Code,Type,Company,FromCityId,ToCityId,DepartTime,ArriveTime,Price,TotalSeats)
                VALUES($c,$ty,$co,$f,$t,$d,$a,$p,$s)
                """, ("$c", t.Code), ("$ty", t.Type), ("$co", t.Company), ("$f", fromId), ("$t", toId),
                ("$d", ToDb(t.DepartTime)), ("$a", ToDb(t.ArriveTime)), ("$p", (double)t.Price), ("$s", t.TotalSeats));
            ins.Transaction = tx;
            ins.ExecuteNonQuery();
        }
        using (var mark = Command(con, "INSERT INTO GeneratedRoutes(FromCityId,ToCityId,Day) VALUES($f,$t,$d)",
                   ("$f", fromId), ("$t", toId), ("$d", dayKey)))
        {
            mark.Transaction = tx;
            mark.ExecuteNonQuery();
        }
        tx.Commit();
    }

    private List<Trip> Generate(City from, City to, DateTime day)
    {
        var km = cities.Distance(from, to);
        var rnd = new Random(unchecked(from.Id * 7919 + to.Id * 104729 + day.DayOfYear * 31 + day.Year));
        var trips = new List<Trip>();
        bool domestic = from.IsDomestic && to.IsDomestic;

        if (from.HasAirport && to.HasAirport && km > 250)
        {
            string[] airlines = domestic ? ["THY", "Pegasus", "AJet", "SunExpress"] : ["THY", "Pegasus", "AJet"];
            int count = rnd.Next(2, 5);
            for (int i = 0; i < count; i++)
            {
                var airline = airlines[rnd.Next(airlines.Length)];
                var dep = RoundTo5(day.AddHours(6 + i * (15.0 / count) + rnd.NextDouble() * 1.5));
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
        return trips;
    }

    private static DateTime RoundTo5(DateTime d) => new(d.Year, d.Month, d.Day, d.Hour, d.Minute / 5 * 5, 0);
}
