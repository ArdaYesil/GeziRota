using Microsoft.Data.Sqlite;

namespace GeziRota.Data;

/// <summary>SQLite veritabanının yeri, şeması ve ilk verileri.</summary>
public static class Database
{
    public static string AppFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GeziRota");

    public static string DbPath { get; } = Path.Combine(AppFolder, "gezirota.db");

    private static string ConnectionString => new SqliteConnectionStringBuilder { DataSource = DbPath, ForeignKeys = true }.ToString();

    public static SqliteConnection Open()
    {
        var con = new SqliteConnection(ConnectionString);
        con.Open();
        return con;
    }

    public static void Initialize()
    {
        Directory.CreateDirectory(AppFolder);
        using var con = Open();
        Exec(con, """
            CREATE TABLE IF NOT EXISTS Users(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                FullName TEXT NOT NULL,
                Email TEXT NOT NULL UNIQUE COLLATE NOCASE,
                PasswordHash TEXT NOT NULL,
                Salt TEXT NOT NULL,
                CreatedAt TEXT NOT NULL);

            CREATE TABLE IF NOT EXISTS Cities(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL, Country TEXT NOT NULL, Region TEXT NOT NULL,
                Lat REAL NOT NULL, Lon REAL NOT NULL,
                HasAirport INTEGER NOT NULL, HasTrain INTEGER NOT NULL,
                Tags TEXT NOT NULL, BestSeason TEXT NOT NULL,
                Description TEXT NOT NULL, Attractions TEXT NOT NULL);

            CREATE TABLE IF NOT EXISTS Hotels(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                CityId INTEGER NOT NULL REFERENCES Cities(Id),
                Name TEXT NOT NULL, Stars INTEGER NOT NULL,
                PricePerNight REAL NOT NULL, Rating REAL NOT NULL, Features TEXT NOT NULL);

            CREATE TABLE IF NOT EXISTS Trips(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Code TEXT NOT NULL, Type TEXT NOT NULL, Company TEXT NOT NULL,
                FromCityId INTEGER NOT NULL REFERENCES Cities(Id),
                ToCityId INTEGER NOT NULL REFERENCES Cities(Id),
                DepartTime TEXT NOT NULL, ArriveTime TEXT NOT NULL,
                Price REAL NOT NULL, TotalSeats INTEGER NOT NULL);
            CREATE INDEX IF NOT EXISTS IX_Trips_Route ON Trips(FromCityId, ToCityId, DepartTime);

            CREATE TABLE IF NOT EXISTS GeneratedRoutes(
                FromCityId INTEGER NOT NULL, ToCityId INTEGER NOT NULL, Day TEXT NOT NULL,
                PRIMARY KEY(FromCityId, ToCityId, Day));

            CREATE TABLE IF NOT EXISTS BusSchedules(
                FromCityId INTEGER NOT NULL, ToCityId INTEGER NOT NULL,
                FetchedAt TEXT NOT NULL, Fares TEXT NOT NULL,
                PRIMARY KEY(FromCityId, ToCityId));

            CREATE TABLE IF NOT EXISTS Bookings(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                UserId INTEGER NOT NULL REFERENCES Users(Id),
                Pnr TEXT NOT NULL,
                Kind TEXT NOT NULL,
                TripId INTEGER NULL REFERENCES Trips(Id),
                HotelId INTEGER NULL REFERENCES Hotels(Id),
                StartDate TEXT NOT NULL, EndDate TEXT NULL,
                People INTEGER NOT NULL, Seats TEXT NULL,
                TotalPrice REAL NOT NULL, Status TEXT NOT NULL,
                PackageCode TEXT NULL, CreatedAt TEXT NOT NULL);
            -- Dolu koltuk sayısı ve kullanıcının rezervasyonları tüm tablo taranmadan bulunsun
            CREATE INDEX IF NOT EXISTS IX_Bookings_Trip ON Bookings(TripId);
            CREATE INDEX IF NOT EXISTS IX_Bookings_User ON Bookings(UserId);

            CREATE TABLE IF NOT EXISTS Plans(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                UserId INTEGER NOT NULL REFERENCES Users(Id),
                Title TEXT NOT NULL, CityId INTEGER NOT NULL REFERENCES Cities(Id),
                StartDate TEXT NOT NULL, EndDate TEXT NOT NULL,
                PlanText TEXT NOT NULL, CreatedAt TEXT NOT NULL);

            CREATE TABLE IF NOT EXISTS Places(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                CityId INTEGER NOT NULL REFERENCES Cities(Id),
                Name TEXT NOT NULL, Kind TEXT NOT NULL, Lat REAL NOT NULL, Lon REAL NOT NULL);
            CREATE INDEX IF NOT EXISTS IX_Places_City ON Places(CityId);
            CREATE INDEX IF NOT EXISTS IX_Hotels_City ON Hotels(CityId);
            """);

        // Sonradan eklenen sütunlar: eski veritabanları da açılırken güncellenir
        AddColumnIfMissing(con, "Trips", "Source", "TEXT NOT NULL DEFAULT 'Simülasyon'");
        AddColumnIfMissing(con, "GeneratedRoutes", "RealFlights", "INTEGER NOT NULL DEFAULT 0");
        AddColumnIfMissing(con, "GeneratedRoutes", "RealBuses", "INTEGER NOT NULL DEFAULT 0");
        // Admin yetkisi (yalnızca veritabanından ya da admin panelinden verilir) ve seferin durumu (Aktif / İptal)
        AddColumnIfMissing(con, "Users", "IsAdmin", "INTEGER NOT NULL DEFAULT 0");
        AddColumnIfMissing(con, "Trips", "Status", "TEXT NOT NULL DEFAULT 'Aktif'");
        // E-posta doğrulaması. Bu özellikten önce açılan hesaplar doğrulanmış sayılır: admin 1, üyeler 2
        // (üyelerin adresleri uydurma olabilir, onlara e-posta gönderilmez)
        if (AddColumnIfMissing(con, "Users", "EmailState", "INTEGER NOT NULL DEFAULT 0"))
            Exec(con, "UPDATE Users SET EmailState = CASE WHEN IsAdmin = 1 THEN 1 ELSE 2 END");
        // Otelin kaynağı (Örnek / OpenStreetMap) ve konumu
        AddColumnIfMissing(con, "Hotels", "Source", "TEXT NOT NULL DEFAULT 'Örnek'");
        AddColumnIfMissing(con, "Hotels", "Lat", "REAL NULL");
        AddColumnIfMissing(con, "Hotels", "Lon", "REAL NULL");
        // Yerin Vikipedi sayfası (NULL = henüz aktarılmadı)
        AddColumnIfMissing(con, "Places", "Wiki", "TEXT NULL");

        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM Cities";
        if (Convert.ToInt32(cmd.ExecuteScalar()) == 0)
            Seed(con);
        RealPlaceImporter.ImportMissing(con);
    }

    /// <summary>Sütun yoksa ekler; eklediyse true döner.</summary>
    private static bool AddColumnIfMissing(SqliteConnection con, string table, string column, string definition)
    {
        using var check = con.CreateCommand();
        check.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('{table}') WHERE name = '{column}'";
        if (Convert.ToInt32(check.ExecuteScalar()) > 0) return false;
        Exec(con, $"ALTER TABLE {table} ADD COLUMN {column} {definition}");
        return true;
    }

    private static void Seed(SqliteConnection con)
    {
        using var tx = con.BeginTransaction();
        foreach (var c in SeedData.Cities())
        {
            using var cmd = con.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO Cities(Name,Country,Region,Lat,Lon,HasAirport,HasTrain,Tags,BestSeason,Description,Attractions)
                VALUES($n,$c,$r,$lat,$lon,$a,$t,$tags,$s,$d,$at); SELECT last_insert_rowid();
                """;
            cmd.Parameters.AddWithValue("$n", c.Name);
            cmd.Parameters.AddWithValue("$c", c.Country);
            cmd.Parameters.AddWithValue("$r", c.Region);
            cmd.Parameters.AddWithValue("$lat", c.Lat);
            cmd.Parameters.AddWithValue("$lon", c.Lon);
            cmd.Parameters.AddWithValue("$a", c.HasAirport ? 1 : 0);
            cmd.Parameters.AddWithValue("$t", c.HasTrain ? 1 : 0);
            cmd.Parameters.AddWithValue("$tags", c.Tags);
            cmd.Parameters.AddWithValue("$s", c.BestSeason);
            cmd.Parameters.AddWithValue("$d", c.Description);
            cmd.Parameters.AddWithValue("$at", c.Attractions);
            c.Id = Convert.ToInt32(cmd.ExecuteScalar());

            foreach (var h in SeedData.HotelsFor(c))
            {
                using var hc = con.CreateCommand();
                hc.Transaction = tx;
                hc.CommandText = "INSERT INTO Hotels(CityId,Name,Stars,PricePerNight,Rating,Features) VALUES($c,$n,$s,$p,$r,$f)";
                hc.Parameters.AddWithValue("$c", c.Id);
                hc.Parameters.AddWithValue("$n", h.Name);
                hc.Parameters.AddWithValue("$s", h.Stars);
                hc.Parameters.AddWithValue("$p", (double)h.PricePerNight);
                hc.Parameters.AddWithValue("$r", h.Rating);
                hc.Parameters.AddWithValue("$f", h.Features);
                hc.ExecuteNonQuery();
            }
        }
        tx.Commit();
        // Hazır kullanıcı hesabı eklenmez: koda şifre yazılmaması için hesap uygulamadan "Kayıt Ol" ile açılır.
    }

    private static void Exec(SqliteConnection con, string sql)
    {
        using var cmd = con.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}
