using GeziRota.Services;
using Microsoft.AspNetCore.Mvc;

namespace GeziRota.Web.Pages;

public class KayitModel(WebSession session) : WebPage(session)
{
    [BindProperty(Name = "donusAdresi", SupportsGet = true)] public string? ReturnUrl { get; set; }
    [BindProperty] public string? FullName { get; set; }
    [BindProperty] public string? Email { get; set; }
    [BindProperty] public string? Password { get; set; }

    public IActionResult OnGet() => Session.User != null ? Back(ReturnUrl) : Page();

    public async Task<IActionResult> OnPostAsync()
    {
        var auth = Session.Auth;
        if (!auth.Register(FullName ?? "", Email ?? "", Password ?? "", out var error) || !auth.Login(Email!, Password!, out error)) { Error = error; return Page(); }
        await Session.SignInAsync();
        Say($"Hoş geldin {auth.CurrentUser!.FullName}, hesabın açıldı." + (auth.CurrentUser.IsAdmin ? " Bu bilgisayardaki ilk hesap olduğu için yönetici yetkisi de verildi." : ""));
        return auth.MustVerify ? Redirect("/dogrula?donusAdresi=" + Uri.EscapeDataString(ReturnUrl ?? "/")) : Back(ReturnUrl);
    }
}
