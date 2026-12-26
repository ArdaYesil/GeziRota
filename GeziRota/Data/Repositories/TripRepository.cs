using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.Data;

/// <summary>
/// Seferler. Bir güzergâhın o günkü seferleri ilk aramada hazırlanıp veritabanına yazılır, sonraki
/// aramalar veritabanından gelir (gerçek uçuş API'sinin kotası böylece korunur).
/// Uçuşlar mümkünse <see cref="IFlightProvider"/>'dan (Ignav) gerçek veriyle gelir;
/// anahtar yoksa ya da istek başarısız olursa uygulamanın ürettiği uçuşlar kullanılır.
/// Otobüs ve tren için herkese açık bir kaynak olmadığından bunlar her zaman üretilir.
/// </summary>
public sealed class TripRepository(ICityRepository cities, IFlightProvider? flights = null) : RepositoryBase, ITripRepository
{
    protected override string TableName => "Trips";

    public string? LastNotice { get; private set; }

    public List<Trip> Search(int fromId, int toId, DateTime day, string? type = null)
    {
        LastNotice = null;
        if (fromId == toId) return new();
        EnsureTrips(fromId, toId, day.Date);

        using var con = Open();
        using var cmd = Command(con, """
            SELECT t.Id,t.Code,t.Type,t.Company,t.FromCityId,t.ToCityId,f.Name,d.Name,t.DepartTime,t.ArriveTime,t.Price,t.TotalSeats,
                   IFNULL((SELECT SUM(b.People) FROM Bookings b WHERE b.TripId = t.Id AND b.Status = 'Aktif'),0), t.Source
            FROM Trips t JOIN Cities f ON f.Id = t.FromCityId JOIN Cities d ON d.Id = t.ToCityId
            WHERE t.FromCityId = $f AND t.ToCityId = $t AND t.DepartTime >= $d1 AND t.DepartTime < $d2
              AND t.Status = 'Aktif'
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
                Price = (decimal)r.GetDouble(10), TotalSeats = r.GetInt32(11), SoldSeats = r.GetInt32(12),
                Source = r.GetString(13)
            };
            if (type == null || type == "Tümü" || t.Type == type) list.Add(t);
        }
        return list;
    }

    // ---------- Admin paneli (yetki kontrolü AdminService'te yapılır)

    /// <summary>
    /// Veritabanındaki seferler; boş bırakılan filtre uygulanmaz. Tarih verilmezse bugünden sonraki seferler gelir.
    /// İptal edilenler de listelenir.
    /// </summary>
    public List<Trip> AdminSearch(int? fromId, int? toId, DateTime? day, string? type)
    {
        var where = new List<string>();
        var ps = new List<(string, object?)>();
        if (fromId is { } f) { where.Add("t.FromCityId = $f"); ps.Add(("$f", f)); }
        if (toId is { } to) { where.Add("t.ToCityId = $t"); ps.Add(("$t", to)); }
        if (type is { Length: > 0 } and not "Tümü") { where.Add("t.Type = $ty"); ps.Add(("$ty", type)); }
        var from = day?.Date ?? DateTime.Today;
        where.Add("t.DepartTime >= $d1"); ps.Add(("$d1", ToDb(from)));
        if (day != null) { where.Add("t.DepartTime < $d2"); ps.Add(("$d2", ToDb(from.AddDays(1)))); }

        using var con = Open();
        using var cmd = Command(con, $"""
            SELECT t.Id,t.Code,t.Type,t.Company,t.FromCityId,t.ToCityId,f.Name,d.Name,t.DepartTime,t.ArriveTime,t.Price,t.TotalSeats,
                   IFNULL((SELECT SUM(b.People) FROM Bookings b WHERE b.TripId = t.Id AND b.Status = 'Aktif'),0), t.Source, t.Status
            FROM Trips t JOIN Cities f ON f.Id = t.FromCityId JOIN Cities d ON d.Id = t.ToCityId
            WHERE {string.Join(" AND ", where)}
            ORDER BY t.DepartTime LIMIT 500
            """, ps.ToArray());
        var list = new List<Trip>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
            list.Add(new Trip
            {
                Id = r.GetInt32(0), Code = r.GetString(1), Type = r.GetString(2), Company = r.GetString(3),
                FromCityId = r.GetInt32(4), ToCityId = r.GetInt32(5), FromCity = r.GetString(6), ToCity = r.GetString(7),
                DepartTime = ParseDate(r.GetString(8)), ArriveTime = ParseDate(r.GetString(9)),
                Price = (decimal)r.GetDouble(10), TotalSeats = r.GetInt32(11), SoldSeats = r.GetInt32(12),
                Source = r.GetString(13), Status = r.GetString(14)
            });
        return list;
    }

    /// <summary>Kişi başı fiyatı değiştirir; önceden alınmış biletlerin tutarı değişmez.</summary>
    public void UpdatePrice(int tripId, decimal price) =>
        Execute("UPDATE Trips SET Price=$p WHERE Id=$i", ("$p", (double)price), ("$i", tripId));

    /// <summary>Seferi iptal eder ve o sefere ait aktif biletleri de iptal eder; iptal edilen bilet sayısını döndürür.</summary>
    public int CancelTrip(int tripId)
    {
        using var con = Open();
        using var tx = con.BeginTransaction();
        using var trip = Command(con, "UPDATE Trips SET Status='İptal' WHERE Id=$i", ("$i", tripId));
        trip.Transaction = tx;
        if (trip.ExecuteNonQuery() == 0) throw new InvalidOperationException("Sefer bulunamadı.");
        using var bookings = Command(con, "UPDATE Bookings SET Status='İptal' WHERE TripId=$i AND Status='Aktif'", ("$i", tripId));
        bookings.Transaction = tx;
        var affected = bookings.ExecuteNonQuery();
        tx.Commit();
        return affected;
    }

    /// <summary>Listeden değil doğrudan sayılır; <see cref="AdminSearch"/> en çok 500 sefer getirdiği için eksik kalırdı.</summary>
    public int CountCancelled() => Convert.ToInt32(Scalar(
        "SELECT COUNT(*) FROM Trips WHERE Status='İptal' AND DepartTime >= $d", ("$d", ToDb(DateTime.Today))));

    private void EnsureTrips(int fromId, int toId, DateTime day)
    {
        var dayKey = day.ToString("yyyy-MM-dd");
        var from = cities.GetById(fromId)!;
        var to = cities.GetById(toId)!;
        var realPossible = day >= DateTime.Today && flights is { IsConfigured: true } &&
                           flights.Supports(from) && flights.Supports(to) && HasFlightRoute(from, to);

        var existing = Scalar("SELECT RealFlights FROM GeneratedRoutes WHERE FromCityId=$f AND ToCityId=$t AND Day=$d",
            ("$f", fromId), ("$t", toId), ("$d", dayKey));
        var generated = existing != null;
        var hasReal = generated && Convert.ToInt32(existing) == 1;

        // Bu gün/güzergâh hazır ve (gerçek uçuşlar zaten alınmış ya da alınamayacaksa) bir şey yapma
        if (generated && (hasReal || !realPossible)) return;

        // Gerçek uçuşları dene; olmazsa üretilen uçuşlarla devam et
        List<Trip>? real = null;
        if (realPossible)
        {
            try { real = flights!.Search(from, to, day); }
            catch (FlightProviderException ex) { LastNotice = $"Gerçek uçuş verisi alınamadı, örnek uçuşlar gösteriliyor. ({ex.Message})"; }
        }

        var trips = new List<Trip>();
        if (!generated)
        {
            trips = Generate(from, to, day);
            if (real != null) trips.RemoveAll(t => t.Type == "Uçak");
        }
        if (real != null) trips.AddRange(real);

        using var con = Open();
        using var tx = con.BeginTransaction();
        if (generated && real != null)
        {
            // Daha önce üretilmiş uçuşları gerçekleriyle değiştir (rezervasyonu olanlara dokunma)
            using var del = Command(con, """
                DELETE FROM Trips WHERE FromCityId=$f AND ToCityId=$t AND Type='Uçak' AND Source=$sim
                  AND DepartTime >= $d1 AND DepartTime < $d2 AND Id NOT IN (SELECT TripId FROM Bookings WHERE TripId IS NOT NULL)
                """, ("$f", fromId), ("$t", toId), ("$sim", Trip.SimulatedSource), ("$d1", ToDb(day)), ("$d2", ToDb(day.AddDays(1))));
            del.Transaction = tx;
            del.ExecuteNonQuery();
        }
        foreach (var t in trips)
        {
            using var ins = Command(con, """
                INSERT INTO Trips(Code,Type,Company,FromCityId,ToCityId,DepartTime,ArriveTime,Price,TotalSeats,Source)
                VALUES($c,$ty,$co,$f,$t,$d,$a,$p,$s,$src)
                """, ("$c", t.Code), ("$ty", t.Type), ("$co", t.Company), ("$f", fromId), ("$t", toId),
                ("$d", ToDb(t.DepartTime)), ("$a", ToDb(t.ArriveTime)), ("$p", (double)t.Price), ("$s", t.TotalSeats), ("$src", t.Source));
            ins.Transaction = tx;
            ins.ExecuteNonQuery();
        }
        using (var mark = Command(con, """
                   INSERT INTO GeneratedRoutes(FromCityId,ToCityId,Day,RealFlights) VALUES($f,$t,$d,$r)
                   ON CONFLICT(FromCityId,ToCityId,Day) DO UPDATE SET RealFlights = excluded.RealFlights
                   """, ("$f", fromId), ("$t", toId), ("$d", dayKey), ("$r", real != null ? 1 : 0)))
        {
            mark.Transaction = tx;
            mark.ExecuteNonQuery();
        }
        tx.Commit();
    }

    /// <summary>Uygulamanın kuralı: iki şehir arasında uçak, ikisinde de havalimanı varsa ve mesafe 250 km'den fazlaysa vardır.</summary>
    private bool HasFlightRoute(City from, City to) => from.HasAirport && to.HasAirport && cities.Distance(from, to) > 250;

    private List<Trip> Generate(City from, City to, DateTime day)
    {
        var km = cities.Distance(from, to);
        var rnd = new Random(unchecked(from.Id * 7919 + to.Id * 104729 + day.DayOfYear * 31 + day.Year));
        var trips = new List<Trip>();
        bool domestic = from.IsDomestic && to.IsDomestic;

        if (HasFlightRoute(from, to))
        {
            string[] airlines = domestic ? ["THY", "Pegasus", "AJet", "SunExpress"] : ["THY", "Pegasus", "AJet"];
            int count = rnd.Next(2, 5);
            for (int i = 0; i < count; i++)
            {
                var airline = airlines[rnd.Next(airlines.Length)];
                var dep = RoundTo5(day.AddHours(6 + i * (15.0 / count) + rnd.NextDouble() * 1.5));
                var hours = 0.75 + km / 780.0;
                trips.Add(new Trip
                {
                    Type = "Uçak", Company = airline,
                    Code = airline switch { "THY" => "TK", "Pegasus" => "PC", "AJet" => "VF", _ => "XQ" } + rnd.Next(100, 999),
                    DepartTime = dep, ArriveTime = RoundTo5(dep.AddHours(hours)),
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
                    TotalSeats = yht ? 400 : 220
                });
            }
        }
        foreach (var t in trips)
            t.Price = FareCalculator.Estimate(t.Type, from, to, km, t.DepartTime, t.Code, DateTime.Today);
        return trips;
    }

    /// <summary>
    /// Fiyat tahmini yenilendiğinde, önceden kaydedilmiş gelecek seferlerin tahmini fiyatlarını bir kez günceller.
    /// Gerçek uçuş fiyatlarına ve alınmış biletlerin tutarına dokunmaz.
    /// </summary>
    public void RefreshEstimates()
    {
        if (Convert.ToInt32(Scalar("PRAGMA user_version")) >= FareCalculator.Version) return;

        using var con = Open();
        var prices = new List<(int id, decimal price)>();
        using (var cmd = Command(con, "SELECT Id,Type,Code,FromCityId,ToCityId,DepartTime FROM Trips WHERE Source=$sim AND DepartTime >= $d",
                   ("$sim", Trip.SimulatedSource), ("$d", ToDb(DateTime.Today))))
        using (var r = cmd.ExecuteReader())
            while (r.Read())
            {
                var (from, to) = (cities.GetById(r.GetInt32(3))!, cities.GetById(r.GetInt32(4))!);
                prices.Add((r.GetInt32(0), FareCalculator.Estimate(r.GetString(1), from, to, cities.Distance(from, to),
                    ParseDate(r.GetString(5)), r.GetString(2), DateTime.Today)));
            }

        using var tx = con.BeginTransaction();
        foreach (var (id, price) in prices)
        {
            using var update = Command(con, "UPDATE Trips SET Price=$p WHERE Id=$i", ("$p", (double)price), ("$i", id));
            update.Transaction = tx;
            update.ExecuteNonQuery();
        }
        using var version = Command(con, $"PRAGMA user_version = {FareCalculator.Version}");
        version.Transaction = tx;
        version.ExecuteNonQuery();
        tx.Commit();
    }

    private static DateTime RoundTo5(DateTime d) => new(d.Year, d.Month, d.Day, d.Hour, d.Minute / 5 * 5, 0);
}
