using GeziRota.Models;
using GeziRota.Services;
using Microsoft.AspNetCore.Mvc;

namespace GeziRota.Web.Pages;

/// <summary>Bilet arama kutusundaki değerler.</summary>
public class TripQuery
{
    [FromQuery(Name = "tur")] public string Type { get; set; } = "Uçak";
    [FromQuery(Name = "nereden")] public int From { get; set; }
    [FromQuery(Name = "nereye")] public int To { get; set; }
    [FromQuery(Name = "tarih")] public DateTime Date { get; set; }
    [FromQuery(Name = "donus")] public DateTime Return { get; set; }
    [FromQuery(Name = "yon")] public string? Way { get; set; }
    [FromQuery(Name = "kisi")] public int People { get; set; } = 1;
    [FromQuery(Name = "sirala")] public string Sort { get; set; } = "saat";

    public bool RoundTrip => Way == "gd";

    /// <summary>Eksik ya da sınır dışı değerleri kullanılabilir hâle getirir.</summary>
    public void Normalize()
    {
        var cities = AppServices.Cities;
        if (!Ui.Modes.Contains(Type)) Type = "Uçak";
        if (cities.GetById(From) == null) From = cities.All.First(c => c.Name == "İstanbul").Id;
        if (cities.GetById(To) == null) To = cities.All.First(c => c.Name == (From == cities.All.First(x => x.Name == "Antalya").Id ? "İstanbul" : "Antalya")).Id;
        Date = Dates.Clamp(Date == default ? null : Date, Clock.Today.AddDays(7));
        Return = Dates.Clamp(Return == default ? null : Return, Date.AddDays(3));
        People = Math.Clamp(People, TripRequest.MinPeople, TripRequest.MaxPeople);
    }

    public string Link(string? type = null, DateTime? date = null, string? sort = null)
    {
        var d = date ?? Date;
        return $"/bilet?tur={Uri.EscapeDataString(type ?? Type)}&nereden={From}&nereye={To}&tarih={Ui.Iso(d)}&donus={Ui.Iso(Return < d ? d : Return)}{(RoundTrip ? "&yon=gd" : "")}&kisi={People}&sirala={sort ?? Sort}";
    }
}
