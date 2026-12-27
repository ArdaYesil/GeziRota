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
public enum AuthField { None, Name, Email, EmailTaken, Password, CurrentPassword, Code }

/// <summary>Kayıt, giriş, oturumdaki kullanıcı ve profil işlemleri.</summary>
public sealed class AuthService(IUserRepository users, IMailSender mail, EmailCodes? emailCodes = null, LoginGuard? loginGuard = null) : IAuthService
{
    private readonly LoginGuard _guard = loginGuard ?? new LoginGuard();
    private readonly EmailCodes _codes = emailCodes ?? new EmailCodes();

    public User? CurrentUser { get; private set; }
    public bool IsLoggedIn => CurrentUser != null;
    public event EventHandler? SessionChanged;

    /// <summary>Web sitesi: her istekte, oturum çerezindeki kullanıcı veritabanından okunup yeniden oturuma alınır.</summary>
    public void Resume(User user) => CurrentUser = user;

    /// <summary>Son hatanın hangi alanla ilgili olduğu (ekran o alanı işaretler).</summary>
    public AuthField LastErrorField { get; private set; }

    public bool UsesEmailCodes => mail.IsConfigured;

    private const string WrongCode = "Kod hatalı ya da süresi dolmuş. E-postandaki son kodu yaz ya da yeni kod iste.";

    public async Task<string?> SendCodeAsync(CodePurpose purpose, string email, bool resend = false)
    {
        email = email.Trim();
        if (!mail.IsConfigured) return "Bu bilgisayarda e-posta gönderimi kapalı. Yöneticiye başvur.";
        if (!IsValidEmail(email)) return "E-posta adresi geçerli görünmüyor (örnek: ad@ornek.com).";

        var owner = users.FindByEmail(email)?.user;
        var allowed = purpose switch
        {
            CodePurpose.ResetPassword => owner?.EmailState == EmailState.Verified,
            _ => CurrentUser != null && (owner == null || owner.Id == CurrentUser.Id && owner.EmailState != EmailState.NoMail)
        };
        // Şifre sıfırlamada adresin kayıtlı olup olmadığı söylenmez: e-posta gitmese de aynı ekran açılır
        if (!allowed && purpose != CodePurpose.ResetPassword) return "Bu adrese kod gönderilemiyor.";

        if (!resend && _codes.IsPending(purpose, email)) return null;
        if (_codes.Create(purpose, email, out var error) is not { } code) return error;
        if (!allowed) return null;

        try
        {
            var reason = purpose switch
            {
                CodePurpose.ResetPassword => "BiletRota şifreni yenilemek",
                _ => "BiletRota hesabını doğrulamak"
            };
            await mail.SendAsync(email, $"BiletRota doğrulama kodun: {code}",
                $"Merhaba,\n\n{reason} için doğrulama kodun:\n\n{code}\n\nKod {EmailCodes.Lifetime.TotalMinutes:0} dakika geçerlidir. Kimseyle paylaşma.\n" +
                "Bu isteği sen yapmadıysan bu e-postayı dikkate alma.\n\nBiletRota");
            return null;
        }
        catch (MailSendException ex)
        {
            _codes.Cancel(purpose, email);
            return ex.Message;
        }
    }

    public bool MustVerify => mail.IsConfigured && CurrentUser?.EmailState == EmailState.Unverified;

    public bool ConfirmEmail(string code, out string error)
    {
        if (CurrentUser == null) { error = "Önce giriş yapmalısın."; return false; }
        return UpdateProfile(CurrentUser.FullName, CurrentUser.Email, out error, code);
    }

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

    public bool ResetPassword(string email, string code, string newPassword, out string error)
    {
        LastErrorField = AuthField.None;
        if (!ValidatePassword(newPassword, out error)) return false;
        if (!_codes.Verify(CodePurpose.ResetPassword, email, code)
            || users.FindByEmail(email) is not { user.EmailState: EmailState.Verified } found)
            return Fail(AuthField.Code, WrongCode, out error);

        users.UpdatePassword(found.user.Id, PasswordHash.Create(newPassword));
        _guard.Reset(email);
        return true;
    }

    public bool Login(string email, string password, out string error)
    {
        error = "";
        LastErrorField = AuthField.None;
        if (string.IsNullOrWhiteSpace(email) || password.Length == 0)
            return Fail(AuthField.None, "E-posta adresini ve şifreni yaz.", out error);
        if (_guard.WaitSeconds(email) is > 0 and var wait)
            return Fail(AuthField.None, $"Çok fazla hatalı deneme yapıldı. {(wait >= 60 ? $"{Math.Ceiling(wait / 60.0):0} dakika" : $"{wait} saniye")} sonra yeniden dene.", out error);
        var found = users.FindByEmail(email);
        // Hesabın var olup olmadığı belli olmasın diye iki durumda da aynı mesaj verilir
        if (found == null || !found.Value.password.Verify(password))
        {
            _guard.Failed(email);
            return Fail(AuthField.None, "E-posta veya şifre hatalı.", out error);
        }
        _guard.Reset(email);
        CurrentUser = found.Value.user;
        SessionChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void Logout()
    {
        CurrentUser = null;
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool UpdateProfile(string fullName, string email, out string error, string? code = null)
    {
        LastErrorField = AuthField.None;
        if (CurrentUser == null) { error = "Önce giriş yapmalısın."; return false; }
        fullName = fullName.Trim();
        email = email.Trim();
        if (!ValidateProfile(fullName, email, CurrentUser.Id, out error)) return false;

        var state = CurrentUser.EmailState;
        var changed = !email.Equals(CurrentUser.Email, StringComparison.OrdinalIgnoreCase);
        if (code != null || changed && mail.IsConfigured)
        {
            if (code == null) return Fail(AuthField.Code, "Yeni adresini kodla onayla.", out error);
            if (!_codes.Verify(CodePurpose.ConfirmEmail, email, code)) return Fail(AuthField.Code, WrongCode, out error);
            state = EmailState.Verified;
        }
        else if (changed) state = EmailState.Unverified;

        users.UpdateProfile(CurrentUser.Id, fullName, email, state);
        CurrentUser = new User { Id = CurrentUser.Id, FullName = fullName, Email = email, IsAdmin = CurrentUser.IsAdmin, EmailState = state };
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
        if (!IsValidEmail(email))
            return Fail(AuthField.Email, "E-posta adresi geçerli görünmüyor (örnek: ad@ornek.com).", out error);
        if (users.EmailExists(email, userId))
            return Fail(AuthField.EmailTaken, "Bu e-posta adresiyle zaten bir hesap var.", out error);
        return true;
    }

    /// <summary>Yalnızca adresin kendisi kabul edilir; "Ad &lt;adres&gt;" biçimi değil.</summary>
    public static bool IsValidEmail(string email) =>
        MailAddress.TryCreate(email, out var parsed) && parsed.Address == email && parsed.Host.Contains('.');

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
