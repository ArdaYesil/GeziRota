using GeziRota.Data;

namespace GeziRota.Services;

/// <summary>
/// Uygulamanın nesneleri tek yerde kurulur (composition root). Sınıflar birbirine
/// yapıcı (constructor) üzerinden arayüz olarak verilir; ekranlar buradaki arayüzleri kullanır.
/// </summary>
public static class AppServices
{
    public static ICityRepository Cities { get; private set; } = null!;
    public static ITripRepository Trips { get; private set; } = null!;
    public static IFlightProvider Flights { get; private set; } = null!;
    public static IHotelRepository Hotels { get; private set; } = null!;
    public static IPlaceRepository Places { get; private set; } = null!;
    public static IWeatherService Weather { get; private set; } = null!;
    public static IWikipediaService Wikipedia { get; private set; } = null!;
    public static IBookingRepository Bookings { get; private set; } = null!;
    public static IPlanRepository Plans { get; private set; } = null!;
    public static IBusProvider Buses { get; private set; } = null!;
    public static IMailSender Mail { get; private set; } = null!;
    public static IBookingMailer BookingMail { get; private set; } = null!;
    public static IAuthService Auth { get; private set; } = null!;
    public static IPackageService Packages { get; private set; } = null!;
    public static IAdminService Admin { get; private set; } = null!;
    public static IPaymentService Payments { get; private set; } = null!;
    public static RecommendationEngine Recommender { get; private set; } = null!;

    /// <summary>Veritabanını hazırlar ve servisleri oluşturur. Uygulama başında bir kez çağrılır.</summary>
    public static void Initialize()
    {
        Database.Initialize();

        var cities = new CityRepository();
        Cities = cities;
        // Uçuşlar: anahtar girildiyse Ignav'dan gerçek veri, yoksa üretilen veri
        Flights = new IgnavFlightProvider(() => AppSettings.Current.FlightApiKey);
        // Otobüsler: anahtar girildiyse CollectAPI'den güncel seferler, yoksa üretilen veri
        Buses = new CollectApiBusProvider(() => AppSettings.Current.BusApiKey);
        var trips = new TripRepository(cities, Flights, Buses);
        trips.RefreshEstimates();
        Trips = trips;
        Hotels = new HotelRepository();
        Places = new PlaceRepository();
        Weather = new WeatherService();
        Wikipedia = new WikipediaService();
        Bookings = new BookingRepository();
        Plans = new PlanRepository();
        var users = new UserRepository();
        // Doğrulama kodları: adminin girdiği Gmail hesabından gönderilir
        Mail = new GmailSender(() => (AppSettings.Current.MailAddress, AppSettings.Current.MailPassword));
        BookingMail = new BookingMailer(Mail, Bookings);
        Auth = new AuthService(users, Mail);
        Packages = new PackageService();
        // Admin işlemleri: yetki kontrolü servis içinde yapılır
        Admin = new AdminService(Auth, Trips, Bookings, users, Mail, BookingMail);
        // Demo ödeme: kart doğrulanır, gerçek ödeme alınmaz, kart bilgisi saklanmaz
        Payments = new DemoPaymentService();

        // Önce Gemini denenir, olmazsa çevrimdışı motor devreye girer
        Recommender = new RecommendationEngine(
            primary: new GeminiRecommendationService(cities),
            fallback: new OfflineRecommendationService(cities, Places));
    }
}
