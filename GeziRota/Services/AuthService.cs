using System.Net.Mail;
using System.Security.Cryptography;
using GeziRota.Data;
using GeziRota.Models;

namespace GeziRota.Services;

/// <summary>Kayıt, giriş ve oturumdaki kullanıcı.</summary>
public static class AuthService
{
    public static User? CurrentUser { get; private set; }
    public static bool IsLoggedIn => CurrentUser != null;
    public static event EventHandler? SessionChanged;

    private const int Iterations = 100_000;

    public static bool Register(string fullName, string email, string password, out string error)
    {
        error = "";
        fullName = fullName.Trim();
        email = email.Trim();
        if (fullName.Length < 3) { error = "Ad soyad en az 3 karakter olmalı."; return false; }
        if (!MailAddress.TryCreate(email, out _)) { error = "Geçerli bir e-posta adresi girin."; return false; }
        if (password.Length < 6 || !password.Any(char.IsDigit) || !password.Any(char.IsLetter))
        { error = "Şifre en az 6 karakter olmalı, harf ve rakam içermeli."; return false; }

        using var con = Database.Open();
        using (var check = con.CreateCommand())
        {
            check.CommandText = "SELECT COUNT(*) FROM Users WHERE Email = $e";
            check.Parameters.AddWithValue("$e", email);
            if (Convert.ToInt32(check.ExecuteScalar()) > 0) { error = "Bu e-posta ile zaten bir hesap var."; return false; }
        }

        var salt = RandomNumberGenerator.GetBytes(16);
        using var cmd = con.CreateCommand();
        cmd.CommandText = "INSERT INTO Users(FullName,Email,PasswordHash,Salt,CreatedAt) VALUES($n,$e,$h,$s,$c)";
        cmd.Parameters.AddWithValue("$n", fullName);
        cmd.Parameters.AddWithValue("$e", email);
        cmd.Parameters.AddWithValue("$h", Convert.ToBase64String(Hash(password, salt)));
        cmd.Parameters.AddWithValue("$s", Convert.ToBase64String(salt));
        cmd.Parameters.AddWithValue("$c", DateTime.Now.ToString("o"));
        cmd.ExecuteNonQuery();
        return true;
    }

    public static bool Login(string email, string password, out string error)
    {
        error = "";
        using var con = Database.Open();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT Id, FullName, Email, PasswordHash, Salt FROM Users WHERE Email = $e";
        cmd.Parameters.AddWithValue("$e", email.Trim());
        using var r = cmd.ExecuteReader();
        if (!r.Read()) { error = "E-posta veya şifre hatalı."; return false; }

        var expected = Convert.FromBase64String(r.GetString(3));
        var actual = Hash(password, Convert.FromBase64String(r.GetString(4)));
        if (!CryptographicOperations.FixedTimeEquals(expected, actual)) { error = "E-posta veya şifre hatalı."; return false; }

        CurrentUser = new User { Id = r.GetInt32(0), FullName = r.GetString(1), Email = r.GetString(2) };
        SessionChanged?.Invoke(null, EventArgs.Empty);
        return true;
    }

    public static void Logout()
    {
        CurrentUser = null;
        SessionChanged?.Invoke(null, EventArgs.Empty);
    }

    private static byte[] Hash(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
}
