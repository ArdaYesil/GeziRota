using GeziRota.Services;
using Microsoft.AspNetCore.Mvc;

namespace GeziRota.Web.Pages;

public class DogrulaModel(WebSession session) : WebPage(session)
{
    [BindProperty(Name = "donusAdresi", SupportsGet = true)] public string? ReturnUrl { get; set; }
    [BindProperty] public string? Code { get; set; }

    private IActionResult? Skip() => Session.User == null ? ToLogin() : !Session.Auth.MustVerify ? Back(ReturnUrl) : null;

    public async Task<IActionResult> OnGetAsync()
    {
        if (Skip() is { } r) return r;
        Error = await Session.Auth.SendCodeAsync(CodePurpose.ConfirmEmail, Session.User!.Email);
        return Page();
    }

    public async Task<IActionResult> OnPostYeniAsync()
    {
        if (Skip() is { } r) return r;
        Error = await Session.Auth.SendCodeAsync(CodePurpose.ConfirmEmail, Session.User!.Email, resend: true);
        return Page();
    }

    public IActionResult OnPost()
    {
        if (Skip() is { } r) return r;
        if (!Session.Auth.ConfirmEmail(Code ?? "", out var error)) { Error = error; return Page(); }
        Say("Hesabın doğrulandı.");
        return Back(ReturnUrl);
    }
}
