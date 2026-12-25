using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.Data;

/// <summary>Oteller; fiyat sezona, gece ve oda sayısına göre hesaplanır.</summary>
public sealed class HotelRepository : RepositoryBase, IHotelRepository
{
    protected override string TableName => "Hotels";

    public List<Hotel> Search(int cityId, DateTime checkIn, DateTime checkOut, int people)
    {
        int nights = Math.Max(1, (checkOut.Date - checkIn.Date).Days);
        int rooms = Math.Max(1, (people + 1) / 2);
        // Yaz pahalı, kış ucuz
        var season = checkIn.Month is 6 or 7 or 8 ? 1.25m : checkIn.Month is 12 or 1 or 2 ? 0.9m : 1m;

        using var con = Open();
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
            list.Add(new Hotel
            {
                Id = r.GetInt32(0), CityId = r.GetInt32(1), CityName = r.GetString(2), Name = r.GetString(3),
                Stars = r.GetInt32(4), PricePerNight = price, Rating = r.GetDouble(6), Features = r.GetString(7),
                Source = r.GetString(8), Lat = r.IsDBNull(9) ? null : r.GetDouble(9), Lon = r.IsDBNull(10) ? null : r.GetDouble(10),
                Nights = nights, TotalPrice = price * nights * rooms
            });
        }
        return list;
    }
}
