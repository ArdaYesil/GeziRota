using System.Security.Cryptography;
using GeziRota.Models;
using GeziRota.Services;
using Microsoft.Data.Sqlite;

namespace GeziRota.Data;

/// <summary>Bilet ve otel rezervasyonları. Satın alma tek transaction içinde yapılır.</summary>
public sealed class BookingRepository : RepositoryBase, IBookingRepository
{
    protected override string TableName => "Bookings";

    public string Create(int userId, IEnumerable<CartItem> items, decimal installmentFee = 0)
    {
        var list = items.ToList();
        if (list.Count == 0) throw new ArgumentException("Sepet boş.", nameof(items));
        var packageCode = list.Count > 1 ? "PKT-" + NewCode(6) : "";
        string firstPnr = "";
        decimal sum = list.Sum(i => i.Total), feeLeft = installmentFee;

        using var con = Open();
        using var tx = con.BeginTransaction();
        foreach (var item in list)
        {
            if (item.Trip != null)
            {
                // Admin seferi iptal ettiyse (-1) ya da sefer kalktıysa (-2) satılamaz
                using var chk = Command(con,
                    "SELECT CASE WHEN Status <> 'Aktif' THEN -1 WHEN DepartTime <= $now THEN -2 ELSE TotalSeats - IFNULL((SELECT SUM(People) FROM Bookings WHERE TripId=$t AND Status='Aktif'),0) END FROM Trips WHERE Id=$t",
                    ("$t", item.Trip.Id), ("$now", ToDb(DateTime.Now)));
                chk.Transaction = tx;
                var free = Convert.ToInt32(chk.ExecuteScalar());
                if (free == -2)
                    throw new InvalidOperationException($"{item.Trip.Code} seferi kalktığı için satın alınamaz. Başka bir sefer seç.");
                if (free < 0)
                    throw new InvalidOperationException($"{item.Trip.Code} seferi iptal edildiği için satın alınamaz.");
                if (free < item.People)
                    throw new InvalidOperationException($"{item.Trip.Code} seferinde yeterli boş koltuk kalmadı ({free} koltuk).");
            }
            else CheckHotel(con, tx, item);

            // Taksit bedeli orantılı dağıtılır; kuruş farkı son kalemde kapanır
            var fee = item == list[^1] || sum == 0 ? feeLeft : Math.Round(installmentFee * item.Total / sum, 2);
            feeLeft -= fee;

            var pnr = NewCode(6);
            if (firstPnr == "") firstPnr = pnr;
            using var cmd = Command(con, """
                INSERT INTO Bookings(UserId,Pnr,Kind,TripId,HotelId,StartDate,EndDate,People,Seats,TotalPrice,Status,PackageCode,CreatedAt)
                VALUES($u,$p,$k,$t,$h,$s,$e,$pe,$se,$tp,'Aktif',$pk,$c)
                """,
                ("$u", userId), ("$p", pnr), ("$k", item.Trip != null ? "Bilet" : "Otel"),
                ("$t", item.Trip?.Id), ("$h", item.Hotel?.Id),
                ("$s", ToDb(item.Trip?.DepartTime ?? item.CheckIn)),
                ("$e", item.Trip != null ? null : ToDb(item.CheckOut)),
                ("$pe", item.People),
                ("$se", item.Trip != null ? AssignSeats(con, tx, item) : null),
                ("$tp", (double)(item.Total + fee)), ("$pk", packageCode), ("$c", ToDb(DateTime.Now)));
            cmd.Transaction = tx;
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
        return packageCode != "" ? packageCode : firstPnr;
    }

    /// <summary>Otelin tarihlerini ve boş odasını satın alma anında yeniden denetler.</summary>
    private static void CheckHotel(SqliteConnection con, SqliteTransaction tx, CartItem item)
    {
        var hotel = item.Hotel!;
        if (item.CheckIn.Date < DateTime.Today) throw new InvalidOperationException($"{hotel.Name} için giriş tarihi geçmiş. Yeni bir tarih seç.");
        if (item.CheckOut.Date <= item.CheckIn.Date) throw new InvalidOperationException($"{hotel.Name} için çıkış tarihi girişten sonra olmalı.");
        var free = hotel.TotalRooms - HotelRepository.BusyRooms(con, tx, "HotelId=$id", hotel.Id, item.CheckIn, item.CheckOut).GetValueOrDefault(hotel.Id);
        if (free < item.RoomCount)
            throw new InvalidOperationException($"{hotel.Name} otelinde bu tarihlerde yeterli boş oda kalmadı ({Math.Max(0, free)} oda). Başka bir otel ya da tarih seç.");
    }

    /// <summary>
    /// Seçilen koltukları satın alma anında yeniden denetler; seçim yoksa yan yana boş yer verir.
    /// </summary>
    private static string AssignSeats(SqliteConnection con, SqliteTransaction tx, CartItem item)
    {
        var trip = item.Trip!;
        var map = new SeatMap(trip.Type, trip.TotalSeats, ReadTaken(con, tx, trip.Id));
        var seats = item.Seats.Count == 0 ? map.Suggest(item.People) : item.Seats;
        if (seats.Count != item.People || seats.Distinct().Count() != seats.Count || !seats.All(map.Exists))
            throw new InvalidOperationException($"{trip.Code} seferi için {item.People} koltuk seçmelisin.");
        var taken = seats.Where(map.IsTaken).ToList();
        if (taken.Count > 0)
            throw new InvalidOperationException($"{trip.Code} seferinde {string.Join(", ", taken)} az önce satıldı. Koltuk seçimine dönüp başka bir yer seç.");
        return string.Join(", ", seats);
    }

    public List<string> TakenSeats(int tripId)
    {
        using var con = Open();
        return ReadTaken(con, null, tripId);
    }

    private static List<string> ReadTaken(SqliteConnection con, SqliteTransaction? tx, int tripId)
    {
        using var cmd = Command(con, "SELECT Seats FROM Bookings WHERE TripId=$t AND Status='Aktif' AND Seats IS NOT NULL", ("$t", tripId));
        cmd.Transaction = tx;
        using var r = cmd.ExecuteReader();
        var list = new List<string>();
        while (r.Read()) list.AddRange(SeatMap.Parse(r.GetString(0)));
        return list;
    }

    private static string NewCode(int len)
    {
        const string chars = "ABCDEFGHJKLMNPRSTUVYZ23456789";
        return new string(Enumerable.Range(0, len).Select(_ => chars[RandomNumberGenerator.GetInt32(chars.Length)]).ToArray());
    }

    public List<Booking> GetByUser(int userId) => Query("WHERE b.UserId=$u", ("$u", userId));

    /// <summary>Tüm kullanıcıların rezervasyonları (admin paneli).</summary>
    public List<Booking> GetAll() => Query("");

    /// <summary>Rezervasyonu sahibinden bağımsız iptal eder (yalnızca admin servisi çağırır).</summary>
    public void CancelAny(int bookingId) =>
        Execute("UPDATE Bookings SET Status='İptal' WHERE Id=$i", ("$i", bookingId));

    private List<Booking> Query(string where, params (string, object?)[] parameters)
    {
        using var con = Open();
        using var cmd = Command(con, $"""
            SELECT b.Id,b.Pnr,b.Kind,b.StartDate,b.EndDate,b.People,b.Seats,b.TotalPrice,b.Status,IFNULL(b.PackageCode,''),b.CreatedAt,
                   t.Type,t.Company,t.Code,f.Name,d.Name,t.ArriveTime, h.Name,h.Stars,hc.Name, u.FullName, u.Email, u.Id, u.EmailState
            FROM Bookings b
            JOIN Users u ON u.Id=b.UserId
            LEFT JOIN Trips t ON t.Id=b.TripId LEFT JOIN Cities f ON f.Id=t.FromCityId LEFT JOIN Cities d ON d.Id=t.ToCityId
            LEFT JOIN Hotels h ON h.Id=b.HotelId LEFT JOIN Cities hc ON hc.Id=h.CityId
            {where} ORDER BY b.StartDate DESC
            """, parameters);
        using var r = cmd.ExecuteReader();
        var list = new List<Booking>();
        while (r.Read())
        {
            var b = new Booking
            {
                Id = r.GetInt32(0), Pnr = r.GetString(1), Kind = r.GetString(2),
                StartDate = ParseDate(r.GetString(3)),
                EndDate = r.IsDBNull(4) ? null : ParseDate(r.GetString(4)),
                People = r.GetInt32(5), TotalPrice = (decimal)r.GetDouble(7), Status = r.GetString(8),
                PackageCode = r.GetString(9), CreatedAt = ParseDate(r.GetString(10)),
                UserName = r.GetString(20), UserEmail = r.GetString(21),
                UserId = r.GetInt32(22), UserEmailState = (EmailState)r.GetInt32(23)
            };
            if (b.Kind == "Bilet")
            {
                b.Title = $"{r.GetString(11)} • {r.GetString(12)} {r.GetString(13)}";
                b.Detail = $"{r.GetString(14)} → {r.GetString(15)}, koltuk: {(r.IsDBNull(6) ? "-" : r.GetString(6))}";
                b.EndDate = ParseDate(r.GetString(16));
                b.TripType = r.GetString(11);
                b.Company = r.GetString(12);
                b.TripCode = r.GetString(13);
                b.FromCity = r.GetString(14);
                b.ToCity = r.GetString(15);
                b.Seats = r.IsDBNull(6) ? "" : r.GetString(6);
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

    public void Cancel(int userId, int bookingId) =>
        Execute("UPDATE Bookings SET Status='İptal' WHERE Id=$i AND UserId=$u", ("$i", bookingId), ("$u", userId));
}
