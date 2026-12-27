using GeziRota.Models;
using GeziRota.Services;
using Microsoft.AspNetCore.Mvc;

namespace GeziRota.Web.Pages;

public class SeferlerimModel(WebSession session) : WebPage(session)
{
    public List<(string title, List<Booking> list)> Groups { get; private set; } = [];

    public IActionResult OnGet()
    {
        if (Session.User == null) return ToLogin();
        var all = AppServices.Bookings.GetByUser(Session.User.Id);
        Groups = new List<(string, List<Booking>)>
        {
            ("Yaklaşan", all.Where(b => b.IsUpcoming).OrderBy(b => b.StartDate).ToList()),
            ("Geçmiş", all.Where(b => !b.IsUpcoming && !b.IsCancelled).ToList()),
            ("İptal edilen", all.Where(b => b.IsCancelled).ToList())
        }.Where(g => g.Item2.Count > 0).ToList();
        return Page();
    }

    public IActionResult OnPostIptal(int id)
    {
        if (Session.User == null) return ToLogin();
        var booking = AppServices.Bookings.GetByUser(Session.User.Id).FirstOrDefault(b => b.Id == id);
        if (booking is { IsUpcoming: true })
        {
            AppServices.Bookings.Cancel(Session.User.Id, id);
            Say($"{booking.Pnr} kodlu rezervasyon iptal edildi.");
        }
        else Say("Bu rezervasyon iptal edilemiyor.");
        return Redirect("/seferlerim");
    }
}
