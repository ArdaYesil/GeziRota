using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;

namespace GeziRota.Web;

/// <summary>
/// Site internete bir sunucudan ya da bu bilgisayardaki tünelden açıldığında geçerli korumalar.
/// Bu bilgisayardan (localhost) girişte istek sınırı uygulanmaz.
/// </summary>
public static class PublicAccess
{
    private const string Key = "disaridan";

    /// <summary>IIS içinde mi çalışıyor? (IIS bu değişkeni her siteye verir.)</summary>
    public static bool OnIis => Environment.GetEnvironmentVariable("APP_POOL_ID") is { Length: > 0 };

    /// <summary>Site bir sunucuda mı çalışıyor? (Orada online veritabanı ortam değişkeninden okunur.)</summary>
    public static bool Hosted { get; } = OnIis || GeziRota.Data.Database.HasServerSetting || Environment.GetEnvironmentVariable("BILETROTA_SUNUCU") == "1";

    /// <summary>İstek internetten mi geldi? (Tünelin eklediği başlıktan ve adres satırındaki sunucu adından anlaşılır.)</summary>
    public static bool IsPublic(this HttpContext http) => http.Items.ContainsKey(Key);

    /// <summary>
    /// Yönetim bu isteğe açılabilir mi? Bu bilgisayarda ve sunucudaki sitede (yalnızca https ile) evet, geçici tünelde hayır.
    /// Admin yetkisi ayrıca denetlenir.
    /// </summary>
    public static bool AllowsAdmin(this HttpContext http) => !http.IsPublic() || Hosted && http.Request.IsHttps;

    public static void AddPublicAccess(this IServiceCollection services)
    {
        // Yalnızca bu bilgisayardaki tünelin bildirdiği ziyaretçi adresine ve https bilgisine güvenilir
        services.Configure<ForwardedHeadersOptions>(o => o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.GlobalLimiter = PartitionedRateLimiter.CreateChained(
                // Ziyaretçi başına genel sınır
                PartitionedRateLimiter.Create<HttpContext, string>(http => !http.IsPublic() ? RateLimitPartition.GetNoLimiter("yerel")
                    : RateLimitPartition.GetFixedWindowLimiter(Ip(http), _ => Window(300, TimeSpan.FromMinutes(1)))),
                // Hesap, e-posta ve yapay zekâ işlemleri: ziyaretçi başına daha sıkı
                PartitionedRateLimiter.Create<HttpContext, string>(http => Costly(http) is not { } kind ? RateLimitPartition.GetNoLimiter("serbest")
                    : RateLimitPartition.GetFixedWindowLimiter(kind + Ip(http), _ => Window(10, TimeSpan.FromMinutes(1)))),
                // ve bütün ziyaretçiler için günlük toplam: Gmail ve Gemini'nin ücretsiz hakkı tek bir kişi yüzünden bitmesin
                PartitionedRateLimiter.Create<HttpContext, string>(http => Costly(http) is not { } kind ? RateLimitPartition.GetNoLimiter("serbest")
                    : RateLimitPartition.GetFixedWindowLimiter(kind, _ => Window(300, TimeSpan.FromDays(1)))));
        });
    }

    /// <summary>Statik dosyalardan ve oturumdan önce çalışır.</summary>
    public static void UsePublicAccess(this WebApplication app)
    {
        app.Use((http, next) =>
        {
            var host = http.Request.Host.Host;
            if (Hosted || http.Request.Headers.ContainsKey("X-Forwarded-For") || host is not ("localhost" or "127.0.0.1" or "[::1]")) http.Items[Key] = true;
            return next(http);
        });
        // Sunucuda ziyaretçi doğrudan bağlanır; araya giren olmadığı için adres başlıklarına bakılmaz
        if (!Hosted) app.UseForwardedHeaders();
    }

    /// <summary>
    /// Ziyaretçinin adresi. Netlify üzerinden gelenlerde bağlantı adresi Netlify'ındır, gerçek adres başlıkta yazar.
    /// Başlık taklit edilse bile günlük toplam sınır ve hesap başına şifre bekletmesi geçerlidir.
    /// </summary>
    private static string Ip(HttpContext http) => !Hosted && System.Net.IPAddress.TryParse(http.Request.Headers["X-Nf-Client-Connection-Ip"], out var ip)
        ? ip.ToString() : http.Connection.RemoteIpAddress?.ToString() ?? "";

    /// <summary>Sunucuda https açılmadan şifre ve kişisel bilgi gönderilmesin: formlar yalnızca https ile kabul edilir.</summary>
    public static void RequireHttpsForForms(this WebApplication app)
    {
        if (!Hosted) return;
        app.Use((http, next) =>
        {
            if (http.Request.IsHttps || http.Request.Path == "/hata" || !HttpMethods.IsPost(http.Request.Method)) return next(http);
            http.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        });
    }

    private static string? Costly(HttpContext http)
    {
        if (!http.IsPublic() || !HttpMethods.IsPost(http.Request.Method)) return null;
        var path = http.Request.Path;
        return path.StartsWithSegments("/kesfet") || path.StartsWithSegments("/asistan") ? "ai"
            : path.StartsWithSegments("/giris") ? "giris"
            : path.StartsWithSegments("/kayit") || path.StartsWithSegments("/dogrula") || path.StartsWithSegments("/sifremi-unuttum") || path.StartsWithSegments("/hesabim") ? "hesap" : null;
    }

    private static FixedWindowRateLimiterOptions Window(int limit, TimeSpan window) => new() { PermitLimit = limit, Window = window, QueueLimit = 0 };
}
