using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using GeziRota.Models;

namespace GeziRota.Services;

/// <summary>
/// Gezi günlerinin hava durumu (Open-Meteo, anahtarsız). Bugünden sonraki 16 gün için tahmin kullanılır;
/// daha ilerisi için tahmin yapılamadığından son 5 yılın aynı günlerinin ortalaması verilir.
/// </summary>
public sealed class WeatherService : IWeatherService
{
    private const int ForecastDays = 16, Years = 5, Window = 2;
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private readonly ConcurrentDictionary<string, List<WeatherDay>> _cache = new();

    public async Task<List<WeatherDay>> GetAsync(City city, DateTime start, DateTime end, CancellationToken ct = default)
    {
        start = start.Date;
        end = end.Date;
        // Tahmin gün içinde değiştiği için önbellek anahtarında bugünün tarihi de var
        var key = $"{city.Id}|{start:yyyyMMdd}|{end:yyyyMMdd}|{DateTime.Today:yyyyMMdd}";
        if (_cache.TryGetValue(key, out var cached)) return cached;

        var days = await ForecastAsync(city, start, end, ct);
        var missing = Enumerable.Range(0, (end - start).Days + 1).Select(i => start.AddDays(i))
            .Where(d => days.All(x => x.Date != d)).ToList();
        if (missing.Count > 0) days.AddRange(await AveragesAsync(city, missing, ct));

        days = days.OrderBy(d => d.Date).ToList();
        _cache[key] = days;
        return days;
    }

    private static async Task<List<WeatherDay>> ForecastAsync(City city, DateTime start, DateTime end, CancellationToken ct)
    {
        var from = start < DateTime.Today ? DateTime.Today : start;
        var last = DateTime.Today.AddDays(ForecastDays - 1);
        var to = end < last ? end : last;
        if (from > to) return [];

        using var doc = await GetJsonAsync("https://api.open-meteo.com/v1/forecast", city,
            "weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max", from, to, ct);
        var daily = doc.RootElement.GetProperty("daily");
        var list = new List<WeatherDay>();
        for (var i = 0; i < daily.GetProperty("time").GetArrayLength(); i++)
            if (Value(daily, "temperature_2m_max", i) is { } max && Value(daily, "temperature_2m_min", i) is { } min)
                list.Add(new WeatherDay(DateOf(daily, i), max, min, (int)(Value(daily, "precipitation_probability_max", i) ?? 0),
                    (int?)Value(daily, "weather_code", i)));
        return list;
    }

    /// <summary>Her gün için son yılların aynı tarihi ve iki gün öncesi/sonrası birlikte ortalanır.</summary>
    private static async Task<List<WeatherDay>> AveragesAsync(City city, List<DateTime> days, CancellationToken ct)
    {
        // Arşiv birkaç gün geriden geldiği için yalnızca tümüyle geçmişte kalan yıllar alınır
        var firstYear = 1;
        while (days[^1].AddYears(-firstYear).AddDays(Window) > DateTime.Today.AddDays(-7)) firstYear++;

        var perYear = await Task.WhenAll(Enumerable.Range(firstYear, Years).Select(async y =>
        {
            using var doc = await GetJsonAsync("https://archive-api.open-meteo.com/v1/archive", city,
                "temperature_2m_max,temperature_2m_min,precipitation_sum",
                days[0].AddYears(-y).AddDays(-Window), days[^1].AddYears(-y).AddDays(Window), ct);
            var daily = doc.RootElement.GetProperty("daily");
            var samples = new List<(DateTime date, double max, double min, double rain)>();
            for (var i = 0; i < daily.GetProperty("time").GetArrayLength(); i++)
                if (Value(daily, "temperature_2m_max", i) is { } max && Value(daily, "temperature_2m_min", i) is { } min)
                    samples.Add((DateOf(daily, i).AddYears(y), max, min, Value(daily, "precipitation_sum", i) ?? 0));
            return samples;
        }));

        var all = perYear.SelectMany(x => x).ToList();
        var result = new List<WeatherDay>();
        foreach (var day in days)
        {
            var near = all.Where(s => Math.Abs((s.date - day).TotalDays) <= Window).ToList();
            if (near.Count == 0) continue;
            result.Add(new WeatherDay(day, near.Average(s => s.max), near.Average(s => s.min),
                (int)Math.Round(100.0 * near.Count(s => s.rain >= 1) / near.Count), null));
        }
        return result;
    }

    private static async Task<JsonDocument> GetJsonAsync(string url, City city, string fields, DateTime from, DateTime to, CancellationToken ct)
    {
        var query = FormattableString.Invariant(
            $"{url}?latitude={city.Lat}&longitude={city.Lon}&daily={fields}&timezone=auto&start_date={from:yyyy-MM-dd}&end_date={to:yyyy-MM-dd}");
        using var response = await Http.GetAsync(query, ct);
        response.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
    }

    private static DateTime DateOf(JsonElement daily, int i) =>
        DateTime.ParseExact(daily.GetProperty("time")[i].GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static double? Value(JsonElement daily, string field, int i)
    {
        var v = daily.GetProperty(field)[i];
        return v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
    }
}
