using Microsoft.AspNetCore.Mvc;

namespace GeziRota.Web.Pages;

[IgnoreAntiforgeryToken]
[ResponseCache(NoStore = true)]
public class HataModel(WebSession session) : WebPage(session)
{
    public bool Missing { get; private set; }
    public bool Busy { get; private set; }
    /// <summary>Sunucuda https açılmadan form gönderildi.</summary>
    public bool Insecure { get; private set; }
    public void OnGet(int? kod) => (Missing, Busy, Insecure) = (kod == 404, kod == 429, kod == 403 && PublicAccess.Hosted && !Request.IsHttps);
    public void OnPost(int? kod) => OnGet(kod);
}
