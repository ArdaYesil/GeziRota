using System.Net.Mail;
using System.Security.Cryptography;
using GeziRota.Models;

namespace GeziRota.Services;

/// <summary>Veritabanında saklanan şifre özeti ve tuzu (ikisi de Base64).</summary>
public sealed record PasswordHash(string Hash, string Salt)
{
    private const int Iterations = 100_000;

    /// <summary>Yeni rastgele tuzla PBKDF2-SHA256 özeti üretir.</summary>
    public static PasswordHash Create(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        return new PasswordHash(Convert.ToBase64String(Derive(password, salt)), Convert.ToBase64String(salt));
    }

    /// <summary>Girilen şifre bu özetle eşleşiyor mu? (Sabit süreli karşılaştırma)</summary>
    public bool Verify(string password)
    {
        var expected = Convert.FromBase64String(Hash);
        var actual = Derive(password, Convert.FromBase64String(Salt));
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    private static byte[] Derive(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
}

/// <summary>Kayıt, giriş, oturumdaki kullanıcı ve profil işlemleri.</summary>
public sealed class AuthService(IUserRepository users) : IAuthService
{
    public User? CurrentUser { get; private set; }
    public bool IsLoggedIn => CurrentUser != null;
    public event EventHandler? SessionChanged;

    public bool Register(string fullName, string email, string password, out string error)
    {
        fullName = fullName.Trim();
        email = email.Trim();
        if (!ValidateProfile(fullName, email, null, out error)) return false;
        if (!ValidatePassword(password, out error)) return false;

        users.Add(fullName, email, PasswordHash.Create(password));
        return true;
    }

    public bool Login(string email, string password, out string error)
    {
        error = "";
        var found = users.FindByEmail(email);
        if (found == null || !found.Value.password.Verify(password))
        {
            error = "E-posta veya şifre hatalı.";
            return false;
        }
        CurrentUser = found.Value.user;
        SessionChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void Logout()
    {
        CurrentUser = null;
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool UpdateProfile(string fullName, string email, out string error)
    {
        if (CurrentUser == null) { error = "Önce giriş yapmalısın."; return false; }
        fullName = fullName.Trim();
        email = email.Trim();
        if (!ValidateProfile(fullName, email, CurrentUser.Id, out error)) return false;

        users.UpdateProfile(CurrentUser.Id, fullName, email);
        CurrentUser = new User { Id = CurrentUser.Id, FullName = fullName, Email = email, IsAdmin = CurrentUser.IsAdmin };
        SessionChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool ChangePassword(string currentPassword, string newPassword, out string error)
    {
        if (CurrentUser == null) { error = "Önce giriş yapmalısın."; return false; }
        var stored = users.GetPassword(CurrentUser.Id);
        if (stored == null || !stored.Verify(currentPassword)) { error = "Mevcut şifre hatalı."; return false; }
        if (currentPassword == newPassword) { error = "Yeni şifre eskisiyle aynı olamaz."; return false; }
        if (!ValidatePassword(newPassword, out error)) return false;

        users.UpdatePassword(CurrentUser.Id, PasswordHash.Create(newPassword));
        return true;
    }

    private bool ValidateProfile(string fullName, string email, int? userId, out string error)
    {
        error = "";
        if (fullName.Length < 3) error = "Ad soyad en az 3 karakter olmalı.";
        else if (!MailAddress.TryCreate(email, out _)) error = "Geçerli bir e-posta adresi girin.";
        else if (users.EmailExists(email, userId)) error = "Bu e-posta ile zaten bir hesap var.";
        return error == "";
    }

    private static bool ValidatePassword(string password, out string error)
    {
        error = password.Length < 6 || !password.Any(char.IsDigit) || !password.Any(char.IsLetter)
            ? "Şifre en az 6 karakter olmalı, harf ve rakam içermeli."
            : "";
        return error == "";
    }
}
