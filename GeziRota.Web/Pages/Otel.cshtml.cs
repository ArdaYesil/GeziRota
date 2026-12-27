using GeziRota.Models;
using GeziRota.Services;
using Microsoft.AspNetCore.Mvc;

namespace GeziRota.Web.Pages;

public class OtelModel(WebSession session) : WebPage(session)
{
    [FromQuery(Name = "sehir")] public int CityId { get; set; }
    [FromQuery(Name = "giris")] public DateTime CheckIn { get; set; }
    [FromQuery(Name = "cikis")] public DateTime CheckOut { get; set; }
    [FromQuery(Name = "kisi")] public int People { get; set; } = 2;
    [FromQuery(Name = "yildiz")] public int Stars { get; set; }
    [FromQuery(Name = "sirala")] public string Sort { get; set; } = "puan";

    public City City { get; private set; } = null!;
    public int Nights => (CheckOut - CheckIn).Days;
    public List<Hotel> Hotels { get; private set; } = [];

    public void OnGet()
    {
        City = AppServices.Cities.GetById(CityId) ?? AppServices.Cities.All.First(c => c.Name == "Antalya");
        CityId = City.Id;
        People = Math.Clamp(People, TripRequest.MinPeople, TripRequest.MaxPeople);
        if (CheckIn == default) CheckIn = Clock.Today.AddDays(7);
        if (CheckOut == default) CheckOut = CheckIn.AddDays(3);
        Error = Dates.StayError(CheckIn, CheckOut);
        if (Error != null) return;
        var hotels = AppServices.Hotels.Search(CityId, CheckIn, CheckOut, People).Where(h => h.Stars >= Stars);
        Hotels = (Sort == "fiyat" ? hotels.OrderBy(h => h.TotalPrice) : hotels.OrderByDescending(h => h.Score)).ToList();
    }
}
