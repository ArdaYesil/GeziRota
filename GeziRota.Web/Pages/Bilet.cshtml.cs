using GeziRota.Models;
using GeziRota.Services;
using Microsoft.AspNetCore.Mvc;

namespace GeziRota.Web.Pages;

public class BiletModel(WebSession session) : WebPage(session)
{
    [BindProperty(SupportsGet = true)] public TripQuery Search { get; set; } = new();
    public bool Searched { get; private set; }
    public string? Notice { get; private set; }
    public List<Trip> Outbound { get; private set; } = [];
    public List<Trip> Inbound { get; private set; } = [];

    public IEnumerable<(string name, string title, DateTime day, List<Trip> trips)> Legs
    {
        get
        {
            string Name(int id) => AppServices.Cities.GetById(id)!.Name;
            yield return ("gidis", $"{Name(Search.From)} → {Name(Search.To)}", Search.Date, Outbound);
            if (Search.RoundTrip) yield return ("donus", $"{Name(Search.To)} → {Name(Search.From)}", Search.Return, Inbound);
        }
    }

    public void OnGet()
    {
        Searched = Request.Query.ContainsKey("nereye");
        Search.Normalize();
        if (!Searched) return;
        if (Search.From == Search.To) { Error = "Nereden ve nereye için farklı iki şehir seç."; return; }
        if (Search.RoundTrip && Search.Return < Search.Date) { Error = "Dönüş tarihi gidişten önce olamaz."; return; }

        Outbound = Find(Search.From, Search.To, Search.Date);
        if (Search.RoundTrip) Inbound = Find(Search.To, Search.From, Search.Return);
    }

    private List<Trip> Find(int from, int to, DateTime day)
    {
        var trips = Session.Trips.Search(from, to, day, Search.Type);
        Notice ??= Session.Trips.LastNotice;
        return Search.Sort switch
        {
            "fiyat" => trips.OrderBy(t => t.Price).ToList(),
            "sure" => trips.OrderBy(t => t.ArriveTime - t.DepartTime).ToList(),
            _ => trips
        };
    }
}
