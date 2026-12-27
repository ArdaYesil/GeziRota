using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.Web.Pages;

public class IndexModel(WebSession session) : WebPage(session)
{
    public TripQuery Search { get; private set; } = new();
    public List<Trip> Board { get; private set; } = [];
    public List<City> Featured { get; private set; } = [];
    public string SeasonTitle { get; private set; } = "";

    public void OnGet()
    {
        Search.Normalize();
        // Yeni sefer hazırlatmaz; aranmış güzergâhların kayıtlı seferlerini okur
        Board = new[] { Clock.Today, Clock.Today.AddDays(1) }.SelectMany(d => Session.Trips.AdminSearch(null, null, d, null))
            .Where(t => !t.IsCancelled && t.DepartTime > Clock.Now && t.FreeSeats > 0)
            .DistinctBy(t => (t.FromCityId, t.ToCityId, t.Type)).Take(6).ToList();

        var (season, title) = Clock.Today.Month switch
        {
            12 or 1 or 2 => ("Kış", "Kışın gidilecek yerler"), 3 or 4 or 5 => ("İlkbahar", "İlkbaharda gidilecek yerler"),
            6 or 7 or 8 => ("Yaz", "Yazın gidilecek yerler"), _ => ("Sonbahar", "Sonbaharda gidilecek yerler")
        };
        SeasonTitle = title;
        Featured = AppServices.Cities.All.OrderByDescending(c => c.BestSeason.Contains(season)).ThenByDescending(c => c.IsDomestic).Take(8).ToList();
    }
}
