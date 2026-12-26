using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using GeziRota.Models;

namespace GeziRota.Services;

/// <summary>
/// Gezi günlerinin günlük ve saatlik hava tahmini (Open-Meteo, anahtarsız).
/// Tahmin en fazla 16 gün için yapılabilir; daha ileri günler "bilinmiyor" olarak döner.
/// </summary>
public sealed class WeatherService : IWeatherService
{
    private const int ForecastDays = 16;
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private readonly ConcurrentDictionary<string, List<WeatherDay>> _cache = new();

    public async Task<List<WeatherDay>> GetAsync(City city, DateTime start, DateTime end, CancellationToken ct = default)
    {
        start = start.Date;
        end = end.Date;
        // Tahmin gün içinde değiştiği için önbellek anahtarında bugünün tarihi de var
        var key = $"{city.Id}|{start:yyyyMMdd}|{end:yyyyMMdd}|{DateTime.Today:yyyyMMdd}";
        if (_cache.TryGetValue(key, out var cached)) return cached;

        var known = (await ForecastAsync(city, start, end, ct)).ToDictionary(d => d.Date);
        return _cache[key] = Enumerable.Range(0, (end - start).Days + 1).Select(i => start.AddDays(i))
            .Select(d => known.GetValueOrDefault(d) ?? WeatherDay.Unknown(d)).ToList();
    }

    private static async Task<List<WeatherDay>> ForecastAsync(City city, DateTime start, DateTime end, CancellationToken ct)
    {
        // Servisin günleri UTC'ye göre sayılır
        var last = DateTime.UtcNow.Date.AddDays(ForecastDays - 1);
        var from = start < DateTime.Today ? DateTime.Today : start;
        var to = end < last ? end : last;
        if (from > to) return [];

        var url = FormattableString.Invariant(
            $"https://api.open-meteo.com/v1/forecast?latitude={city.Lat}&longitude={city.Lon}") +
            "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max" +
            "&hourly=weather_code,temperature_2m,precipitation_probability&timezone=auto" +
            FormattableString.Invariant($"&start_date={from:yyyy-MM-dd}&end_date={to:yyyy-MM-dd}");
        using var response = await Http.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));

        var hours = ReadHours(doc.RootElement.GetProperty("hourly"));
        var daily = doc.RootElement.GetProperty("daily");
        var list = new List<WeatherDay>();
        for (var i = 0; i < daily.GetProperty("time").GetArrayLength(); i++)
            if (Value(daily, "temperature_2m_max", i) is { } max && Value(daily, "temperature_2m_min", i) is { } min &&
                Value(daily, "weather_code", i) is { } code)
            {
                var date = TimeOf(daily, i, "yyyy-MM-dd");
                list.Add(new WeatherDay(date, max, min, (int)(Value(daily, "precipitation_probability_max", i) ?? 0),
                    (int)code, hours[date].ToList()));
            }
        return list;
    }

    private static ILookup<DateTime, WeatherHour> ReadHours(JsonElement hourly)
    {
        var list = new List<WeatherHour>();
        for (var i = 0; i < hourly.GetProperty("time").GetArrayLength(); i++)
            if (Value(hourly, "temperature_2m", i) is { } temp && Value(hourly, "weather_code", i) is { } code)
                list.Add(new WeatherHour(TimeOf(hourly, i, "yyyy-MM-dd'T'HH:mm"), temp,
                    (int)(Value(hourly, "precipitation_probability", i) ?? 0), (int)code));
        return list.ToLookup(h => h.Time.Date);
    }

    private static DateTime TimeOf(JsonElement block, int i, string format) =>
        DateTime.ParseExact(block.GetProperty("time")[i].GetString()!, format, CultureInfo.InvariantCulture);

    private static double? Value(JsonElement block, string field, int i)
    {
        var v = block.GetProperty(field)[i];
        return v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
    }
}
