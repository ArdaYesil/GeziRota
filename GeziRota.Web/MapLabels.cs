using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.Web;

/// <summary>Haritadaki il adlarını birbirinin ve noktaların üstüne binmeyecek yöne (sağ, sol, üst, alt) yerleştirir.</summary>
public static class MapLabels
{
    public sealed record Label(double X, double Y, string Anchor);

    private const double LetterWidth = 6.5, Height = 12;
    private static readonly Label[] Choices =
    [
        new(8, 4, "start"), new(-8, 4, "end"), new(0, -8, "middle"), new(0, 17, "middle"),
        new(6, -5, "start"), new(-6, -5, "end"), new(6, 14, "start"), new(-6, 14, "end")
    ];
    private static readonly Lazy<Dictionary<int, Label>> Placed = new(Place);

    public static Label For(City city) => Placed.Value.GetValueOrDefault(city.Id, Choices[0]);

    private static Dictionary<int, Label> Place()
    {
        var cities = AppServices.Cities.All.Where(c => c.IsProvince).Select(c => (city: c, at: Ui.MapPoint(c))).ToList();
        var chosen = new int[cities.Count];

        (double x1, double y1, double x2, double y2) Box(int i, int choice)
        {
            var (c, width) = (Choices[choice], cities[i].city.Name.Length * LetterWidth);
            var left = cities[i].at.x + c.X - (c.Anchor == "start" ? 0 : c.Anchor == "end" ? width : width / 2);
            var bottom = cities[i].at.y + c.Y + 2;
            return (left, bottom - Height, left + width, bottom);
        }
        static double Overlap((double x1, double y1, double x2, double y2) a, (double x1, double y1, double x2, double y2) b) =>
            Math.Max(0, Math.Min(a.x2, b.x2) - Math.Max(a.x1, b.x1)) * Math.Max(0, Math.Min(a.y2, b.y2) - Math.Max(a.y1, b.y1));
        double Cost(int i, int choice)
        {
            var box = Box(i, choice);
            var cost = choice * 1.5;   // eşitlikte sağ taraf tercih edilir
            for (var k = 0; k < cities.Count; k++)
            {
                if (k == i) continue;
                var (x, y) = cities[k].at;
                cost += Overlap(box, Box(k, chosen[k])) + 3 * Overlap(box, (x - 5, y - 5, x + 5, y + 5));
            }
            return cost;
        }

        // Her adım yalnızca kendi çakışmasını azaltır; birkaç turda yerleşim durulur
        for (var (round, changed) = (0, true); changed && round < 30; round++)
        {
            changed = false;
            for (var i = 0; i < cities.Count; i++)
            {
                var best = Enumerable.Range(0, Choices.Length).MinBy(c => Cost(i, c));
                if (best != chosen[i] && Cost(i, best) < Cost(i, chosen[i])) (chosen[i], changed) = (best, true);
            }
        }
        return cities.Select((c, i) => (c.city.Id, label: Choices[chosen[i]])).ToDictionary(x => x.Id, x => x.label);
    }
}
