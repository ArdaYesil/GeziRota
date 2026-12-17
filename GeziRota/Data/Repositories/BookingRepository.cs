using System.Security.Cryptography;
using GeziRota.Models;
using GeziRota.Services;
using Microsoft.Data.Sqlite;

namespace GeziRota.Data;

/// <summary>Bilet ve otel rezervasyonları. Satın alma tek transaction içinde yapılır.</summary>
public sealed class BookingRepository : RepositoryBase, IBookingRepository
{
    protected override string TableName => "Bookings";

    public string Create(int userId, IEnumerable<CartItem> items)
    {
        var list = items.ToList();
        if (list.Count == 0) throw new ArgumentException("Sepet boş.", nameof(items));
        var packageCode = list.Count > 1 ? "PKT-" + NewCode(6) : "";
        string firstPnr = "";

        using var con = Open();
        using var tx = con.BeginTransaction();
        foreach (var item in list)
        {
            if (item.Trip != null)
            {
                using var chk = Command(con,
                    "SELECT TotalSeats - IFNULL((SELECT SUM(People) FROM Bookings WHERE TripId=$t AND Status='Aktif'),0) FROM Trips WHERE Id=$t",
                    ("$t", item.Trip.Id));
                chk.Transaction = tx;
                var free = Convert.ToInt32(chk.ExecuteScalar());
                if (free < item.People)
                    throw new InvalidOperationException($"{item.Trip.Code} seferinde yeterli boş koltuk kalmadı ({free} koltuk).");
            }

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
                ("$se", item.Trip != null ? AssignSeats(con, tx, item.Trip, item.People) : null),
                ("$tp", (double)item.Total), ("$pk", packageCode), ("$c", ToDb(DateTime.Now)));
            cmd.Transaction = tx;
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
        return packageCode != "" ? packageCode : firstPnr;
    }

    private static string AssignSeats(SqliteConnection con, SqliteTransaction tx, Trip trip, int people)
    {
        using var cmd = Command(con, "SELECT IFNULL(SUM(People),0) FROM Bookings WHERE TripId=$t AND Status='Aktif'", ("$t", trip.Id));
        cmd.Transaction = tx;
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
        return new string(Enumerable.Range(0, len).Select(_ => chars[RandomNumberGenerator.GetInt32(chars.Length)]).ToArray());
    }

    public List<Booking> GetByUser(int userId)
    {
        using var con = Open();
        using var cmd = Command(con, """
            SELECT b.Id,b.Pnr,b.Kind,b.StartDate,b.EndDate,b.People,b.Seats,b.TotalPrice,b.Status,IFNULL(b.PackageCode,''),b.CreatedAt,
                   t.Type,t.Company,t.Code,f.Name,d.Name,t.ArriveTime, h.Name,h.Stars,hc.Name
            FROM Bookings b
            LEFT JOIN Trips t ON t.Id=b.TripId LEFT JOIN Cities f ON f.Id=t.FromCityId LEFT JOIN Cities d ON d.Id=t.ToCityId
            LEFT JOIN Hotels h ON h.Id=b.HotelId LEFT JOIN Cities hc ON hc.Id=h.CityId
            WHERE b.UserId=$u ORDER BY b.StartDate DESC
            """, ("$u", userId));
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
                PackageCode = r.GetString(9), CreatedAt = ParseDate(r.GetString(10))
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
