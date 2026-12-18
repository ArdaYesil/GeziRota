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

/// <summary>Hatanın ait olduğu form alanı.</summary>
public enum AuthField { None, Name, Email, EmailTaken, Password, CurrentPassword }

/// <summary>Kayıt, giriş, oturumdaki kullanıcı ve profil işlemleri.</summary>
public sealed class AuthService(IUserRepository users) : IAuthService
{
    public User? CurrentUser { get; private set; }
    public bool IsLoggedIn => CurrentUser != null;
    public event EventHandler? SessionChanged;

    /// <summary>Son hatanın hangi alanla ilgili olduğu (ekran o alanı işaretler).</summary>
    public AuthField LastErrorField { get; private set; }

    public bool Register(string fullName, string email, string password, out string error)
    {
        LastErrorField = AuthField.None;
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
        LastErrorField = AuthField.None;
        if (string.IsNullOrWhiteSpace(email)) return Fail(AuthField.Email, "E-posta adresini yaz.", out error);
        if (password.Length == 0) return Fail(AuthField.Password, "Şifreni yaz.", out error);
        var found = users.FindByEmail(email);
        if (found == null)
            return Fail(AuthField.Email, "Bu e-posta adresiyle kayıtlı bir hesap bulunamadı. Hesabın yoksa \"Kayıt Ol\" sekmesinden oluşturabilirsin.", out error);
        if (!found.Value.password.Verify(password))
            return Fail(AuthField.Password, "Şifre hatalı. Büyük / küçük harfe dikkat ederek tekrar dene.", out error);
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
        LastErrorField = AuthField.None;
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
        LastErrorField = AuthField.None;
        if (CurrentUser == null) { error = "Önce giriş yapmalısın."; return false; }
        var stored = users.GetPassword(CurrentUser.Id);
        if (stored == null || !stored.Verify(currentPassword)) return Fail(AuthField.CurrentPassword, "Mevcut şifren hatalı.", out error);
        if (currentPassword == newPassword) return Fail(AuthField.Password, "Yeni şifre eskisiyle aynı olamaz.", out error);
        if (!ValidatePassword(newPassword, out error)) return false;

        users.UpdatePassword(CurrentUser.Id, PasswordHash.Create(newPassword));
        return true;
    }

    private bool Fail(AuthField field, string message, out string error)
    {
        LastErrorField = field;
        error = message;
        return false;
    }

    private bool ValidateProfile(string fullName, string email, int? userId, out string error)
    {
        error = "";
        if (fullName.Length == 0) return Fail(AuthField.Name, "Adını ve soyadını yaz.", out error);
        if (fullName.Length < 3) return Fail(AuthField.Name, "Ad soyad en az 3 karakter olmalı.", out error);
        if (email.Length == 0) return Fail(AuthField.Email, "E-posta adresini yaz.", out error);
        if (!MailAddress.TryCreate(email, out _) || !email.Contains('.'))
            return Fail(AuthField.Email, "E-posta adresi geçerli görünmüyor (örnek: ad@ornek.com).", out error);
        if (users.EmailExists(email, userId))
            return Fail(AuthField.EmailTaken, "Bu e-posta adresiyle zaten bir hesap var.", out error);
        return true;
    }

    /// <summary>Şifre kuralları: en az 6 karakter, en az bir harf ve bir rakam.</summary>
    public static (bool length, bool letter, bool digit) PasswordRules(string password) =>
        (password.Length >= 6, password.Any(char.IsLetter), password.Any(char.IsDigit));

    private bool ValidatePassword(string password, out string error)
    {
        error = "";
        var (length, letter, digit) = PasswordRules(password);
        if (length && letter && digit) return true;
        var missing = new List<string>();
        if (!length) missing.Add("en az 6 karakter");
        if (!letter) missing.Add("en az bir harf");
        if (!digit) missing.Add("en az bir rakam");
        return Fail(AuthField.Password, "Şifre daha güçlü olmalı: " + string.Join(", ", missing) + " gerekiyor.", out error);
    }
}
