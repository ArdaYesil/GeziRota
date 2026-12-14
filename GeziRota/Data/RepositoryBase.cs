using System.Globalization;
using Microsoft.Data.Sqlite;

namespace GeziRota.Data;

/// <summary>
/// Tüm repository sınıflarının soyut tabanı: bağlantı açma, parametreli komut ve
/// tarih dönüştürme gibi ortak işler burada; her alt sınıf kendi tablosunu bildirir.
/// </summary>
public abstract class RepositoryBase
{
    /// <summary>Repository'nin asıl çalıştığı tablo.</summary>
    protected abstract string TableName { get; }

    protected static SqliteConnection Open() => Database.Open();

    /// <summary>Tablodaki kayıt sayısı (alt sınıfın tablosuna göre çalışır).</summary>
    public virtual int Count()
    {
        using var con = Open();
        using var cmd = con.CreateCommand();
        cmd.CommandText = $"SELECT COUNT(*) FROM {TableName}";
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    /// <summary>Parametreli komut oluşturur: ("$ad", değer) çiftleri. null değerler DBNull olur.</summary>
    protected static SqliteCommand Command(SqliteConnection con, string sql, params (string name, object? value)[] parameters)
    {
        var cmd = con.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in parameters)
            cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return cmd;
    }

    /// <summary>INSERT / UPDATE / DELETE çalıştırır, etkilenen satır sayısını döndürür.</summary>
    protected static int Execute(string sql, params (string name, object? value)[] parameters)
    {
        using var con = Open();
        using var cmd = Command(con, sql, parameters);
        return cmd.ExecuteNonQuery();
    }

    protected static object? Scalar(string sql, params (string name, object? value)[] parameters)
    {
        using var con = Open();
        using var cmd = Command(con, sql, parameters);
        return cmd.ExecuteScalar();
    }

    protected static DateTime ParseDate(string value) => DateTime.Parse(value, CultureInfo.InvariantCulture);

    protected static string ToDb(DateTime value) => value.ToString("s");
}
