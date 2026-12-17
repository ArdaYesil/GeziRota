using GeziRota.Models;

namespace GeziRota.Services;

// Uygulamanın katmanları birbirine bu arayüzler üzerinden bağlanır.
// Arayüz ekranlar somut sınıfları değil sözleşmeleri bilir; böylece örneğin
// Claude ve çevrimdışı öneri motoru birbirinin yerine kullanılabilir (çok biçimlilik).

/// <summary>Şehir kataloğu.</summary>
public interface ICityRepository
{
    IReadOnlyList<City> All { get; }
    City? GetById(int id);
    /// <summary>İki şehir arasındaki yaklaşık yol mesafesi (km).</summary>
    double Distance(City a, City b);
}

/// <summary>Ulaşım seferleri (uçak, otobüs, tren).</summary>
public interface ITripRepository
{
    List<Trip> Search(int fromId, int toId, DateTime day, string? type = null);

    /// <summary>Son aramada gerçek uçuş verisi alınamadıysa nedeni; sorun yoksa null.</summary>
    string? LastNotice { get; }
}

/// <summary>
/// Gerçek uçuş verisi kaynağı. Şu an Ignav ile uygulanır;
/// başka bir sağlayıcı (ör. SerpApi, Travelpayouts) aynı arayüzle eklenebilir.
/// </summary>
public interface IFlightProvider
{
    string Name { get; }

    /// <summary>Anahtar girilmiş mi? Girilmemişse hiç denenmez.</summary>
    bool IsConfigured { get; }

    /// <summary>Bu şehir için havalimanı kodu biliniyor mu?</summary>
    bool Supports(City city);

    /// <summary>O günün tek yön uçuşları. Hata olursa <see cref="FlightProviderException"/> fırlatır.</summary>
    List<Trip> Search(City from, City to, DateTime day);
}

public class FlightProviderException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Oteller ve konaklama fiyatları.</summary>
public interface IHotelRepository
{
    List<Hotel> Search(int cityId, DateTime checkIn, DateTime checkOut, int people);
}

/// <summary>Bilet ve otel rezervasyonları.</summary>
public interface IBookingRepository
{
    /// <summary>Sepetteki her kalem için rezervasyon açar; paket kodunu ya da PNR'ı döndürür.</summary>
    string Create(int userId, IEnumerable<CartItem> items);
    List<Booking> GetByUser(int userId);
    void Cancel(int userId, int bookingId);
}

/// <summary>Kullanıcının kaydettiği gezi planları.</summary>
public interface IPlanRepository
{
    void Add(int userId, Recommendation rec, TripRequest req);
    List<TravelPlan> GetByUser(int userId);
    void Update(int userId, TravelPlan plan);
    void Delete(int userId, int planId);
}

/// <summary>Kullanıcı hesaplarının veritabanı işlemleri.</summary>
public interface IUserRepository
{
    bool EmailExists(string email, int? exceptUserId = null);
    void Add(string fullName, string email, PasswordHash password);
    (User user, PasswordHash password)? FindByEmail(string email);
    PasswordHash? GetPassword(int userId);
    void UpdateProfile(int userId, string fullName, string email);
    void UpdatePassword(int userId, PasswordHash password);
}

/// <summary>Kayıt, giriş, oturum ve profil işlemleri.</summary>
public interface IAuthService
{
    User? CurrentUser { get; }
    bool IsLoggedIn { get; }
    event EventHandler? SessionChanged;

    bool Register(string fullName, string email, string password, out string error);
    bool Login(string email, string password, out string error);
    void Logout();
    bool UpdateProfile(string fullName, string email, out string error);
    bool ChangePassword(string currentPassword, string newPassword, out string error);
}

/// <summary>Gezi önerisi üreten motor. Claude ve çevrimdışı motor bu arayüzü uygular.</summary>
public interface IRecommendationService
{
    /// <summary>Önerinin kaynağı olarak ekranda gösterilen ad.</summary>
    string Name { get; }
    Task<List<Recommendation>> RecommendAsync(TripRequest request, CancellationToken ct);
}

/// <summary>"Bu bileti alırsan burada kalırsın" paketini seçer.</summary>
public interface IPackageService
{
    (Trip? outbound, Trip? inbound, Hotel? hotel) Suggest(TripRequest req, List<Trip> outTrips, List<Trip> backTrips, List<Hotel> hotels);
}
