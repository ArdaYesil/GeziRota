using GeziRota.Models;

namespace GeziRota.Services;

// Uygulamanın katmanları birbirine bu arayüzler üzerinden bağlanır.
// Arayüz ekranlar somut sınıfları değil sözleşmeleri bilir; böylece örneğin
// Gemini ve çevrimdışı öneri motoru birbirinin yerine kullanılabilir (çok biçimlilik).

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

    /// <summary>Son aramada gerçek uçuş ya da otobüs verisi alınamadıysa nedeni; sorun yoksa null.</summary>
    string? LastNotice { get; }

    // Admin işlemleri (yetki kontrolü IAdminService'te)
    List<Trip> AdminSearch(int? fromId, int? toId, DateTime? day, string? type);
    void UpdatePrice(int tripId, decimal price);
    int CancelTrip(int tripId);
    /// <summary>Bugünden sonraki iptal edilmiş seferlerin sayısı.</summary>
    int CountCancelled();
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

/// <summary>Bir otobüs firmasının günlük seferi: saatler ve kişi başı fiyat (TL).</summary>
public sealed record BusFare(string Company, TimeSpan Depart, TimeSpan Arrive, decimal Price);

/// <summary>Gerçek otobüs verisi kaynağı. Şu an CollectAPI ile uygulanır.</summary>
public interface IBusProvider
{
    string Name { get; }

    /// <summary>Anahtar girilmiş mi? Girilmemişse hiç denenmez.</summary>
    bool IsConfigured { get; }

    /// <summary>İki şehir arasındaki güncel seferler (belirli bir güne ait değildir). Hata olursa <see cref="BusProviderException"/> fırlatır.</summary>
    List<BusFare> Search(City from, City to);
}

public class BusProviderException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Oteller ve konaklama fiyatları.</summary>
public interface IHotelRepository
{
    List<Hotel> Search(int cityId, DateTime checkIn, DateTime checkOut, int people);
}

/// <summary>Şehirlerin gezilecek yerleri.</summary>
public interface IPlaceRepository
{
    List<Place> GetByCity(int cityId);
}

/// <summary>Gezi günlerinin hava durumu. İnternet yoksa HttpRequestException fırlatır.</summary>
public interface IWeatherService
{
    Task<List<WeatherDay>> GetAsync(City city, DateTime start, DateTime end, CancellationToken ct = default);
}

/// <summary>Yer ve şehir tanıtımları. Sayfa yoksa null döner.</summary>
public interface IWikipediaService
{
    Task<WikiInfo?> GetAsync(string title, CancellationToken ct = default);
    Task<WikiInfo?> GetCityAsync(City city, CancellationToken ct = default);
}

/// <summary>Bilet ve otel rezervasyonları.</summary>
public interface IBookingRepository
{
    /// <summary>Sepetteki her kalem için rezervasyon açar; paket kodunu ya da PNR'ı döndürür.</summary>
    /// <remarks>Taksit bedeli varsa kalemlere tutarlarıyla orantılı eklenir; kaydedilen tutar ödenen tutardır.</remarks>
    string Create(int userId, IEnumerable<CartItem> items, decimal installmentFee = 0);
    /// <summary>Seferin dolu koltukları (iptal edilen biletlerin koltukları boşa çıkar).</summary>
    List<string> TakenSeats(int tripId);
    List<Booking> GetByUser(int userId);
    void Cancel(int userId, int bookingId);
    List<Booking> GetAll();
    void CancelAny(int bookingId);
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
    List<User> GetAll();
    void SetAdmin(int userId, bool isAdmin);
}

/// <summary>Kayıt, giriş, oturum ve profil işlemleri.</summary>
public interface IAuthService
{
    User? CurrentUser { get; }
    bool IsLoggedIn { get; }

    /// <summary>Son başarısız işlemde hatanın ait olduğu alan.</summary>
    AuthField LastErrorField { get; }
    event EventHandler? SessionChanged;

    bool Register(string fullName, string email, string password, out string error);
    bool Login(string email, string password, out string error);
    void Logout();
    bool UpdateProfile(string fullName, string email, out string error);
    bool ChangePassword(string currentPassword, string newPassword, out string error);
}

/// <summary>
/// Admin paneli işlemleri. Her yöntem önce oturumdaki kullanıcının admin olup olmadığını kontrol eder;
/// değilse <see cref="UnauthorizedAccessException"/> fırlatır (menüde gizlemek tek başına yeterli sayılmaz).
/// </summary>
public interface IAdminService
{
    bool IsAdmin { get; }
    AdminStats GetStats();
    List<Trip> SearchTrips(int? fromId, int? toId, DateTime? day, string? type);
    void UpdatePrice(int tripId, decimal price);
    int CancelTrip(int tripId);
    List<Booking> GetAllBookings();
    void CancelBooking(int bookingId);
    List<User> GetUsers();
    void SetAdmin(int userId, bool isAdmin);
    /// <summary>Kullanıcıya rastgele geçici şifre verir ve bir kez döndürür; veritabanına yalnızca özeti yazılır.</summary>
    string ResetPassword(int userId);
    /// <summary>API anahtarlarını kaydeder: null olan değişmez, boş metin anahtarı siler.</summary>
    void SaveApiKeys(string? gemini, string? flight, string? bus);
}

/// <summary>Gezi önerisi üreten motor. Gemini ve çevrimdışı motor bu arayüzü uygular.</summary>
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
