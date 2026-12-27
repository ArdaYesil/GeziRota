using GeziRota.Models;
using GeziRota.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace GeziRota.Web.Pages;

/// <summary>Bir öneri isteğinin sonucu. Sayfa yenilense de yapay zekâya yeniden sorulmasın diye 2 saat bellekte tutulur.</summary>
public sealed record DiscoverResult(TripRequest Request, List<Recommendation> List, string? Warning);

public class KesfetModel(WebSession session, IMemoryCache cache) : WebPage(session)
{
    [BindProperty] public int From { get; set; }
    [BindProperty] public DateTime Start { get; set; } = Clock.Today.AddDays(14);
    [BindProperty] public DateTime End { get; set; } = Clock.Today.AddDays(18);
    [BindProperty] public int People { get; set; } = 2;
    [BindProperty] public decimal? Budget { get; set; }
    [BindProperty] public List<string> Interests { get; set; } = [];
    [BindProperty] public string? Note { get; set; }
    [BindProperty] public bool Domestic { get; set; }
    [BindProperty] public bool Surprise { get; set; }

    public string? ResultId { get; private set; }
    public DiscoverResult? Result { get; private set; }
    public Recommendation? Selected { get; private set; }
    public Trip? Out { get; private set; }
    public Trip? In { get; private set; }
    public Hotel? Stay { get; private set; }
    public decimal Total => ((Out?.Price ?? 0) + (In?.Price ?? 0)) * (Result?.Request.People ?? 1) + (Stay?.TotalPrice ?? 0);

    public void OnGet(string? sonuc, int? yer, string? ilgi)
    {
        if (Ui.Interests.Any(i => i.Key == ilgi)) Interests = [ilgi!];
        if (!Load(sonuc, yer)) { if (sonuc != null) Error = "Bu önerinin süresi dolmuş. Yeniden öneri iste."; return; }

        var req = Result!.Request;
        (From, Start, End, People, Interests, Domestic) = (req.Origin.Id, req.Start, req.End, req.People, req.Interests, req.DomesticOnly);
        (Budget, Note) = (req.Budget > 0 ? req.Budget : null, req.Note);
        (Out, In, Stay) = AppServices.Packages.Suggest(req,
            Session.Trips.Search(req.Origin.Id, Selected!.CityId, req.Start), Session.Trips.Search(Selected.CityId, req.Origin.Id, req.End),
            AppServices.Hotels.Search(Selected.CityId, req.Start, req.End, req.People));
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        TripRequest req;
        try
        {
            if (!ModelState.IsValid) throw new ArgumentException("Tarih, kişi sayısı ve bütçeyi kontrol et.");
            if (Start.Date < Clock.Today || Start.Date > Dates.Max) throw new ArgumentException("Gidiş tarihi bugünden sonraki bir yıl içinde olmalı.");
            req = new TripRequest
            {
                Origin = AppServices.Cities.GetById(From)!, Start = Start.Date, End = End.Date, People = People, Budget = Budget ?? 0,
                Interests = Interests.Where(i => Ui.Interests.Any(x => x.Key == i)).ToList(),
                Note = (Note ?? "")[..Math.Min(300, Note?.Length ?? 0)], DomesticOnly = Domestic, Surprise = Surprise
            };
            req.Validate();
        }
        catch (ArgumentException ex) { Error = ex.Message.Split(" (Parameter")[0]; return Page(); }

        var (list, warning) = await AppServices.Recommender.RecommendAsync(req, ct);
        if (list.Count == 0) { Error = "Bu ölçülere uyan bir yer bulunamadı. Tarihi ya da kalkış şehrini değiştir."; return Page(); }
        // Teknik ayrıntıyı yalnızca admin görür
        if (warning != null && !Session.Admin.IsAdmin) warning = "Yapay zekâya şu an ulaşılamıyor; öneriler ilgi alanı, mevsim ve mesafeye göre seçildi.";
        var id = Guid.NewGuid().ToString("N");
        cache.Set("oneri:" + id, new DiscoverResult(req, list, warning), TimeSpan.FromHours(2));
        return Redirect($"/kesfet?sonuc={id}#sonuc");
    }

    public IActionResult OnPostKaydet(string? sonuc, int? yer)
    {
        var back = $"/kesfet?sonuc={sonuc}&yer={yer}#sonuc";
        if (Session.User == null) return Redirect("/giris?donusAdresi=" + Uri.EscapeDataString(back));
        if (!Load(sonuc, yer)) return Redirect("/kesfet?sonuc=yok");
        AppServices.Plans.Add(Session.User.Id, Selected!, Result!.Request);
        Say($"{Selected!.City!.Name} planı kaydedildi. Planlarım sayfasında ve masaüstü uygulamasında duruyor.");
        return Redirect(back);
    }

    private bool Load(string? id, int? cityId)
    {
        if (id == null || !cache.TryGetValue("oneri:" + id, out DiscoverResult? found)) return false;
        (ResultId, Result) = (id, found);
        Selected = found!.List.FirstOrDefault(r => r.CityId == cityId) ?? found.List[0];
        return true;
    }
}
