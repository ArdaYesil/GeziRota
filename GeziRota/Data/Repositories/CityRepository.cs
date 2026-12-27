using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.Data;

/// <summary>Şehir kataloğu. Şehirler değişmediği için ilk okumadan sonra bellekte tutulur.</summary>
public sealed class CityRepository : RepositoryBase, ICityRepository
{
    private List<City>? _cities;

    protected override string TableName => "Cities";

    public IReadOnlyList<City> All => _cities ??= Load();

    public City? GetById(int id) => All.FirstOrDefault(c => c.Id == id);

    private static List<City> Load()
    {
        using var con = Open();
        using var cmd = Command(con, """
            SELECT Id,Name,Country,Region,Lat,Lon,HasAirport,HasTrain,Tags,BestSeason,Description,Attractions
            FROM Cities
            """);
        using var r = cmd.ExecuteReader();
        var list = new List<City>();
        while (r.Read())
            list.Add(new City
            {
                Id = r.GetInt32(0), Name = r.GetString(1), Country = r.GetString(2), Region = r.GetString(3),
                Lat = r.GetDouble(4), Lon = r.GetDouble(5), HasAirport = r.GetInt32(6) == 1, HasTrain = r.GetInt32(7) == 1,
                Tags = r.GetString(8), BestSeason = r.GetString(9), Description = r.GetString(10), Attractions = r.GetString(11)
            });
        // Türkçe alfabeyle sıralanır (Ç, İ ve Ş sona kalmasın); önce yurt içi
        return list.OrderBy(c => !c.IsDomestic).ThenBy(c => c.Name, StringComparer.Create(new System.Globalization.CultureInfo("tr-TR"), false)).ToList();
    }

    /// <summary>Haversine ile kuş uçuşu mesafe, yol payı için %15 eklenir.</summary>
    public double Distance(City a, City b)
    {
        const double R = 6371;
        double dLat = (b.Lat - a.Lat) * Math.PI / 180, dLon = (b.Lon - a.Lon) * Math.PI / 180;
        double h = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                   Math.Cos(a.Lat * Math.PI / 180) * Math.Cos(b.Lat * Math.PI / 180) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return R * 2 * Math.Atan2(Math.Sqrt(h), Math.Sqrt(1 - h)) * 1.15;
    }
}
