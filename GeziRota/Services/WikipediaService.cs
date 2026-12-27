using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using GeziRota.Models;

namespace GeziRota.Services;

/// <summary>Türkçe Vikipedi'den kısa tanıtım yazısı ve fotoğraf (anahtarsız). Metinler CC BY-SA 4.0 lisanslıdır.</summary>
public sealed class WikipediaService : IWikipediaService
{
    private static readonly HttpClient Http = CreateClient();
    private readonly ConcurrentDictionary<string, WikiInfo?> _cache = new();

    /// <summary>Adı başka anlamlara da gelen şehirlerin Vikipedi sayfa başlıkları.</summary>
    private static readonly Dictionary<string, string> CityTitles = new()
    {
        ["Bodrum"] = "Bodrum, Muğla", ["Kaş"] = "Kaş, Antalya", ["Ordu"] = "Ordu (il)", ["Tokat"] = "Tokat (il)"
    };

    private static HttpClient CreateClient()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("BiletRota/1.0 (desktop travel planner)");
        return http;
    }

    public Task<WikiInfo?> GetCityAsync(City city, CancellationToken ct = default) =>
        GetAsync(CityTitles.GetValueOrDefault(city.Name, city.Name), ct);

    public async Task<WikiInfo?> GetAsync(string title, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(title)) return null;
        if (_cache.TryGetValue(title, out var cached)) return cached;

        using var response = await Http.GetAsync(
            "https://tr.wikipedia.org/api/rest_v1/page/summary/" + Uri.EscapeDataString(title.Replace(' ', '_')), ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return _cache[title] = null;
        response.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var root = doc.RootElement;
        if (root.GetProperty("type").GetString() != "standard") return _cache[title] = null;   // anlam ayrımı sayfası

        byte[]? image = null;
        if (root.TryGetProperty("thumbnail", out var thumb) &&
            Uri.TryCreate(thumb.GetProperty("source").GetString(), UriKind.Absolute, out var uri) &&
            uri.Scheme == Uri.UriSchemeHttps && uri.Host.EndsWith(".wikimedia.org"))
        {
            // Fotoğraf gelmezse yazı yine gösterilsin
            try { image = await Http.GetByteArrayAsync(uri, ct); }
            catch (HttpRequestException) { }
        }
        return _cache[title] = new WikiInfo(
            root.GetProperty("title").GetString() ?? title,
            root.GetProperty("extract").GetString() ?? "",
            root.GetProperty("content_urls").GetProperty("desktop").GetProperty("page").GetString() ?? "",
            image);
    }
}
