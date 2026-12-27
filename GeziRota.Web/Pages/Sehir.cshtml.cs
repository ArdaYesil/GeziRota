using GeziRota.Models;
using GeziRota.Services;
using Microsoft.AspNetCore.Mvc;

namespace GeziRota.Web.Pages;

public class SehirModel(WebSession session) : WebPage(session)
{
    public City City { get; private set; } = null!;
    public List<Place> Places { get; private set; } = [];
    public List<Trip> Departures { get; private set; } = [];

    public IActionResult OnGet(int id)
    {
        if (AppServices.Cities.GetById(id) is not { } city) return NotFound();
        City = city;
        Places = AppServices.Places.GetByCity(id);
        Departures = Session.Trips.AdminSearch(id, null, null, null).Where(t => !t.IsCancelled && t.DepartTime > Clock.Now && t.FreeSeats > 0).Take(6).ToList();
        return Page();
    }

    /// <summary>Şehrin Vikipedi fotoğrafı; alınamazsa boş görsel yerine 404 (sayfada renkli zemin görünür).</summary>
    public async Task<IActionResult> OnGetFotoAsync(int id, CancellationToken ct)
    {
        try
        {
            if (AppServices.Cities.GetById(id) is { } city && await AppServices.Wikipedia.GetCityAsync(city, ct) is { Image: { } image })
            {
                Response.Headers.CacheControl = "public, max-age=86400";
                return File(image, ImageType(image));
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { }
        return NotFound();
    }

    public async Task<IActionResult> OnGetHavaAsync(int id, DateTime? bas, DateTime? son, CancellationToken ct)
    {
        if (AppServices.Cities.GetById(id) is not { } city) return NotFound();
        var start = Dates.Clamp(bas, Clock.Today);
        var end = Dates.Clamp(son, start.AddDays(6));
        if (end < start || (end - start).Days > TripRequest.MaxDays) end = start.AddDays(6);
        try { return Partial("_Weather", await AppServices.Weather.GetAsync(city, start, end, ct)); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { return Partial("_Weather", new List<WeatherDay>()); }
    }

    public async Task<IActionResult> OnGetYerAsync(int id, int yer, CancellationToken ct)
    {
        if (AppServices.Places.GetByCity(id).FirstOrDefault(p => p.Id == yer) is not { } place) return NotFound();
        WikiInfo? info = null;
        try { info = await AppServices.Wikipedia.GetAsync(place.Wiki, ct); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { }
        return Partial("_Place", (place, info));
    }

    public static string ImageType(byte[] b) => b is [0x89, 0x50, ..] ? "image/png" : b is [0x47, 0x49, ..] ? "image/gif" : b is [0x52, 0x49, ..] ? "image/webp" : "image/jpeg";
}
