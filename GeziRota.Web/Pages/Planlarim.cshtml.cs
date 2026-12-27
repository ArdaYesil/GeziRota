using GeziRota.Models;
using GeziRota.Services;
using Microsoft.AspNetCore.Mvc;

namespace GeziRota.Web.Pages;

public class PlanlarimModel(WebSession session) : WebPage(session)
{
    public List<TravelPlan> Plans { get; private set; } = [];
    public int EditId { get; private set; }

    public IActionResult OnGet()
    {
        if (Session.User == null) return ToLogin();
        Plans = AppServices.Plans.GetByUser(Session.User.Id);
        return Page();
    }

    public IActionResult OnPost(int id, string? title, DateTime start, DateTime end, string? text)
    {
        if (Session.User == null) return ToLogin();
        try
        {
            AppServices.Plans.Update(Session.User.Id, new TravelPlan { Id = id, Title = title ?? "", StartDate = start, EndDate = end, PlanText = text ?? "" });
            Say("Plan kaydedildi.");
            return Redirect("/planlarim");
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            (Error, EditId) = (ex.Message, id);
            return OnGet();
        }
    }

    public IActionResult OnPostSil(int id)
    {
        if (Session.User == null) return ToLogin();
        AppServices.Plans.Delete(Session.User.Id, id);
        Say("Plan silindi.");
        return Redirect("/planlarim");
    }
}
