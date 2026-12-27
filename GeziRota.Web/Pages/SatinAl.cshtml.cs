using GeziRota.Models;
using GeziRota.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GeziRota.Web.Pages;

[ResponseCache(NoStore = true)]
public class SatinAlModel(WebSession session) : WebPage(session)
{
    [BindProperty(SupportsGet = true)] public Cart Cart { get; set; } = new();
    [BindProperty] public string? ShownTotal { get; set; }
    [BindProperty] public string? Method { get; set; }
    [BindProperty] public string? Holder { get; set; }
    [BindProperty] public string? Number { get; set; }
    [BindProperty] public string? Expiry { get; set; }
    [BindProperty] public string? Cvv { get; set; }
    [BindProperty] public int Installments { get; set; } = 1;
    [BindProperty] public bool Accept { get; set; }

    public List<CartItem> Items { get; private set; } = [];
    public Dictionary<int, SeatMap> Maps { get; private set; } = [];
    public decimal Total => Items.Sum(i => i.Total);
    public List<InstallmentPlan> Plans => InstallmentPlan.For(Total);

    public List<string> Chosen(int tripId) => Request.HasFormContentType ? Request.Form[$"seat_{tripId}"].Select(s => s ?? "").ToList() : [];

    /// <summary>Giriş ve e-posta doğrulaması olmadan satın alma sayfası açılmaz; sonra kaldığı yerden devam eder.</summary>
    private IActionResult? Gate() => Session.User == null ? Redirect("/giris?donusAdresi=" + Uri.EscapeDataString(Here)) : Session.Auth.MustVerify ? ToVerify() : null;

    private bool LoadCart()
    {
        (Items, var error) = Cart.Load(Session.Trips);
        if (error != null) { Items = []; Error = error; return false; }
        Maps = Items.Where(i => i.Trip != null).Select(i => i.Trip!).DistinctBy(t => t.Id)
            .ToDictionary(t => t.Id, t => new SeatMap(t.Type, t.TotalSeats, AppServices.Bookings.TakenSeats(t.Id)));
        return true;
    }

    public IActionResult OnGet()
    {
        if (Gate() is { } r) return r;
        LoadCart();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (Gate() is { } r) return r;
        if (!LoadCart()) return Page();
        if (ShownTotal != Ui.Num((double)Total)) return Fail("Sen sayfadayken fiyat değişti. Yeni toplamı kontrol edip yeniden onayla.");

        foreach (var item in Items.Where(i => i.Trip != null))
        {
            item.Seats = Chosen(item.Trip!.Id);
            if (item.Seats.Count != item.People) return Fail($"{item.Trip.FromCity} → {item.Trip.ToCity} için {item.People} koltuk seç.");
        }

        var plan = Method == "havale" ? Plans[0] : Plans.FirstOrDefault(p => p.Count == Installments) ?? Plans[0];
        var paid = "Havale / EFT (gösterim)";
        if (Method != "havale")
        {
            var payment = AppServices.Payments.Pay(new CardInfo(Holder ?? "", Number ?? "", Expiry ?? "", Cvv ?? ""), plan.Total);
            if (!payment.Success) return Fail(payment.Error!);
            paid = $"{payment.MaskedCard}, {plan.Name.ToLower()}";
        }
        if (!Accept) return Fail("Devam etmek için bilgilendirme kutusunu işaretle.");

        string code;
        try { code = AppServices.Bookings.Create(Session.User!.Id, Items, plan.Fee); }
        catch (InvalidOperationException ex) { LoadCart(); return Fail(ex.Message); }

        TempData["odeme"] = paid;
        if (AppServices.BookingMail.CanSend(Session.User))
            try
            {
                await AppServices.BookingMail.SendAsync(Session.User, code);
                TempData["posta"] = $"Bilet bilgileri {Session.User.Email} adresine gönderildi. Görünmüyorsa spam klasörüne bak.";
            }
            catch (MailSendException) { TempData["posta"] = "Bilet bilgileri e-postayla gönderilemedi. Biletin Seyahatlerim sayfasında duruyor."; }
        return Redirect("/onay?kod=" + Uri.EscapeDataString(code));
    }

    private PageResult Fail(string error)
    {
        Error = error;
        return Page();
    }
}
