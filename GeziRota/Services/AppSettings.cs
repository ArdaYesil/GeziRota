using System.Text.Json;
using GeziRota.Data;

namespace GeziRota.Services;

/// <summary>Kullanıcı ayarları (%LOCALAPPDATA%\GeziRota\settings.json).</summary>
public class AppSettings
{
    /// <summary>Gemini anahtarı: öneriler ve AI Asistan için. Boşsa çevrimdışı öneri motoru çalışır.</summary>
    public string ApiKey { get; set; } = "";

    /// <summary>Ignav anahtarı: gerçek uçuş verisi için. Boşsa uçuşlar uygulama tarafından üretilir.</summary>
    public string FlightApiKey { get; set; } = "";

    /// <summary>CollectAPI anahtarı: gerçek otobüs verisi için. Boşsa otobüs seferleri uygulama tarafından üretilir.</summary>
    public string BusApiKey { get; set; } = "";
    public string Skin { get; set; } = "WXI";

    private static string FilePath => Path.Combine(Database.AppFolder, "settings.json");
    private static AppSettings? _current;
    public static AppSettings Current => _current ??= Load();

    private static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch { /* bozuk dosya: varsayılanlarla devam */ }
        return new AppSettings();
    }

    public void Save()
    {
        Directory.CreateDirectory(Database.AppFolder);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
