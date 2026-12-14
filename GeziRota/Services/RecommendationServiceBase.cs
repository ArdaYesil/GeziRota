using GeziRota.Models;

namespace GeziRota.Services;

/// <summary>
/// Öneri motorlarının ortak soyut tabanı. Aday şehirleri, mevsimi ve ulaşılabilirliği
/// burada hesaplar; asıl seçimi alt sınıflar (Claude / çevrimdışı) yapar.
/// </summary>
public abstract class RecommendationServiceBase(ICityRepository cities) : IRecommendationService
{
    protected ICityRepository Cities { get; } = cities;

    public abstract string Name { get; }

    public abstract Task<List<Recommendation>> RecommendAsync(TripRequest request, CancellationToken ct);

    /// <summary>Sürpriz modda 1, normalde 3 öneri.</summary>
    protected static int CountFor(TripRequest req) => req.Surprise ? 1 : 3;

    protected static string SeasonOf(DateTime date) => date.Month switch
    {
        12 or 1 or 2 => "Kış",
        3 or 4 or 5 => "İlkbahar",
        6 or 7 or 8 => "Yaz",
        _ => "Sonbahar"
    };

    /// <summary>Kalkış şehri dışındaki, filtreye uyan şehirler.</summary>
    protected List<City> Candidates(TripRequest req) => Cities.All
        .Where(c => c.Id != req.Origin.Id && (!req.DomesticOnly || c.IsDomestic))
        .ToList();

    /// <summary>Uygulamada iki şehir arasında doğrudan uçak ya da otobüs var mı?</summary>
    protected bool Reachable(City a, City b)
    {
        var km = Cities.Distance(a, b);
        return (a.HasAirport && b.HasAirport && km > 250) || (a.IsDomestic && b.IsDomestic && km < 1600);
    }

    public override string ToString() => Name;
}

/// <summary>
/// Önce birincil motoru (Claude) dener; hata verirse ya da boş dönerse yedek motora (çevrimdışı) düşer.
/// Ekran hangi motorun çalıştığını bilmez, sadece bu sınıfı kullanır.
/// </summary>
public sealed class RecommendationEngine(IRecommendationService primary, IRecommendationService fallback)
{
    public async Task<(List<Recommendation> list, string? warning)> RecommendAsync(TripRequest req, CancellationToken ct)
    {
        req.Validate();
        try
        {
            // Arayüz donmasın diye istek arka planda çalışır
            var list = await Task.Run(() => primary.RecommendAsync(req, ct), ct);
            if (list.Count > 0) return (list, null);
            return (await fallback.RecommendAsync(req, ct),
                $"{primary.Name} geçerli bir öneri döndürmedi; \"{fallback.Name}\" motoru kullanıldı.");
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return (await fallback.RecommendAsync(req, ct),
                $"Yapay zekâya ({primary.Name}) ulaşılamadı; \"{fallback.Name}\" motoru kullanıldı. (Ayarlar'dan API anahtarı girebilirsiniz.) Ayrıntı: " + ShortError(ex));
        }
    }

    private static string ShortError(Exception ex)
    {
        var msg = ex.Message.Replace("\r", " ").Replace("\n", " ");
        return msg.Length > 160 ? msg[..160] + "…" : msg;
    }
}
