using System.Reflection;
using System.Text.Json;
using GeziRota.Models;
using System.Data.Common;

namespace GeziRota.Data;

/// <summary>
/// OpenStreetMap'ten alınmış gerçek otelleri ve gezilecek yerleri veritabanına aktarır; her şehir bir kez eklenir.
/// Veri uygulamanın içinde (Data/osm.json) gelir; internet gerekmez. © OpenStreetMap katkıcıları, ODbL.
/// OpenStreetMap'te fiyat bulunmadığı için gecelik fiyat yıldız ve şehre göre tahmin edilir; puan uydurulmaz.
/// </summary>
internal static class RealPlaceImporter
{
    public static void ImportMissing(DbConnection con)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("GeziRota.osm.json")
            ?? throw new InvalidOperationException("osm.json uygulamanın içinde bulunamadı.");
        using var doc = JsonDocument.Parse(stream);

        using var tx = Database.BeginWrite(con);
        var cities = new Dictionary<string, City>();
        using (var cmd = con.CreateCommand())
        {
            cmd.Transaction = tx;
            // Yalnızca gerçek verisi henüz eklenmemiş şehirler; dosyaya sonradan eklenen şehirler de böyle aktarılır
            cmd.CommandText = """
                SELECT Id, Name, Country FROM Cities c
                WHERE NOT EXISTS (SELECT 1 FROM Places p WHERE p.CityId = c.Id)
                  AND NOT EXISTS (SELECT 1 FROM Hotels h WHERE h.CityId = c.Id AND h.Source = @real)
                """;
            var real = cmd.CreateParameter();
            (real.ParameterName, real.Value) = ("@real", Hotel.RealSource);
            cmd.Parameters.Add(real);
            using var r = cmd.ExecuteReader();
            while (r.Read()) cities[r.GetString(1)] = new City { Id = r.GetInt32(0), Name = r.GetString(1), Country = r.GetString(2) };
        }

        using var hotel = Insert(con, tx,
            "INSERT INTO Hotels(CityId,Name,Stars,PricePerNight,Rating,Features,Source,Lat,Lon) VALUES(@c,@n,@s,@p,0,@f,@src,@lat,@lon)",
            "@c", "@n", "@s", "@p", "@f", "@src", "@lat", "@lon");
        using var place = Insert(con, tx,
            "INSERT INTO Places(CityId,Name,Kind,Lat,Lon,Wiki) VALUES(@c,@n,@k,@lat,@lon,@w)", "@c", "@n", "@k", "@lat", "@lon", "@w");

        foreach (var entry in doc.RootElement.EnumerateObject())
        {
            if (!cities.TryGetValue(entry.Name, out var city)) continue;
            foreach (var h in entry.Value.GetProperty("hotels").EnumerateArray())
            {
                var name = h[0].GetString()!;
                var stars = h[1].GetInt32();
                Run(hotel, city.Id, name, stars, (double)SeedData.EstimatePrice(city, stars, name), h[2].GetString()!,
                    Hotel.RealSource, h[3].GetDouble(), h[4].GetDouble());
            }
            foreach (var p in entry.Value.GetProperty("places").EnumerateArray())
                Run(place, city.Id, p[0].GetString()!, p[1].GetString()!, p[2].GetDouble(), p[3].GetDouble(), p[4].GetString()!);
        }
        FillWikiTitles(con, tx, doc);
        tx.Commit();
    }

    /// <summary>Vikipedi başlığı eklenmeden önce aktarılmış yerleri tamamlar.</summary>
    private static void FillWikiTitles(DbConnection con, DbTransaction tx, JsonDocument doc)
    {
        using (var check = con.CreateCommand())
        {
            check.Transaction = tx;
            check.CommandText = "SELECT COUNT(*) FROM Places WHERE Wiki IS NULL";
            if (Convert.ToInt32(check.ExecuteScalar()) == 0) return;
        }
        using var update = Insert(con, tx,
            "UPDATE Places SET Wiki=@w WHERE Wiki IS NULL AND Name=@n AND CityId=(SELECT Id FROM Cities WHERE Name=@c)", "@w", "@n", "@c");
        foreach (var entry in doc.RootElement.EnumerateObject())
            foreach (var p in entry.Value.GetProperty("places").EnumerateArray())
                Run(update, p[4].GetString()!, p[0].GetString()!, entry.Name);
        using var rest = con.CreateCommand();
        rest.Transaction = tx;
        rest.CommandText = "UPDATE Places SET Wiki='' WHERE Wiki IS NULL";
        rest.ExecuteNonQuery();
    }

    private static DbCommand Insert(DbConnection con, DbTransaction tx, string sql, params string[] names)
    {
        var cmd = con.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        foreach (var n in names)
        {
            var p = cmd.CreateParameter();
            p.ParameterName = n;
            cmd.Parameters.Add(p);
        }
        return cmd;
    }

    private static void Run(DbCommand cmd, params object[] values)
    {
        for (var i = 0; i < values.Length; i++) cmd.Parameters[i].Value = values[i];
        cmd.ExecuteNonQuery();
    }
}
