using GeziRota.Services;
using Microsoft.AspNetCore.Mvc;

namespace GeziRota.Web.Pages;

public class HesabimModel(WebSession session) : WebPage(session)
{
    [BindProperty] public string? FullName { get; set; }
    [BindProperty] public string? Email { get; set; }
    [BindProperty] public string? Code { get; set; }
    public bool AskCode { get; private set; }
    public string? ProfileError { get; private set; }
    public string? PasswordError { get; private set; }
    public int Upcoming { get; private set; }
    public int Active { get; private set; }
    public int PlanCount { get; private set; }
    public decimal Spent { get; private set; }

    public IActionResult OnGet()
    {
        if (Session.User == null) return ToLogin();
        var active = AppServices.Bookings.GetByUser(Session.User.Id).Where(b => !b.IsCancelled).ToList();
        (Upcoming, Active, Spent) = (active.Count(b => b.IsTicket && b.IsUpcoming), active.Count, active.Sum(b => b.TotalPrice));
        PlanCount = AppServices.Plans.GetByUser(Session.User.Id).Count;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (Session.User == null) return ToLogin();
        var auth = Session.Auth;
        if (auth.UpdateProfile(FullName ?? "", Email ?? "", out var error, string.IsNullOrWhiteSpace(Code) ? null : Code))
        {
            Say("Bilgilerin güncellendi.");
            return Redirect("/hesabim");
        }
        if (auth.LastErrorField == AuthField.Code)
        {
            // Yeni adres kodla onaylanır; kod istenmeden önce gönderilir
            var firstTime = string.IsNullOrWhiteSpace(Code) && Request.Form["Code"].Count == 0;
            ProfileError = firstTime ? await auth.SendCodeAsync(CodePurpose.ConfirmEmail, Email!) : error;
            AskCode = !firstTime || ProfileError == null;
        }
        else ProfileError = error;
        return OnGet();
    }

    public async Task<IActionResult> OnPostSifreAsync(string? current, string? @new)
    {
        if (Session.User == null) return ToLogin();
        (FullName, Email) = (null, null);
        if (!Session.Auth.ChangePassword(current ?? "", @new ?? "", out var error)) { PasswordError = error; return OnGet(); }
        await Session.SignInAsync();   // bu tarayıcı açık kalır, diğer oturumlar kapanır
        Say("Şifren değişti.");
        return Redirect("/hesabim");
    }
}
