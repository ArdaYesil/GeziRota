using GeziRota.Models;

namespace GeziRota.Services;

/// <summary>
/// İnternet / API anahtarı yokken devreye giren kural tabanlı öneri motoru.
/// İlgi alanı, mevsim, mesafe ve bütçeye göre puanlar; sürpriz modda puanlı rastgele seçer.
/// </summary>
public sealed class OfflineRecommendationService(ICityRepository cities, IPlaceRepository? places = null) : RecommendationServiceBase(cities)
{
    public override string Name => "Çevrimdışı öneri";

    public override Task<List<Recommendation>> RecommendAsync(TripRequest req, CancellationToken ct) =>
        Task.FromResult(Recommend(req));

    public List<Recommendation> Recommend(TripRequest req)
    {
        var season = SeasonOf(req.Start);
        var scored = Candidates(req)
            .Where(c => Reachable(req.Origin, c))
            .Select(c => (city: c, score: Score(c, req, season)))
            .OrderByDescending(x => x.score)
            .ToList();

        List<City> picked;
        if (req.Surprise)
        {
            // En iyi 10 aday arasından ağırlıklı rastgele seçim
            var pool = scored.Take(10).ToList();
            var total = pool.Sum(p => Math.Max(1, p.score));
            var roll = Random.Shared.NextDouble() * total;
            var chosen = pool.First();
            foreach (var p in pool)
            {
                roll -= Math.Max(1, p.score);
                if (roll <= 0) { chosen = p; break; }
            }
            picked = [chosen.city];
        }
        else picked = scored.Take(CountFor(req)).Select(x => x.city).ToList();

        return picked.Select(c => Build(c, req, season)).ToList();
    }

    private double Score(City c, TripRequest req, string season)
    {
        double s = 10;
        foreach (var i in req.Interests)
            if (c.TagList.Contains(i, StringComparer.OrdinalIgnoreCase)) s += 12;
        if (c.BestSeason.Contains(season) || c.BestSeason.Contains("Tüm yıl")) s += 15;
        if (season == "Kış" && c.TagList.Contains("deniz") && c.IsDomestic) s -= 12;
        if (season != "Kış" && c.TagList.Contains("kayak") && !c.TagList.Contains("tarih")) s -= 8;

        var km = Cities.Distance(req.Origin, c);
        if (req.Budget > 0)
        {
            var perPerson = (double)req.Budget / Math.Max(1, req.People);
            if (!c.IsDomestic && perPerson < 25000) s -= 20;
            if (km > 1200 && perPerson < 12000) s -= 10;
        }
        if (req.Nights <= 2) s -= km / 250.0; // kısa kaçamakta yakın yerler
        if (!string.IsNullOrWhiteSpace(req.Note))
            foreach (var word in req.Note.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries))
                if (word.Length > 3 && (c.Tags + " " + c.Description + " " + c.Attractions).ToLowerInvariant().Contains(word)) s += 6;
        return s;
    }

    private Recommendation Build(City c, TripRequest req, string season)
    {
        var matching = req.Interests.Where(i => c.TagList.Contains(i, StringComparer.OrdinalIgnoreCase)).ToList();
        var reason = c.Description;
        if (matching.Count > 0) reason += $" İlgi alanlarınla ({string.Join(", ", matching)}) örtüşüyor.";
        if (c.BestSeason.Contains(season)) reason += $" {season} mevsimi burayı gezmek için ideal.";

        // Önce şehrin öne çıkan yerleri, uzun gezilerde ardından haritadaki diğer gerçek yerler
        var attractions = c.AttractionList.ToList();
        foreach (var name in places?.GetByCity(c.Id).Select(p => p.Name) ?? [])
            if (!attractions.Any(a => a.Contains(name, StringComparison.CurrentCultureIgnoreCase) || name.Contains(a, StringComparison.CurrentCultureIgnoreCase)))
                attractions.Add(name);
        var days = Math.Min(7, req.Nights + 1);
        var plan = new List<PlanDay>();
        int idx = 0;
        for (int d = 1; d <= days; d++)
        {
            var acts = new List<string>();
            if (d == 1) acts.Add("Varış, otele yerleşme ve çevrede yürüyüş");
            int take = d == 1 || d == days ? 1 : 2;
            for (int k = 0; k < take && idx < attractions.Count; k++) acts.Add(attractions[idx++]);
            if (acts.Count < 2) acts.Add(d == days ? "Hediyelik alışverişi" : "Yerel lezzetleri tatma");
            if (d == days) acts.Add("Dönüş yolculuğu");
            plan.Add(new PlanDay { Day = d, Title = d == 1 ? "Varış" : d == days ? "Son gün" : $"{c.Name} keşfi", Activities = acts });
        }

        return new Recommendation
        {
            CityId = c.Id, City = c,
            Title = req.Surprise ? $"Sürpriz rota: {c.Name}!" : $"{c.Name} – {string.Join(", ", c.TagList.Take(3))}",
            Reason = reason,
            Highlights = attractions.Take(4).ToList(),
            DailyPlan = plan,
            EstimatedDailyCost = c.IsDomestic ? 1500 : 3500,
            Source = Name
        };
    }
}
