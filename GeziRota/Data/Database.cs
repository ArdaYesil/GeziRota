using System.Data.Common;
using GeziRota.Models;
using GeziRota.Services;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;

namespace GeziRota.Data;

/// <summary>
/// Veritabanının yeri, şeması ve ilk verileri. Admin bir bağlantı bilgisi girdiyse online SQL Server (<see cref="SqlServer"/>),
/// girmediyse bu bilgisayardaki SQLite dosyası kullanılır. Seçim uygulama açılırken yapılır, çalışırken değişmez.
/// </summary>
public static class Database
{
    public static string AppFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GeziRota");

    public static string DbPath { get; } = Path.Combine(AppFolder, "gezirota.db");

    private static string ConnectionString => new SqliteConnectionStringBuilder { DataSource = DbPath, ForeignKeys = true }.ToString();

    /// <summary>Online veritabanının bağlantı bilgisi: önce BILETROTA_DB ortam değişkeni (sunucuda), sonra kayıtlı ayar; boşsa yerel dosya.</summary>
    private static string? _server;
    private static string Server => _server ??=
        Environment.GetEnvironmentVariable("BILETROTA_DB") is { Length: > 0 } env ? SqlServer.Normalize(env, overInternet: false)
        : AppSettings.Current.DatabaseConnection is { Length: > 0 } text ? SqlServer.Normalize(text) : "";

    /// <summary>Bağlantı bilgisi sunucunun ortam değişkeninde tanımlı mı?</summary>
    public static bool HasServerSetting => Environment.GetEnvironmentVariable("BILETROTA_DB") is { Length: > 0 };

    public static bool IsOnline => Server.Length > 0;

    /// <summary>Online veritabanına ulaşılamadığında bu açılış için yerel dosyaya döner; kayıtlı ayarı değiştirmez.</summary>
    public static void UseLocal() => _server = "";

    public static DbConnection Open() => IsOnline ? SqlServer.Open(Server) : OpenLocal();

    /// <summary>Yazma işlemi başlatır; iki veritabanında da aynı anda yalnızca bir yazma işlemi çalışır.</summary>
    public static DbTransaction BeginWrite(DbConnection con) => con is SqlConnection server ? SqlServer.BeginWrite(server) : con.BeginTransaction();

    /// <summary>Sonuç sayısını sınırlayan SQL eki (ORDER BY'dan sonra yazılır).</summary>
    public static string Limit(int rows) => IsOnline ? $"OFFSET 0 ROWS FETCH NEXT {rows} ROWS ONLY" : $"LIMIT {rows}";

    /// <summary>Kayıtlı seferlerin hangi fiyat tahmini sürümüyle hazırlandığını okuyan ve yazan SQL.</summary>
    public static string ReadFareVersion => IsOnline ? "SELECT FareVersion FROM AppInfo" : "PRAGMA user_version";
    public static string WriteFareVersion(int version) => IsOnline ? $"UPDATE AppInfo SET FareVersion = {version}" : $"PRAGMA user_version = {version}";

    /// <summary>
    /// Online veritabanını dener; boşsa bu bilgisayardaki kayıtları ona aktarır. Yerel dosya olduğu gibi kalır.
    /// </summary>
    /// <returns>Aktarılan kayıt sayısı; online veritabanında zaten kayıt varsa null.</returns>
    public static int? MoveTo(string connectionString)
    {
        using var server = SqlServer.Open(SqlServer.Normalize(connectionString));
        using var local = OpenLocal();
        return SqlServer.CopyFrom(local, server);
    }

    /// <summary>Veritabanı hatasının kullanıcıya gösterilecek açıklaması.</summary>
    public static string Explain(DbException ex) => ex is SqlException ? SqlServer.Explain(ex)
        : "Veritabanı şu an kullanılamıyor. Birazdan yeniden dene.";

    private static SqliteConnection OpenLocal()
    {
        var con = new SqliteConnection(ConnectionString);
        con.Open();
        return con;
    }

    public static void Initialize()
    {
        if (IsOnline)
        {
            using var server = SqlServer.Open(Server);
            SqlServer.CreateTables(server);
            using var filled = server.CreateCommand();
            filled.CommandText = "SELECT COUNT(*) FROM Cities";
            if (Convert.ToInt32(filled.ExecuteScalar()) == 0)
                throw new InvalidOperationException("Online veritabanı boş. Verinin masaüstü uygulamasındaki Veritabanı sayfasından aktarılması gerekir.");
            AddMissingCities(server);
            RealPlaceImporter.ImportMissing(server);
            return;
        }

        Directory.CreateDirectory(AppFolder);
        using var con = OpenLocal();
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

        AddMissingCities(con);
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

    /// <summary>
    /// Katalogda olup veritabanında bulunmayan şehirleri örnek otelleriyle ekler (ilk açılışta hepsi, sonradan yalnızca yeni eklenenler).
    /// Hazır kullanıcı hesabı eklenmez: koda şifre yazılmaması için hesap uygulamadan "Kayıt Ol" ile açılır.
    /// </summary>
    private static void AddMissingCities(DbConnection con)
    {
        List<City> Missing(DbTransaction? tx)
        {
            using var cmd = con.CreateCommand();
            (cmd.Transaction, cmd.CommandText) = (tx, "SELECT Name FROM Cities");
            using var r = cmd.ExecuteReader();
            var saved = new HashSet<string>();
            while (r.Read()) saved.Add(r.GetString(0));
            return SeedData.Cities().Where(c => !saved.Contains(c.Name)).ToList();
        }
        if (Missing(null).Count == 0) return;

        using var tx = BeginWrite(con);
        // Bu arada başka bir program eklemiş olabilir: yazma sırası alınınca yeniden bakılır
        foreach (var c in Missing(tx))
        {
            using var cmd = con.CreateCommand();
            cmd.Transaction = tx;
            void Add(string name, object value) { var p = cmd.CreateParameter(); (p.ParameterName, p.Value) = (name, value); cmd.Parameters.Add(p); }
            var hotels = SeedData.HotelsFor(c).ToList();
            // Şehir ve otelleri tek komutta gider; online veritabanında açılış uzamasın
            cmd.CommandText = """
                INSERT INTO Cities(Name,Country,Region,Lat,Lon,HasAirport,HasTrain,Tags,BestSeason,Description,Attractions)
                VALUES(@n,@c,@r,@lat,@lon,@a,@t,@tags,@s,@d,@at);
                """ + string.Concat(hotels.Select((_, i) =>
                $"INSERT INTO Hotels(CityId,Name,Stars,PricePerNight,Rating,Features,Source) SELECT Id,@hn{i},@hs{i},@hp{i},@hr{i},@hf{i},@src FROM Cities WHERE Name=@n;"));
            Add("@n", c.Name); Add("@c", c.Country); Add("@r", c.Region); Add("@lat", c.Lat); Add("@lon", c.Lon);
            Add("@a", c.HasAirport ? 1 : 0); Add("@t", c.HasTrain ? 1 : 0); Add("@tags", c.Tags); Add("@s", c.BestSeason);
            Add("@d", c.Description); Add("@at", c.Attractions); Add("@src", "Örnek");
            foreach (var (h, i) in hotels.Select((h, i) => (h, i)))
            {
                Add($"@hn{i}", h.Name); Add($"@hs{i}", h.Stars); Add($"@hp{i}", (double)h.PricePerNight); Add($"@hr{i}", h.Rating); Add($"@hf{i}", h.Features);
            }
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    private static void Exec(SqliteConnection con, string sql)
    {
        using var cmd = con.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}
