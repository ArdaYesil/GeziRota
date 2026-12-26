using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using GeziRota.Models;

namespace GeziRota.Services;

/// <summary>
/// Otobüs firmalarının sefer saatlerini ve fiyatlarını CollectAPI'den getirir.
/// Servis tarih sormaz, güncel sefer listesini verir. Ücretsiz pakette ayda 100 istek hakkı vardır.
/// Belge: https://collectapi.com/tr/api/travel/seyahat-api
/// </summary>
public sealed class CollectApiBusProvider(Func<string> apiKey, string endpoint = "https://api.collectapi.com/travel/busTicket") : IBusProvider
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static readonly CultureInfo Turkish = new("tr-TR");

    /// <summary>Servis saniyede en fazla bir istek kabul eder.</summary>
    private static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(1.2);
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static DateTime _lastRequest;

    public string Name => "CollectAPI";
    public bool IsConfigured => Key != "";

    /// <summary>Sitedeki "Kopyala" düğmesi anahtarın başına "apikey" yazar; ikisi de kabul edilir.</summary>
    private string Key
    {
        get
        {
            var key = (apiKey() ?? "").Trim();
            return key.StartsWith("apikey ", StringComparison.OrdinalIgnoreCase) ? key[7..].Trim() : key;
        }
    }

    public List<BusFare> Search(City from, City to)
    {
        if (!IsConfigured) throw new BusProviderException("CollectAPI anahtarı girilmemiş.");
        var url = $"{endpoint}?from={Slug(from)}&to={Slug(to)}";
        try
        {
            // Arayüz iş parçacığını kilitlememek için istek ayrı bir görevde yapılır
            var (status, json) = Task.Run(() => SendAsync(url)).GetAwaiter().GetResult();
            return Parse(status, json);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new BusProviderException("CollectAPI'ye ulaşılamadı (internet bağlantısını kontrol et).", ex);
        }
    }

    private async Task<(int status, string json)> SendAsync(string url)
    {
        await Gate.WaitAsync().ConfigureAwait(false);
        try
        {
            for (var attempt = 1; ; attempt++)
            {
                var wait = _lastRequest + MinInterval - DateTime.UtcNow;
                if (wait > TimeSpan.Zero) await Task.Delay(wait).ConfigureAwait(false);

                using var req = new HttpRequestMessage(HttpMethod.Get, url);
                req.Headers.TryAddWithoutValidation("authorization", "apikey " + Key);
                req.Headers.TryAddWithoutValidation("User-Agent", "BiletRota/1.0 (desktop travel planner)");
                try
                {
                    using var resp = await Http.SendAsync(req).ConfigureAwait(false);
                    var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    // Aylık kota değil de saniye sınırıysa bir kez daha denenir
                    if ((int)resp.StatusCode == 429 && attempt == 1 && body.Contains("second", StringComparison.OrdinalIgnoreCase)) continue;
                    return ((int)resp.StatusCode, body);
                }
                finally { _lastRequest = DateTime.UtcNow; }
            }
        }
        finally { Gate.Release(); }
    }

    /// <summary>CollectAPI yanıtını sefer listesine çevirir. Okunamayan satırlar atlanır.</summary>
    public static List<BusFare> Parse(int status, string json)
    {
        switch (status)
        {
            case 401 or 403: throw new BusProviderException("CollectAPI anahtarı geçersiz ya da Seyahat API'ye abone olunmamış.");
            case 429: throw new BusProviderException("CollectAPI istek hakkı doldu.");
            case < 200 or >= 300: throw new BusProviderException($"CollectAPI isteği başarısız (HTTP {status}).");
        }

        var fares = new List<BusFare>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("result", out var list) ||
                list.ValueKind != JsonValueKind.Array) throw new BusProviderException("CollectAPI bu güzergâh için sefer döndürmedi.");
            foreach (var row in list.EnumerateArray())
            {
                var price = Str(row, "price").Replace("TL", "").Replace("₺", "").Trim();
                if (Str(row, "name") is not { Length: > 0 } company ||
                    !TimeSpan.TryParseExact(Str(row, "starttime"), @"hh\:mm", CultureInfo.InvariantCulture, out var depart) ||
                    !TimeSpan.TryParseExact(Str(row, "arrivetime"), @"hh\:mm", CultureInfo.InvariantCulture, out var arrive) ||
                    !decimal.TryParse(price, NumberStyles.Number, Turkish, out var amount) || amount <= 0) continue;
                var fare = new BusFare(company, depart, arrive, Math.Round(amount));
                if (!fares.Contains(fare)) fares.Add(fare);
            }
        }
        catch (JsonException ex) { throw new BusProviderException("CollectAPI yanıtı okunamadı.", ex); }
        return fares.OrderBy(f => f.Depart).ToList();
    }

    /// <summary>Şehir adını servisin beklediği biçime çevirir: Türkçe harfsiz, küçük harf. Bölgeler il adıyla aranır.</summary>
    public static string Slug(City city)
    {
        var name = city.Name switch { "Kapadokya" => "Nevşehir", "Pamukkale" => "Denizli", _ => city.Name };
        var sb = new StringBuilder();
        foreach (var c in name.ToLower(Turkish))
            sb.Append(c switch { 'ı' => 'i', 'ş' => 's', 'ğ' => 'g', 'ü' => 'u', 'ö' => 'o', 'ç' => 'c', _ => c });
        return sb.ToString();
    }

    private static string Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}
