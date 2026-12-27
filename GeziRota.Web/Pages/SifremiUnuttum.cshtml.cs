using GeziRota.Services;
using Microsoft.AspNetCore.Mvc;

namespace GeziRota.Web.Pages;

public class SifremiUnuttumModel(WebSession session) : WebPage(session)
{
    [BindProperty] public string? Email { get; set; }
    [BindProperty] public string? Code { get; set; }
    [BindProperty] public string? Password { get; set; }
    public bool Sent { get; private set; }

    public void OnGet() { }

    public async Task OnPostKodAsync(bool yeniden)
    {
        Error = await Session.Auth.SendCodeAsync(CodePurpose.ResetPassword, Email ?? "", yeniden);
        Sent = Error == null || yeniden;
    }

    public IActionResult OnPost()
    {
        Sent = true;
        if (!Session.Auth.ResetPassword(Email ?? "", Code ?? "", Password ?? "", out var error)) { Error = error; return Page(); }
        Say("Şifren değişti. Yeni şifrenle giriş yap.");
        return Redirect("/giris");
    }
}
