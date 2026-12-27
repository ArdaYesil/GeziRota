using GeziRota.Models;
using GeziRota.Services;
using Microsoft.AspNetCore.Mvc;

namespace GeziRota.Web.Pages;

public class OnayModel(WebSession session) : WebPage(session)
{
    public string Code { get; private set; } = "";
    public List<Booking> Bookings { get; private set; } = [];

    public IActionResult OnGet(string? kod)
    {
        if (Session.User == null) return ToLogin();
        Code = kod ?? "";
        // Yalnızca kendi rezervasyonları
        Bookings = AppServices.Bookings.GetByUser(Session.User.Id).Where(b => Code.Length > 0 && (b.PackageCode == Code || b.Pnr == Code)).OrderBy(b => b.StartDate).ToList();
        return Bookings.Count == 0 ? Redirect("/seferlerim") : Page();
    }
}
