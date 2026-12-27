using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using GeziRota.Models;

namespace GeziRota.Services;

/// <summary>
/// Gerçek uçuş fiyat ve saatlerini Ignav API'sinden getirir (tek yön arama).
/// Anahtar yalnızca bu bilgisayardaki ayar dosyasında tutulur (repoya yüklenmez).
/// Belge: https://www.ignav.com/docs/one-way
/// </summary>
public sealed class IgnavFlightProvider(Func<string> apiKey) : IFlightProvider
{
    private const string Endpoint = "https://ignav.com/api/fares/one-way";
    private const int MaxFlights = 8;
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(25) };

    /// <summary>
    /// Şehirlerin IATA kodları. Birden çok havalimanı olan şehirlerde şehir (metro) kodu kullanılır:
    /// IST = İstanbul + Sabiha Gökçen, ROM = Fiumicino + Ciampino, PAR = CDG + Orly, LON = Londra havalimanları.
    /// COV = Çukurova (Adana ve Mersin), OGU = Ordu-Giresun. Listede olmayan şehirlerin tarifeli uçuşu olan havalimanı yoktur.
    /// </summary>
    private static readonly Dictionary<string, string> Airports = new()
    {
        ["İstanbul"] = "IST", ["Ankara"] = "ESB", ["İzmir"] = "ADB", ["Antalya"] = "AYT",
        ["Bodrum"] = "BJV", ["Fethiye"] = "DLM", ["Kapadokya"] = "NAV", ["Pamukkale"] = "DNZ",
        ["Trabzon"] = "TZX", ["Rize"] = "RZV", ["Mardin"] = "MQM", ["Gaziantep"] = "GZT",
        ["Şanlıurfa"] = "GNY", ["Erzurum"] = "ERZ", ["Bursa"] = "YEI", ["Eskişehir"] = "AOE",
        ["Konya"] = "KYA", ["Çanakkale"] = "CKZ", ["Van"] = "VAN", ["Kars"] = "KSY",
        ["Adana"] = "COV", ["Mersin"] = "COV", ["Adıyaman"] = "ADF", ["Ağrı"] = "AJI", ["Amasya"] = "MZH",
        ["Balıkesir"] = "EDO", ["Batman"] = "BAL", ["Bingöl"] = "BGG", ["Denizli"] = "DNZ", ["Diyarbakır"] = "DIY",
        ["Elazığ"] = "EZS", ["Erzincan"] = "ERC", ["Giresun"] = "OGU", ["Ordu"] = "OGU", ["Hakkari"] = "YKO",
        ["Hatay"] = "HTY", ["Iğdır"] = "IGD", ["Isparta"] = "ISE", ["Kahramanmaraş"] = "KCM", ["Kastamonu"] = "KFS",
        ["Kayseri"] = "ASR", ["Kütahya"] = "KZR", ["Malatya"] = "MLX", ["Muğla"] = "DLM", ["Muş"] = "MSR",
        ["Nevşehir"] = "NAV", ["Samsun"] = "SZF", ["Siirt"] = "SXZ", ["Sinop"] = "NOP", ["Sivas"] = "VAS",
        ["Şırnak"] = "NKT", ["Tokat"] = "TJK",
        ["Roma"] = "ROM", ["Paris"] = "PAR", ["Barselona"] = "BCN", ["Amsterdam"] = "AMS",
        ["Prag"] = "PRG", ["Viyana"] = "VIE", ["Atina"] = "ATH", ["Saraybosna"] = "SJJ",
        ["Tiflis"] = "TBS", ["Bakü"] = "GYD", ["Dubai"] = "DXB", ["Londra"] = "LON"
    };

    public string Name => "Ignav";
    public bool IsConfigured => !string.IsNullOrWhiteSpace(apiKey());
    public bool Supports(City city) => Airports.ContainsKey(city.Name);

    public List<Trip> Search(City from, City to, DateTime day)
    {
        if (!IsConfigured) throw new FlightProviderException("Ignav anahtarı girilmemiş.");
        if (!Supports(from) || !Supports(to)) throw new FlightProviderException($"{from.Name} ya da {to.Name} için havalimanı kodu yok.");

        // Belgedeki alanlar dışında alan gönderilmez (fazla alan istek hatası verir)
        var body = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["origin"] = Airports[from.Name],
            ["destination"] = Airports[to.Name],
            ["departure_date"] = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["adults"] = 1,
            ["market"] = "TR"     // Türkiye pazarı: fiyatlar TL
        });

        string json;
        int status;
        try
        {
            // Arayüz iş parçacığını kilitlememek için istek ayrı bir görevde yapılır
            (status, json) = Task.Run(async () =>
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, Endpoint)
                {
                    Content = new StringContent(body, Encoding.UTF8, "application/json")
                };
                req.Headers.Add("X-Api-Key", apiKey().Trim());
                using var resp = await Http.SendAsync(req).ConfigureAwait(false);
                return ((int)resp.StatusCode, await resp.Content.ReadAsStringAsync().ConfigureAwait(false));
            }).GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new FlightProviderException("Ignav'a ulaşılamadı (internet bağlantısını kontrol et).", ex);
        }

        return Parse(status, json, from, to);
    }

    /// <summary>Ignav yanıtını <see cref="Trip"/> listesine çevirir (test edilebilsin diye ayrı).</summary>
    public static List<Trip> Parse(int status, string json, City from, City to)
    {
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json); }
        catch (JsonException ex) { throw new FlightProviderException($"Ignav yanıtı okunamadı (HTTP {status}).", ex); }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("error", out var err))
                throw new FlightProviderException(ErrorText(err));
            if (status is < 200 or >= 300)
                throw new FlightProviderException($"Ignav isteği başarısız (HTTP {status}).");

            var trips = new List<Trip>();
            if (root.TryGetProperty("itineraries", out var list) && list.ValueKind == JsonValueKind.Array)
                foreach (var it in list.EnumerateArray())
                {
                    var trip = ToTrip(it, from, to);
                    if (trip != null && !trips.Any(t => t.Code == trip.Code && t.DepartTime == trip.DepartTime))
                        trips.Add(trip);
                }
            // En ucuz birkaç uçuş, kalkış saatine göre sıralı
            return trips.OrderBy(t => t.Price).Take(MaxFlights).OrderBy(t => t.DepartTime).ToList();
        }
    }

    /// <summary>Hata kodlarını kullanıcının anlayacağı Türkçe açıklamaya çevirir.</summary>
    private static string ErrorText(JsonElement err)
    {
        var code = Str(err, "code");
        var msg = Str(err, "message");
        return code switch
        {
            "invalid_api_key" or "api_key_required" => "Ignav anahtarı geçersiz.",
            "email_not_verified" => "Ignav hesabının e-postası doğrulanmamış.",
            "billing_required" or "billing_blocked" => "Ignav ücretsiz istek hakkı bitti.",
            "monthly_spend_limit_reached" => "Ignav aylık harcama sınırına ulaşıldı.",
            "server_busy" or "unable_to_complete_request" => "Ignav şu an yanıt veremiyor, daha sonra tekrar dene.",
            "unsupported_search" => "Bu tarih Ignav'da aranamıyor.",
            _ => "Ignav hatası: " + (msg != "" ? msg : code)
        };
    }

    private static Trip? ToTrip(JsonElement it, City from, City to)
    {
        if (!it.TryGetProperty("price", out var price) || !price.TryGetProperty("amount", out var amountEl) ||
            !amountEl.TryGetDecimal(out var amount)) return null;
        // Fiyat Türk lirası değilse karışıklık olmasın diye bu uçuş alınmaz
        if (Str(price, "currency") is var cur && cur != "" && cur != "TRY") return null;

        if (!it.TryGetProperty("outbound", out var outbound) || !outbound.TryGetProperty("segments", out var segs) ||
            segs.ValueKind != JsonValueKind.Array || segs.GetArrayLength() == 0) return null;

        var first = segs[0];
        var last = segs[segs.GetArrayLength() - 1];
        if (!TryLocal(first, "departure_time_local", out var dep) || !TryLocal(last, "arrival_time_local", out var arr)) return null;

        var carrierCode = Str(first, "marketing_carrier_code");
        var airline = Str(outbound, "carrier") is { Length: > 0 } c ? c
                    : Str(first, "operating_carrier_name") is { Length: > 0 } o ? o : carrierCode;
        var stops = segs.GetArrayLength() - 1;
        return new Trip
        {
            Type = "Uçak",
            Company = stops == 0 ? airline : $"{airline} ({stops} aktarmalı)",
            Code = carrierCode + Str(first, "flight_number"),
            FromCityId = from.Id, ToCityId = to.Id, FromCity = from.Name, ToCity = to.Name,
            DepartTime = dep, ArriveTime = arr,
            Price = Math.Round(amount),
            TotalSeats = 180,
            Source = "Ignav"
        };
    }

    private static bool TryLocal(JsonElement seg, string name, out DateTime time)
    {
        time = default;
        var s = Str(seg, name);
        return s != "" && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out time);
    }

    private static string Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}
