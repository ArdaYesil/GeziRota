using GeziRota.Models;

namespace GeziRota.Services;

/// <summary>
/// "Bu bileti alırsan burada kalırsın": gidiş + dönüş + otelden oluşan en uygun paketi seçer.
/// </summary>
public sealed class PackageService : IPackageService
{
    /// <summary>Yolculukta geçen her saatin fiyata eklenen "rahatsızlık" bedeli (TL).</summary>
    private const double HourPenalty = 250;

    public (Trip? outbound, Trip? inbound, Hotel? hotel) Suggest(TripRequest req,
        List<Trip> outTrips, List<Trip> backTrips, List<Hotel> hotels)
    {
        int people = req.People;

        // Fiyat + yolculuk süresi + çok erken saat cezası en düşük olan sefer
        Trip? Pick(List<Trip> trips, bool outbound) => trips
            .Where(t => t.FreeSeats >= people)
            .OrderBy(t => (double)t.Price + (t.ArriveTime - t.DepartTime).TotalHours * HourPenalty
                          + (outbound ? (t.DepartTime.Hour < 7 ? 400 : 0) : (t.DepartTime.Hour < 10 ? 300 : 0)))
            .FirstOrDefault();

        var o = Pick(outTrips, true);
        var b = Pick(backTrips, false);
        var transport = (o?.Price ?? 0) * people + (b?.Price ?? 0) * people;

        Hotel? h;
        if (req.Budget > 0)
        {
            // Bütçeden ulaşım düşülür, kalanla alınabilecek en yüksek puanlı otel
            var left = req.Budget - transport;
            h = hotels.Where(x => x.TotalPrice <= left).OrderByDescending(x => x.Rating).ThenBy(x => x.TotalPrice).FirstOrDefault()
                ?? hotels.OrderBy(x => x.TotalPrice).FirstOrDefault();
        }
        else
        {
            // Bütçe yoksa fiyat/performans
            h = hotels.OrderByDescending(x => x.Rating / (double)Math.Max(1, x.PricePerNight) * 1000 + x.Rating).FirstOrDefault();
        }
        return (o, b, h);
    }
}
