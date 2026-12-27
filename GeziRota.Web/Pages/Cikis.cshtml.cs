using Microsoft.AspNetCore.Mvc;

namespace GeziRota.Web.Pages;

public class CikisModel(WebSession session) : WebPage(session)
{
    public IActionResult OnGet() => Redirect("/");

    public async Task<IActionResult> OnPostAsync()
    {
        await Session.SignOutAsync();
        TempData.Clear();
        return Redirect("/");
    }
}
