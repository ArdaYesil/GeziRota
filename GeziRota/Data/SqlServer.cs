using System.Collections.Concurrent;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;

namespace GeziRota.Data;

/// <summary>
/// Online veritabanı (SQL Server): bağlantı, şema ve bu bilgisayardaki verinin aktarılması.
/// Metin sütunları SQLite'taki gibi harfi harfine karşılaştırılır; yalnızca e-postada büyük/küçük harf fark etmez.
/// </summary>
internal static class SqlServer
{
    private const string Text = "COLLATE Latin1_General_100_BIN2 NOT NULL";
    private const string TextNull = "COLLATE Latin1_General_100_BIN2 NULL";

    /// <summary>Tablolar, yabancı anahtar sırasıyla. Var olan tabloya dokunulmaz.</summary>
    private static readonly (string name, string columns)[] Tables =
    [
        ("Users", $"""
            Id INT IDENTITY PRIMARY KEY, FullName NVARCHAR(200) {Text},
            Email NVARCHAR(254) COLLATE Latin1_General_100_CI_AS NOT NULL UNIQUE,
            PasswordHash NVARCHAR(200) {Text}, Salt NVARCHAR(200) {Text}, CreatedAt NVARCHAR(40) {Text},
            IsAdmin INT NOT NULL DEFAULT 0, EmailState INT NOT NULL DEFAULT 0
            """),
        ("Cities", $"""
            Id INT IDENTITY PRIMARY KEY, Name NVARCHAR(100) {Text}, Country NVARCHAR(100) {Text}, Region NVARCHAR(100) {Text},
            Lat FLOAT NOT NULL, Lon FLOAT NOT NULL, HasAirport INT NOT NULL, HasTrain INT NOT NULL,
            Tags NVARCHAR(1000) {Text}, BestSeason NVARCHAR(200) {Text}, Description NVARCHAR(MAX) {Text}, Attractions NVARCHAR(MAX) {Text}
            """),
        ("Hotels", $"""
            Id INT IDENTITY PRIMARY KEY, CityId INT NOT NULL REFERENCES Cities(Id), Name NVARCHAR(400) {Text}, Stars INT NOT NULL,
            PricePerNight FLOAT NOT NULL, Rating FLOAT NOT NULL, Features NVARCHAR(MAX) {Text},
            Source NVARCHAR(50) {Text}, Lat FLOAT NULL, Lon FLOAT NULL, INDEX IX_Hotels_City (CityId)
            """),
        ("Trips", $"""
            Id INT IDENTITY PRIMARY KEY, Code NVARCHAR(40) {Text}, Type NVARCHAR(20) {Text}, Company NVARCHAR(200) {Text},
            FromCityId INT NOT NULL REFERENCES Cities(Id), ToCityId INT NOT NULL REFERENCES Cities(Id),
            DepartTime NVARCHAR(40) {Text}, ArriveTime NVARCHAR(40) {Text}, Price FLOAT NOT NULL, TotalSeats INT NOT NULL,
            Source NVARCHAR(50) {Text}, Status NVARCHAR(20) COLLATE Latin1_General_100_BIN2 NOT NULL DEFAULT N'Aktif',
            INDEX IX_Trips_Route (FromCityId, ToCityId, DepartTime)
            """),
        ("GeneratedRoutes", $"""
            FromCityId INT NOT NULL, ToCityId INT NOT NULL, Day NVARCHAR(10) {Text},
            RealFlights INT NOT NULL DEFAULT 0, RealBuses INT NOT NULL DEFAULT 0, PRIMARY KEY (FromCityId, ToCityId, Day)
            """),
        ("BusSchedules", $"""
            FromCityId INT NOT NULL, ToCityId INT NOT NULL, FetchedAt NVARCHAR(40) {Text}, Fares NVARCHAR(MAX) {Text},
            PRIMARY KEY (FromCityId, ToCityId)
            """),
        ("Bookings", $"""
            Id INT IDENTITY PRIMARY KEY, UserId INT NOT NULL REFERENCES Users(Id), Pnr NVARCHAR(20) {Text}, Kind NVARCHAR(20) {Text},
            TripId INT NULL REFERENCES Trips(Id), HotelId INT NULL REFERENCES Hotels(Id),
            StartDate NVARCHAR(40) {Text}, EndDate NVARCHAR(40) {TextNull}, People INT NOT NULL, Seats NVARCHAR(1000) {TextNull},
            TotalPrice FLOAT NOT NULL, Status NVARCHAR(20) {Text}, PackageCode NVARCHAR(40) {TextNull}, CreatedAt NVARCHAR(40) {Text},
            INDEX IX_Bookings_Trip (TripId), INDEX IX_Bookings_User (UserId), INDEX IX_Bookings_Hotel (HotelId)
            """),
        ("Plans", $"""
            Id INT IDENTITY PRIMARY KEY, UserId INT NOT NULL REFERENCES Users(Id), Title NVARCHAR(400) {Text},
            CityId INT NOT NULL REFERENCES Cities(Id), StartDate NVARCHAR(40) {Text}, EndDate NVARCHAR(40) {Text},
            PlanText NVARCHAR(MAX) {Text}, CreatedAt NVARCHAR(40) {Text}, INDEX IX_Plans_User (UserId)
            """),
        ("Places", $"""
            Id INT IDENTITY PRIMARY KEY, CityId INT NOT NULL REFERENCES Cities(Id), Name NVARCHAR(400) {Text}, Kind NVARCHAR(100) {Text},
            Lat FLOAT NOT NULL, Lon FLOAT NOT NULL, Wiki NVARCHAR(400) {TextNull}, INDEX IX_Places_City (CityId)
            """),
        // Fiyat tahmininin sürümü (SQLite'ta PRAGMA user_version)
        ("AppInfo", "Id INT PRIMARY KEY CHECK (Id = 1), FareVersion INT NOT NULL")
    ];

    /// <summary>Bağlantı bilgisini denetler ve tamamlar.</summary>
    /// <param name="overInternet">Şifre ve veriler internetten geçiyorsa bağlantı şifreli olmaya zorlanır; site ile veritabanı aynı ağdaysa verilen ayar kullanılır.</param>
    /// <exception cref="InvalidOperationException">Metin bir SQL Server bağlantı bilgisi değilse.</exception>
    public static string Normalize(string connectionString, bool overInternet = true)
    {
        SqlConnectionStringBuilder b;
        try { b = new SqlConnectionStringBuilder(connectionString.Trim()); }
        catch (Exception ex) when (ex is ArgumentException or FormatException or KeyNotFoundException)
        {
            // Hata metni yapıştırılan bilgiyi içerebileceği için gösterilmez
            throw new InvalidOperationException("Bu bir SQL Server bağlantı bilgisi değil. Sunucu panelindeki \"connection string\" satırının tamamını yapıştır.");
        }
        if (b.DataSource.Length == 0 || b.InitialCatalog.Length == 0)
            throw new InvalidOperationException("Bağlantı bilgisinde sunucu (Server) ya da veritabanı adı (Database) eksik.");
        if (overInternet && b.Encrypt == SqlConnectionEncryptOption.Optional) b.Encrypt = SqlConnectionEncryptOption.Mandatory;
        (b.ConnectTimeout, b.ConnectRetryCount, b.ApplicationName) = (15, 3, "BiletRota");
        return b.ConnectionString;
    }

    /// <summary>Havuzdaki bağlantıların son kullanıldığı an (bağlantı numarasına göre).</summary>
    private static readonly ConcurrentDictionary<Guid, long> LastUsed = new();
    private const int IdleLimitMs = 10_000;

    /// <summary>
    /// Bağlantı açar. Sunucu boşta kalan bağlantıyı haber vermeden kapatabildiği için bir süredir kullanılmayan bağlantı önce yoklanır,
    /// kopmuşsa yenisi açılır.
    /// </summary>
    public static SqlConnection Open(string connectionString)
    {
        var con = new SqlConnection(connectionString);
        try
        {
            con.Open();
            if (LastUsed.TryGetValue(con.ClientConnectionId, out var last) && Environment.TickCount64 - last > IdleLimitMs && !IsAlive(con))
            {
                SqlConnection.ClearPool(con);
                con.Dispose();
                LastUsed.Clear();
                con = new SqlConnection(connectionString);
                con.Open();
            }
            if (LastUsed.Count > 500) LastUsed.Clear();
            LastUsed[con.ClientConnectionId] = Environment.TickCount64;
            return con;
        }
        catch { con.Dispose(); throw; }
    }

    private static bool IsAlive(SqlConnection con)
    {
        try
        {
            using var cmd = con.CreateCommand();
            (cmd.CommandText, cmd.CommandTimeout) = ("SELECT 1", 5);
            cmd.ExecuteScalar();
            return true;
        }
        catch (Exception ex) when (ex is SqlException or InvalidOperationException) { return false; }
    }

    /// <summary>Eksik tabloları oluşturur.</summary>
    public static void CreateTables(SqlConnection con, SqlTransaction? tx = null)
    {
        using var cmd = con.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = string.Join("\n", Tables.Select(t => $"IF OBJECT_ID(N'{t.name}', N'U') IS NULL CREATE TABLE {t.name} ({t.columns});"));
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// Yazma işlemi başlatır. SQLite'ta olduğu gibi aynı anda yalnızca bir yazma işlemi çalışır:
    /// aynı koltuk iki kişiye satılamaz, aynı sefer iki kez eklenemez.
    /// </summary>
    public static SqlTransaction BeginWrite(SqlConnection con)
    {
        var tx = con.BeginTransaction();
        try
        {
            using var cmd = con.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                DECLARE @r INT;
                EXEC @r = sp_getapplock @Resource = N'BiletRota-yazma', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000;
                SELECT @r;
                """;
            if (Convert.ToInt32(cmd.ExecuteScalar()) < 0) throw new InvalidOperationException("Veritabanı şu an çok yoğun. Birazdan yeniden dene.");
            return tx;
        }
        catch { tx.Dispose(); throw; }
    }

    /// <summary>
    /// Boş bir online veritabanına bu bilgisayardaki bütün kayıtları numaralarıyla aktarır; yarıda kalırsa hiçbiri yazılmaz.
    /// Veritabanında kayıt varsa dokunulmaz.
    /// </summary>
    /// <returns>Aktarılan kayıt sayısı; veritabanı doluysa null.</returns>
    public static int? CopyFrom(SqliteConnection local, SqlConnection server)
    {
        using var tx = BeginWrite(server);
        CreateTables(server, tx);
        if (Count(server, tx, "Users") + Count(server, tx, "Cities") > 0) { tx.Commit(); return null; }

        // Aktarım sürerken yerelde yeni kayıt açılmasın
        using var hold = local.BeginTransaction();
        var total = 0;
        foreach (var (name, _) in Tables.Where(t => t.name != "AppInfo"))
        {
            using var read = local.CreateCommand();
            read.Transaction = hold;
            read.CommandText = $"SELECT * FROM {name}";
            using (var rows = read.ExecuteReader())
            using (var bulk = new SqlBulkCopy(server, SqlBulkCopyOptions.KeepIdentity | SqlBulkCopyOptions.KeepNulls | SqlBulkCopyOptions.CheckConstraints, tx))
            {
                bulk.DestinationTableName = name;
                bulk.BulkCopyTimeout = 120;
                for (var i = 0; i < rows.FieldCount; i++) bulk.ColumnMappings.Add(rows.GetName(i), rows.GetName(i));
                bulk.WriteToServer(rows);
            }
            int expected = Count(local, hold, name), copied = Count(server, tx, name);
            if (expected != copied) throw new InvalidOperationException($"{name} tablosu eksik aktarıldı ({copied}/{expected}). Hiçbir kayıt yazılmadı.");
            total += copied;
        }
        using (var version = local.CreateCommand())
        {
            version.Transaction = hold;
            version.CommandText = "PRAGMA user_version";
            using var write = server.CreateCommand();
            write.Transaction = tx;
            write.CommandText = "INSERT INTO AppInfo(Id, FareVersion) VALUES(1, @v)";
            write.Parameters.AddWithValue("@v", Convert.ToInt32(version.ExecuteScalar()));
            write.ExecuteNonQuery();
        }
        tx.Commit();
        return total;
    }

    private static int Count(DbConnection con, DbTransaction tx, string table)
    {
        using var cmd = con.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = $"SELECT COUNT(*) FROM {table}";
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    /// <summary>Kullanıcıya gösterilecek hata; sunucu adı ve şifre gibi ayrıntılar içermez.</summary>
    public static string Explain(DbException ex) => (ex as SqlException)?.Number switch
    {
        18456 => "Kullanıcı adı ya da şifre yanlış. Bağlantı bilgisini sunucu panelinden şifresiyle birlikte yeniden kopyala.",
        18452 or 4060 => "Kullanıcı adı, şifre ya da veritabanı adı kabul edilmedi. Bağlantı bilgisini sunucu panelinden yeniden kopyala.",
        -2 => "Veritabanı zamanında yanıt vermedi. Birazdan yeniden dene.",
        _ when ex.Message.Contains("certificate", StringComparison.OrdinalIgnoreCase) => "Sunucunun güvenlik sertifikası doğrulanamadı.",
        _ => "Online veritabanına ulaşılamadı. İnternet bağlantını, sunucuda uzaktan erişimin (Remote access) açık olduğunu ve \"Local\" değil \"Remote access\" satırını yapıştırdığını kontrol et."
    };
}
