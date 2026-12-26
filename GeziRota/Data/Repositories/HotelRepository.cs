using GeziRota.Models;
using GeziRota.Services;
using Microsoft.Data.Sqlite;

namespace GeziRota.Data;

/// <summary>Oteller; fiyat sezona, gece ve oda sayısına göre hesaplanır. Yeterli boş odası olmayan otel listelenmez.</summary>
public sealed class HotelRepository : RepositoryBase, IHotelRepository
{
    protected override string TableName => "Hotels";

    public List<Hotel> Search(int cityId, DateTime checkIn, DateTime checkOut, int people)
    {
        int nights = Math.Max(1, (checkOut.Date - checkIn.Date).Days);
        int rooms = Hotel.RoomsFor(people);
        // Yaz pahalı, kış ucuz
        var season = checkIn.Month is 6 or 7 or 8 ? 1.25m : checkIn.Month is 12 or 1 or 2 ? 0.9m : 1m;

        using var con = Open();
        var busy = BusyRooms(con, null, "HotelId IN (SELECT Id FROM Hotels WHERE CityId=$id)", cityId, checkIn, checkOut);
        using var cmd = Command(con, """
            SELECT h.Id,h.CityId,c.Name,h.Name,h.Stars,h.PricePerNight,h.Rating,h.Features,h.Source,h.Lat,h.Lon
            FROM Hotels h JOIN Cities c ON c.Id = h.CityId WHERE h.CityId = $c
              -- Şehrin gerçek otelleri varsa örnek oteller listelenmez (eski rezervasyonlar için tabloda kalır)
              AND (h.Source = $real OR NOT EXISTS (SELECT 1 FROM Hotels x WHERE x.CityId = h.CityId AND x.Source = $real))
            ORDER BY h.Rating DESC, h.Stars DESC, h.Id
            """, ("$c", cityId), ("$real", Hotel.RealSource));
        using var r = cmd.ExecuteReader();
        var list = new List<Hotel>();
        while (r.Read())
        {
            var price = Math.Round((decimal)r.GetDouble(5) * season / 10m) * 10m;
            var hotel = new Hotel
            {
                Id = r.GetInt32(0), CityId = r.GetInt32(1), CityName = r.GetString(2), Name = r.GetString(3),
                Stars = r.GetInt32(4), PricePerNight = price, Rating = r.GetDouble(6), Features = r.GetString(7),
                Source = r.GetString(8), Lat = r.IsDBNull(9) ? null : r.GetDouble(9), Lon = r.IsDBNull(10) ? null : r.GetDouble(10),
                Nights = nights, TotalPrice = price * nights * rooms
            };
            hotel.FreeRooms = hotel.TotalRooms - busy.GetValueOrDefault(hotel.Id);
            if (hotel.FreeRooms >= rooms) list.Add(hotel);
        }
        return list;
    }

    /// <summary>Otellerin verilen tarihler arasındaki en dolu gecesinde satılmış oda sayısı.</summary>
    /// <param name="filter">Oteli ya da otelleri seçen SQL koşulu; $id parametresini kullanır.</param>
    internal static Dictionary<int, int> BusyRooms(SqliteConnection con, SqliteTransaction? tx, string filter, int id, DateTime checkIn, DateTime checkOut)
    {
        using var cmd = Command(con, $"""
            SELECT HotelId,StartDate,EndDate,People FROM Bookings
            WHERE Status='Aktif' AND {filter} AND StartDate < $out AND EndDate > $in
            """, ("$id", id), ("$in", ToDb(checkIn.Date)), ("$out", ToDb(checkOut.Date)));
        cmd.Transaction = tx;
        var stays = new List<(int hotel, DateTime from, DateTime to, int rooms)>();
        using (var r = cmd.ExecuteReader())
            while (r.Read())
                stays.Add((r.GetInt32(0), ParseDate(r.GetString(1)).Date, ParseDate(r.GetString(2)).Date, Hotel.RoomsFor(r.GetInt32(3))));

        var nights = Enumerable.Range(0, Math.Max(1, (checkOut.Date - checkIn.Date).Days)).Select(n => checkIn.Date.AddDays(n)).ToList();
        return stays.GroupBy(s => s.hotel).ToDictionary(g => g.Key,
            g => nights.Max(night => g.Where(s => s.from <= night && s.to > night).Sum(s => s.rooms)));
    }
}
