using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GeziRota.Data;

namespace GeziRota.Services;

/// <summary>Uygulama ayarları (%LOCALAPPDATA%\GeziRota\settings.json). API anahtarları, e-posta hesabı ve veritabanı bağlantısı dosyaya şifreli yazılır.</summary>
public class AppSettings
{
    /// <summary>Gemini anahtarı: öneriler ve AI Asistan için. Boşsa çevrimdışı öneri motoru çalışır.</summary>
    public string ApiKey { get; set; } = "";

    /// <summary>Ignav anahtarı: gerçek uçuş verisi için. Boşsa uçuşlar uygulama tarafından üretilir.</summary>
    public string FlightApiKey { get; set; } = "";

    /// <summary>CollectAPI anahtarı: gerçek otobüs verisi için. Boşsa otobüs seferleri uygulama tarafından üretilir.</summary>
    public string BusApiKey { get; set; } = "";

    /// <summary>Doğrulama kodlarını gönderen Gmail hesabı ve 16 haneli uygulama şifresi. Boşsa e-posta gönderilmez.</summary>
    public string MailAddress { get; set; } = "";
    public string MailPassword { get; set; } = "";
    public string Skin { get; set; } = "WXI";

    /// <summary>Online veritabanının bağlantı bilgisi (SQL Server). Boşsa bu bilgisayardaki veritabanı dosyası kullanılır.</summary>
    public string DatabaseConnection { get; set; } = "";

    private static string FilePath => Path.Combine(Database.AppFolder, "settings.json");
    private static AppSettings? _current;
    private static DateTime _loadedAt;
    public static AppSettings Current => _current ??= Load();

    /// <summary>Ayarlar masaüstü uygulamasından değiştirildiyse web sitesi yeniden başlatılmadan yenisini okur.</summary>
    public static void ReloadIfChanged()
    {
        if (_current != null && File.GetLastWriteTimeUtc(FilePath) != _loadedAt) _current = Load();
    }

    /// <summary>Dosyadaki biçim: anahtarlar şifreli metin olarak durur.</summary>
    private sealed record Stored(string? ApiKey, string? FlightApiKey, string? BusApiKey, string? Skin, string? MailAddress = null, string? MailPassword = null, string? DatabaseConnection = null);

    private const string Prefix = "dpapi:";

    private static AppSettings Load()
    {
        var s = ReadFile();
        // Sunucuda ayar dosyası yoktur: anahtarlar panelde ortam değişkeni olarak tutulur
        static string Env(string name, string saved) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v.Trim() : saved;
        s.ApiKey = Env("BILETROTA_GEMINI", s.ApiKey);
        s.FlightApiKey = Env("BILETROTA_IGNAV", s.FlightApiKey);
        s.BusApiKey = Env("BILETROTA_COLLECTAPI", s.BusApiKey);
        s.MailAddress = Env("BILETROTA_MAIL", s.MailAddress);
        s.MailPassword = string.Concat(Env("BILETROTA_MAIL_SIFRE", s.MailPassword).Where(c => !char.IsWhiteSpace(c)));
        return s;
    }

    private static AppSettings ReadFile()
    {
        _loadedAt = File.GetLastWriteTimeUtc(FilePath);
        try
        {
            if (File.Exists(FilePath) && JsonSerializer.Deserialize<Stored>(File.ReadAllText(FilePath)) is { } f)
            {
                var settings = new AppSettings
                {
                    ApiKey = Unprotect(f.ApiKey), FlightApiKey = Unprotect(f.FlightApiKey), BusApiKey = Unprotect(f.BusApiKey), Skin = f.Skin ?? "WXI",
                    MailAddress = Unprotect(f.MailAddress), MailPassword = Unprotect(f.MailPassword),
                    DatabaseConnection = Unprotect(f.DatabaseConnection)
                };
                // Eski sürümün düz yazıyla kaydettiği anahtarlar ilk açılışta şifrelenir
                if (new[] { f.ApiKey, f.FlightApiKey, f.BusApiKey }.Any(k => !string.IsNullOrEmpty(k) && !k.StartsWith(Prefix)))
                    try { settings.Save(); } catch { /* yazılamadıysa sonraki açılışta yeniden denenir */ }
                return settings;
            }
        }
        catch { /* bozuk dosya: varsayılanlarla devam */ }
        return new AppSettings();
    }

    public void Save()
    {
        Directory.CreateDirectory(Database.AppFolder);
        var json = JsonSerializer.Serialize(new Stored(Protect(ApiKey), Protect(FlightApiKey), Protect(BusApiKey), Skin, Protect(MailAddress), Protect(MailPassword), Protect(DatabaseConnection)),
            new JsonSerializerOptions { WriteIndented = true });
        // Yarım yazılmış dosya anahtarları kaybettirmesin: önce geçici dosyaya yaz, sonra yerine koy
        File.WriteAllText(FilePath + ".tmp", json);
        File.Move(FilePath + ".tmp", FilePath, true);
    }

    /// <summary>Windows'un DPAPI şifrelemesi: metin yalnızca aynı Windows hesabında, aynı bilgisayarda çözülür.</summary>
    private static string Protect(string key) => string.IsNullOrEmpty(key) ? ""
        : Prefix + Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(key), null, DataProtectionScope.CurrentUser));

    private static string Unprotect(string? stored)
    {
        if (string.IsNullOrEmpty(stored) || !stored.StartsWith(Prefix)) return stored ?? "";
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(stored[Prefix.Length..]), null, DataProtectionScope.CurrentUser)); }
        catch (Exception ex) when (ex is CryptographicException or FormatException) { return ""; }   // başka bilgisayardan kopyalanmış dosya
    }
}
