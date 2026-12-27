using Microsoft.AspNetCore.Mvc;

namespace GeziRota.Web.Pages;

public class GirisModel(WebSession session) : WebPage(session)
{
    [BindProperty(Name = "donusAdresi", SupportsGet = true)] public string? ReturnUrl { get; set; }
    [BindProperty] public string? Email { get; set; }
    [BindProperty] public string? Password { get; set; }

    public IActionResult OnGet() => Session.User != null ? Back(ReturnUrl) : Page();

    public async Task<IActionResult> OnPostAsync()
    {
        if (!Session.Auth.Login(Email ?? "", Password ?? "", out var error)) { Error = error; return Page(); }
        await Session.SignInAsync();
        return Back(ReturnUrl);
    }
}
