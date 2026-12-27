using System.Text.Json;
using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.Data;

/// <summary>
/// Seferler. Bir güzergâhın o günkü seferleri ilk aramada hazırlanıp veritabanına yazılır, sonraki
/// aramalar veritabanından gelir (gerçek uçuş API'sinin kotası böylece korunur).
/// Uçuşlar mümkünse <see cref="IFlightProvider"/>'dan (Ignav) gerçek veriyle gelir;
/// anahtar yoksa ya da istek başarısız olursa uygulamanın ürettiği uçuşlar kullanılır.
/// Otobüsler <see cref="IBusProvider"/>'dan (CollectAPI) gelen güncel sefer listesinden hazırlanır.
/// Tren için herkese açık bir kaynak olmadığından tren seferleri her zaman üretilir.
/// </summary>
public sealed class TripRepository(ICityRepository cities, IFlightProvider? flights = null, IBusProvider? buses = null) : RepositoryBase, ITripRepository
{
    protected override string TableName => "Trips";

    public string? LastNotice { get; private set; }

    public List<Trip> Search(int fromId, int toId, DateTime day, string? type = null)
    {
        LastNotice = null;
        if (fromId == toId) return new();
        EnsureTrips(fromId, toId, day.Date, type);

        // Kalkmış ve iptal edilmiş seferler listelenmez
        var list = Query("""
            t.FromCityId = @f AND t.ToCityId = @t AND t.DepartTime > @now AND t.DepartTime >= @d1 AND t.DepartTime < @d2
              AND t.Status = 'Aktif'
            """, ("@f", fromId), ("@t", toId), ("@now", ToDb(Clock.Now)), ("@d1", ToDb(day.Date)), ("@d2", ToDb(day.Date.AddDays(1))));
        return type is null or "Tümü" ? list : list.Where(t => t.Type == type).ToList();
    }

    public Trip? GetById(int id) => Query("t.Id = @i", ("@i", id)).FirstOrDefault();

    private static List<Trip> Query(string where, params (string, object?)[] parameters)
    {
        using var con = Open();
        using var cmd = Command(con, $"""
            SELECT t.Id,t.Code,t.Type,t.Company,t.FromCityId,t.ToCityId,f.Name,d.Name,t.DepartTime,t.ArriveTime,t.Price,t.TotalSeats,
                   COALESCE((SELECT SUM(b.People) FROM Bookings b WHERE b.TripId = t.Id AND b.Status = 'Aktif'),0), t.Source, t.Status
            FROM Trips t JOIN Cities f ON f.Id = t.FromCityId JOIN Cities d ON d.Id = t.ToCityId
            WHERE {where}
            ORDER BY t.DepartTime {Database.Limit(500)}
            """, parameters);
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

    // ---------- Admin paneli (yetki kontrolü AdminService'te yapılır)

    /// <summary>
    /// Veritabanındaki seferler; boş bırakılan filtre uygulanmaz. Tarih verilmezse bugünden sonraki seferler gelir.
    /// İptal edilenler de listelenir.
    /// </summary>
    public List<Trip> AdminSearch(int? fromId, int? toId, DateTime? day, string? type)
    {
        var where = new List<string>();
        var ps = new List<(string, object?)>();
        if (fromId is { } f) { where.Add("t.FromCityId = @f"); ps.Add(("@f", f)); }
        if (toId is { } to) { where.Add("t.ToCityId = @t"); ps.Add(("@t", to)); }
        if (type is { Length: > 0 } and not "Tümü") { where.Add("t.Type = @ty"); ps.Add(("@ty", type)); }
        var from = day?.Date ?? Clock.Today;
        where.Add("t.DepartTime >= @d1"); ps.Add(("@d1", ToDb(from)));
        if (day != null) { where.Add("t.DepartTime < @d2"); ps.Add(("@d2", ToDb(from.AddDays(1)))); }

        return Query(string.Join(" AND ", where), ps.ToArray());
    }

    /// <summary>Kişi başı fiyatı değiştirir; önceden alınmış biletlerin tutarı değişmez.</summary>
    public void UpdatePrice(int tripId, decimal price) =>
        Execute("UPDATE Trips SET Price=@p WHERE Id=@i", ("@p", (double)price), ("@i", tripId));

    /// <summary>Seferi iptal eder ve o sefere ait aktif biletleri de iptal eder; iptal edilen biletlerin numaralarını döndürür.</summary>
    public List<int> CancelTrip(int tripId)
    {
        using var con = Open();
        using var tx = Database.BeginWrite(con);
        using var trip = Command(con, "UPDATE Trips SET Status=@s WHERE Id=@i", ("@s", "İptal"), ("@i", tripId));
        trip.Transaction = tx;
        if (trip.ExecuteNonQuery() == 0) throw new InvalidOperationException("Sefer bulunamadı.");
        var affected = new List<int>();
        using (var active = Command(con, "SELECT Id FROM Bookings WHERE TripId=@i AND Status='Aktif'", ("@i", tripId)))
        {
            active.Transaction = tx;
            using var r = active.ExecuteReader();
            while (r.Read()) affected.Add(r.GetInt32(0));
        }
        using var bookings = Command(con, "UPDATE Bookings SET Status=@s WHERE TripId=@i AND Status='Aktif'", ("@s", "İptal"), ("@i", tripId));
        bookings.Transaction = tx;
        bookings.ExecuteNonQuery();
        tx.Commit();
        return affected;
    }

    /// <summary>Listeden değil doğrudan sayılır; <see cref="AdminSearch"/> en çok 500 sefer getirdiği için eksik kalırdı.</summary>
    public int CountCancelled() => Convert.ToInt32(Scalar(
        "SELECT COUNT(*) FROM Trips WHERE Status=@s AND DepartTime >= @d", ("@s", "İptal"), ("@d", ToDb(Clock.Today))));

    /// <summary>
    /// Önümüzdeki günler için İstanbul'dan her şehre ve her şehirden İstanbul'a seferleri hazırlar; her şehrin en az
    /// <paramref name="min"/> kalkışı ve varışı olur. Uçuş ve otobüs servislerini kullanmaz; o güzergâh aranınca gerçek seferler yine alınır.
    /// </summary>
    public int PrepareDepartures(int min = 3, int days = 2)
    {
        var offline = new TripRepository(cities);
        var hubs = new[] { "İstanbul", "Ankara", "Antalya", "İzmir" }.Select(n => cities.All.FirstOrDefault(c => c.Name == n)).OfType<City>().ToList();
        if (hubs.Count == 0) return 0;
        var prepared = 0;
        bool Possible(City city, City hub) => city.Id != hub.Id && (HasFlightRoute(city, hub) || HasBusRoute(city, hub));
        for (var i = 1; i <= days; i++)
        {
            var day = Clock.Today.AddDays(i);
            void Prepare(City from, City to) { offline.EnsureTrips(from.Id, to.Id, day, null); prepared++; }

            var ready = PreparedRoutes(day);
            foreach (var city in cities.All.Where(c => Possible(c, hubs[0])))
            {
                if (!ready.Contains((hubs[0].Id, city.Id))) Prepare(hubs[0], city);
                if (!ready.Contains((city.Id, hubs[0].Id))) Prepare(city, hubs[0]);
            }
            // İptaller yüzünden azalan şehirler diğer büyük şehirlerle tamamlanır
            foreach (var departing in new[] { true, false })
            {
                var counts = CountByCity(departing, day);
                foreach (var city in cities.All)
                    foreach (var hub in hubs.Where(h => Possible(city, h)))
                    {
                        if (counts.GetValueOrDefault(city.Id) >= min) break;
                        if (departing) Prepare(city, hub); else Prepare(hub, city);
                        counts = CountByCity(departing, day);
                    }
            }
        }
        return prepared;
    }

    /// <summary>O gün için seferleri hazırlanmış güzergâhlar.</summary>
    private static HashSet<(int from, int to)> PreparedRoutes(DateTime day)
    {
        using var con = Open();
        using var cmd = Command(con, "SELECT FromCityId, ToCityId FROM GeneratedRoutes WHERE Day=@d", ("@d", day.ToString("yyyy-MM-dd")));
        using var r = cmd.ExecuteReader();
        var routes = new HashSet<(int, int)>();
        while (r.Read()) routes.Add((r.GetInt32(0), r.GetInt32(1)));
        return routes;
    }

    /// <summary>O gün her şehirden kalkan (ya da her şehre varan) aktif seferlerin sayısı.</summary>
    private static Dictionary<int, int> CountByCity(bool departing, DateTime day)
    {
        var column = departing ? "FromCityId" : "ToCityId";
        using var con = Open();
        using var cmd = Command(con, $"SELECT {column}, COUNT(*) FROM Trips WHERE Status='Aktif' AND DepartTime >= @d1 AND DepartTime < @d2 GROUP BY {column}",
            ("@d1", ToDb(day)), ("@d2", ToDb(day.AddDays(1))));
        using var r = cmd.ExecuteReader();
        var counts = new Dictionary<int, int>();
        while (r.Read()) counts[r.GetInt32(0)] = r.GetInt32(1);
        return counts;
    }

    private void EnsureTrips(int fromId, int toId, DateTime day, string? type)
    {
        var dayKey = day.ToString("yyyy-MM-dd");
        var from = cities.GetById(fromId)!;
        var to = cities.GetById(toId)!;
        // Gerçek veri yalnızca aranan tür için istenir; diğerinin istek hakkı boşa gitmez
        bool Wanted(string t) => type is null or "Tümü" || type == t;
        var flightsPossible = Wanted("Uçak") && day >= Clock.Today && flights is { IsConfigured: true } &&
                              flights.Supports(from) && flights.Supports(to) && HasFlightRoute(from, to);
        var busesPossible = Wanted("Otobüs") && day >= Clock.Today && buses is { IsConfigured: true } && HasBusRoute(from, to);

        var (generated, hasFlights, hasBuses) = (false, false, false);
        using (var look = Open())
        using (var cmd = Command(look, "SELECT RealFlights, RealBuses FROM GeneratedRoutes WHERE FromCityId=@f AND ToCityId=@t AND Day=@d",
                   ("@f", fromId), ("@t", toId), ("@d", dayKey)))
        using (var r = cmd.ExecuteReader())
            if (r.Read()) (generated, hasFlights, hasBuses) = (true, r.GetInt32(0) == 1, r.GetInt32(1) == 1);

        // Bu gün/güzergâh hazır ve alınabilecek yeni gerçek veri yoksa bir şey yapma
        if (generated && (hasFlights || !flightsPossible) && (hasBuses || !busesPossible)) return;

        // Gerçek seferleri dene; olmazsa üretilen seferlerle devam et
        List<Trip>? realFlights = null, realBuses = null;
        if (flightsPossible && !hasFlights)
        {
            try { realFlights = flights!.Search(from, to, day); }
            catch (FlightProviderException ex) { LastNotice = $"Gerçek uçuş verisi alınamadı, örnek uçuşlar gösteriliyor. ({ex.Message})"; }
        }
        if (busesPossible && !hasBuses)
        {
            try
            {
                var fares = BusSchedule(from, to);
                if (fares.Count > 0) realBuses = fares.Select(f => ToTrip(f, from, to, day)).ToList();
            }
            catch (BusProviderException ex) { LastNotice ??= $"Güncel otobüs verisi alınamadı, örnek seferler gösteriliyor. ({ex.Message})"; }
        }

        var trips = new List<Trip>();
        if (!generated)
        {
            trips = Generate(from, to, day);
            if (realFlights != null) trips.RemoveAll(t => t.Type == "Uçak");
            if (realBuses != null) trips.RemoveAll(t => t.Type == "Otobüs");
        }
        trips.AddRange(realFlights ?? []);
        trips.AddRange(realBuses ?? []);
        if (generated && trips.Count == 0 && realFlights == null) return;

        using var con = Open();
        using var tx = Database.BeginWrite(con);
        // Aynı güzergâhı bu arada başka bir arama (web sitesi ya da masaüstü) hazırladıysa ikinci kez eklenmez
        using (var state = Command(con, "SELECT RealFlights, RealBuses FROM GeneratedRoutes WHERE FromCityId=@f AND ToCityId=@t AND Day=@d",
                   ("@f", fromId), ("@t", toId), ("@d", dayKey)))
        {
            state.Transaction = tx;
            using var now = state.ExecuteReader();
            if (now.Read() != generated || generated && (now.GetInt32(0) == 1 != hasFlights || now.GetInt32(1) == 1 != hasBuses)) return;
        }
        if (generated)
        {
            // Daha önce üretilmiş seferleri gerçekleriyle değiştir (rezervasyonu olanlara dokunma)
            foreach (var replaced in new[] { realFlights != null ? "Uçak" : null, realBuses != null ? "Otobüs" : null })
            {
                if (replaced == null) continue;
                using var del = Command(con, """
                    DELETE FROM Trips WHERE FromCityId=@f AND ToCityId=@t AND Type=@ty AND Source=@sim AND Status='Aktif'
                      AND DepartTime >= @d1 AND DepartTime < @d2 AND Id NOT IN (SELECT TripId FROM Bookings WHERE TripId IS NOT NULL)
                    """, ("@f", fromId), ("@t", toId), ("@ty", replaced), ("@sim", Trip.SimulatedSource),
                    ("@d1", ToDb(day)), ("@d2", ToDb(day.AddDays(1))));
                del.Transaction = tx;
                del.ExecuteNonQuery();
            }
        }
        // Online veritabanında her komut internetten gidip gelir: seferler tek tek değil topluca eklenir
        foreach (var part in trips.Chunk(100))
        {
            var rows = part.Select((_, i) => $"(@c{i},@ty{i},@co{i},@f,@t,@d{i},@a{i},@p{i},@s{i},@src{i})");
            var values = part.SelectMany((t, i) => new (string, object?)[]
            {
                ($"@c{i}", t.Code), ($"@ty{i}", t.Type), ($"@co{i}", t.Company), ($"@d{i}", ToDb(t.DepartTime)), ($"@a{i}", ToDb(t.ArriveTime)),
                ($"@p{i}", (double)t.Price), ($"@s{i}", t.TotalSeats), ($"@src{i}", t.Source)
            });
            using var ins = Command(con,
                "INSERT INTO Trips(Code,Type,Company,FromCityId,ToCityId,DepartTime,ArriveTime,Price,TotalSeats,Source) VALUES " + string.Join(",", rows),
                [("@f", fromId), ("@t", toId), .. values]);
            ins.Transaction = tx;
            ins.ExecuteNonQuery();
        }
        using (var mark = Command(con, generated
                   ? "UPDATE GeneratedRoutes SET RealFlights=@rf, RealBuses=@rb WHERE FromCityId=@f AND ToCityId=@t AND Day=@d"
                   : "INSERT INTO GeneratedRoutes(FromCityId,ToCityId,Day,RealFlights,RealBuses) VALUES(@f,@t,@d,@rf,@rb)",
                   ("@f", fromId), ("@t", toId), ("@d", dayKey),
                   ("@rf", hasFlights || realFlights != null ? 1 : 0), ("@rb", hasBuses || realBuses != null ? 1 : 0)))
        {
            mark.Transaction = tx;
            mark.ExecuteNonQuery();
        }
        tx.Commit();
    }

    /// <summary>Uygulamanın kuralı: iki şehir arasında uçak, ikisinde de havalimanı varsa ve mesafe 250 km'den fazlaysa vardır.</summary>
    private bool HasFlightRoute(City from, City to) => from.HasAirport && to.HasAirport && cities.Distance(from, to) > 250;

    private bool HasBusRoute(City from, City to) => from.IsDomestic && to.IsDomestic && cities.Distance(from, to) < 1600;

    /// <summary>
    /// Güzergâhın otobüs listesi. Aylık istek hakkı az olduğu için liste saklanır ve bir hafta boyunca yeniden sorulmaz.
    /// </summary>
    private List<BusFare> BusSchedule(City from, City to)
    {
        var saved = Scalar("SELECT Fares FROM BusSchedules WHERE FromCityId=@f AND ToCityId=@t AND FetchedAt > @d",
            ("@f", from.Id), ("@t", to.Id), ("@d", ToDb(Clock.Now.AddDays(-7)))) as string;
        if (saved != null) return JsonSerializer.Deserialize<List<BusFare>>(saved) ?? [];

        var fares = buses!.Search(from, to);
        using var con = Open();
        using var tx = Database.BeginWrite(con);
        foreach (var sql in new[] { "DELETE FROM BusSchedules WHERE FromCityId=@f AND ToCityId=@t", "INSERT INTO BusSchedules(FromCityId,ToCityId,FetchedAt,Fares) VALUES(@f,@t,@d,@j)" })
        {
            using var save = Command(con, sql, ("@f", from.Id), ("@t", to.Id), ("@d", ToDb(Clock.Now)), ("@j", JsonSerializer.Serialize(fares)));
            save.Transaction = tx;
            save.ExecuteNonQuery();
        }
        tx.Commit();
        return fares;
    }

    private Trip ToTrip(BusFare fare, City from, City to, DateTime day)
    {
        var depart = day + fare.Depart;
        var arrive = day + fare.Arrive;
        // Varış yalnızca saat olarak gelir; otobüsün ulaşamayacağı kadar erkense sonraki güne aittir
        while ((arrive - depart).TotalHours < cities.Distance(from, to) / 110) arrive = arrive.AddDays(1);
        return new Trip
        {
            Type = "Otobüs", Company = fare.Company, Code = "OT" + fare.Depart.ToString("hhmm"),
            DepartTime = depart, ArriveTime = arrive, Price = fare.Price, TotalSeats = 40, Source = buses!.Name
        };
    }

    private List<Trip> Generate(City from, City to, DateTime day)
    {
        var km = cities.Distance(from, to);
        var rnd = new Random(unchecked(from.Id * 7919 + to.Id * 104729 + day.DayOfYear * 31 + day.Year));
        var trips = new List<Trip>();
        bool domestic = from.IsDomestic && to.IsDomestic;

        if (HasFlightRoute(from, to))
        {
            string[] airlines = domestic ? ["THY", "Pegasus", "AJet", "SunExpress"] : ["THY", "Pegasus", "AJet"];
            int count = rnd.Next(3, 5);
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

        if (HasBusRoute(from, to))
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
            t.Price = FareCalculator.Estimate(t.Type, from, to, km, t.DepartTime, t.Code, Clock.Today);
        return trips;
    }

    /// <summary>
    /// Fiyat tahmini yenilendiğinde, önceden kaydedilmiş gelecek seferlerin tahmini fiyatlarını bir kez günceller.
    /// Gerçek uçuş fiyatlarına ve alınmış biletlerin tutarına dokunmaz.
    /// </summary>
    public void RefreshEstimates()
    {
        if (Convert.ToInt32(Scalar(Database.ReadFareVersion)) >= FareCalculator.Version) return;

        using var con = Open();
        var prices = new List<(int id, decimal price)>();
        using (var cmd = Command(con, "SELECT Id,Type,Code,FromCityId,ToCityId,DepartTime FROM Trips WHERE Source=@sim AND DepartTime >= @d",
                   ("@sim", Trip.SimulatedSource), ("@d", ToDb(Clock.Today))))
        using (var r = cmd.ExecuteReader())
            while (r.Read())
            {
                var (from, to) = (cities.GetById(r.GetInt32(3))!, cities.GetById(r.GetInt32(4))!);
                prices.Add((r.GetInt32(0), FareCalculator.Estimate(r.GetString(1), from, to, cities.Distance(from, to),
                    ParseDate(r.GetString(5)), r.GetString(2), Clock.Today)));
            }

        using var tx = Database.BeginWrite(con);
        foreach (var (id, price) in prices)
        {
            using var update = Command(con, "UPDATE Trips SET Price=@p WHERE Id=@i", ("@p", (double)price), ("@i", id));
            update.Transaction = tx;
            update.ExecuteNonQuery();
        }
        using var version = Command(con, Database.WriteFareVersion(FareCalculator.Version));
        version.Transaction = tx;
        version.ExecuteNonQuery();
        tx.Commit();
    }

    private static DateTime RoundTo5(DateTime d) => new(d.Year, d.Month, d.Day, d.Hour, d.Minute / 5 * 5, 0);
}
