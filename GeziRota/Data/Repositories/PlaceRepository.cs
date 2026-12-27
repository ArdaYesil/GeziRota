using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.Data;

/// <summary>Şehirlerin gezilecek yerleri (OpenStreetMap), bilinenden az bilinene sıralı.</summary>
public sealed class PlaceRepository : RepositoryBase, IPlaceRepository
{
    protected override string TableName => "Places";

    public List<Place> GetByCity(int cityId)
    {
        using var con = Open();
        using var cmd = Command(con, "SELECT Id,CityId,Name,Kind,Lat,Lon,COALESCE(Wiki,'') FROM Places WHERE CityId = @c ORDER BY Id", ("@c", cityId));
        using var r = cmd.ExecuteReader();
        var list = new List<Place>();
        while (r.Read())
            list.Add(new Place
            {
                Id = r.GetInt32(0), CityId = r.GetInt32(1), Name = r.GetString(2), Kind = r.GetString(3),
                Lat = r.GetDouble(4), Lon = r.GetDouble(5), Wiki = r.GetString(6)
            });
        return list;
    }
}
