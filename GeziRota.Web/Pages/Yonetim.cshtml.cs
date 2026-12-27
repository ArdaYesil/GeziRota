using GeziRota.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace GeziRota.Web.Pages;

/// <summary>Admin paneli. Admin olmayana sayfa hiç yokmuş gibi görünür; ayrıca her işlem AdminService içinde de denetlenir.</summary>
[ResponseCache(NoStore = true)]
public class YonetimModel(WebSession session) : WebPage(session)
{
    public const int Limit = 200;

    [FromQuery(Name = "sekme")] public string Tab { get; set; } = "seferler";
    [FromQuery(Name = "nereden")] public int? From { get; set; }
    [FromQuery(Name = "nereye")] public int? To { get; set; }
    [FromQuery(Name = "tarih")] public DateTime? Day { get; set; }
    [FromQuery(Name = "tur")] public string? Type { get; set; }
    [FromQuery(Name = "ara")] public string? Query { get; set; }

    public AdminStats Stats { get; private set; } = null!;
    public List<Trip> Trips { get; private set; } = [];
    public List<Booking> Bookings { get; private set; } = [];
    public List<User> Users { get; private set; } = [];
    public int Count { get; private set; }
    public (string name, string password)? TempPassword { get; private set; }
    public string Self => Here;

    public override void OnPageHandlerExecuting(PageHandlerExecutingContext context)
    {
        if (!Session.Admin.IsAdmin || !HttpContext.AllowsAdmin()) context.Result = NotFound();
    }

    public void OnGet() => Load();

    private void Load()
    {
        var admin = Session.Admin;
        Stats = admin.GetStats();
        bool Match(params string[] texts) => string.IsNullOrWhiteSpace(Query) || texts.Any(t => t.Contains(Query.Trim(), StringComparison.CurrentCultureIgnoreCase));
        if (Tab == "rezervasyonlar")
        {
            var all = admin.GetAllBookings().Where(b => Match(b.UserName, b.UserEmail, b.Pnr, b.PackageCode)).ToList();
            (Count, Bookings) = (all.Count, all.Take(Limit).ToList());
        }
        else if (Tab == "kullanicilar")
        {
            var all = admin.GetUsers().Where(u => Match(u.FullName, u.Email)).ToList();
            (Count, Users) = (all.Count, all.Take(Limit).ToList());
        }
        else
        {
            Tab = "seferler";
            var all = admin.SearchTrips(From, To, Day, Type);
            (Count, Trips) = (all.Count, all.Take(Limit).ToList());
        }
    }

    private IActionResult Run(string? donus, Func<string> action)
    {
        try { Say(action()); return Redirect(Url.IsLocalUrl(donus) ? donus : "/yonetim"); }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            Error = ex.Message.Split(" (Parameter")[0];
            Load();
            return Page();
        }
    }

    public IActionResult OnPostFiyat(int id, decimal price, string? donus) =>
        Run(donus, () => { Session.Admin.UpdatePrice(id, price); return $"Fiyat {Ui.Money(Math.Round(price))} oldu. Alınmış biletlerin tutarı değişmedi."; });

    public async Task<IActionResult> OnPostSeferIptalAsync(int id, string? donus)
    {
        List<Booking> tickets = [];
        var result = Run(donus, () => { tickets = Session.Admin.CancelTrip(id); return ""; });
        if (Error != null) return result;
        var n = await Session.Admin.NotifyCancelledAsync(tickets);
        Say($"Sefer iptal edildi. {tickets.Count} bilet de iptal oldu."
            + (n.Sent > 0 ? $" {n.Sent} yolcuya e-postayla haber verildi." : "") + (n.Failed > 0 ? $" {n.Failed} yolcuya e-posta gönderilemedi." : "")
            + (n.Skipped > 0 ? $" {n.Skipped} yolcuya e-posta gönderilmedi (adresi doğrulanmamış ya da örnek hesap)." : ""));
        return result;
    }

    public IActionResult OnPostRezervasyonIptal(int id, string? donus) =>
        Run(donus, () => { Session.Admin.CancelBooking(id); return "Rezervasyon iptal edildi."; });

    public IActionResult OnPostYetki(int id, bool admin, string? donus) =>
        Run(donus, () => { Session.Admin.SetAdmin(id, admin); return admin ? "Admin yetkisi verildi." : "Admin yetkisi kaldırıldı."; });

    /// <summary>Şifre yönlendirmeyle taşınmaz, yalnızca bu yanıtta bir kez gösterilir.</summary>
    public IActionResult OnPostGeciciSifre(int id)
    {
        Tab = "kullanicilar";
        try { TempPassword = (Session.Admin.GetUsers().FirstOrDefault(u => u.Id == id)?.FullName ?? "", Session.Admin.ResetPassword(id)); }
        catch (InvalidOperationException ex) { Error = ex.Message; }
        Load();
        return Page();
    }
}
