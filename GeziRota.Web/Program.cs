using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using GeziRota.Services;
using GeziRota.Web;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;

// Tarih ve para biçimleri masaüstündeki gibi Türkçe
var tr = new CultureInfo("tr-TR");
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = tr;

// Masaüstü uygulamasıyla aynı veritabanı ve servisler
try
{
    // Sunucuda ayar unutulduysa boş bir yerel veritabanı açılmasın
    if (PublicAccess.OnIis && !GeziRota.Data.Database.HasServerSetting) throw new InvalidOperationException("BILETROTA_DB ortam değişkeni tanımlı değil.");
    AppServices.Initialize();
}
catch (Exception ex) when (PublicAccess.Hosted)
{
    StartupProblem.Run(args, ex);
    return;
}

var builder = WebApplication.CreateBuilder(args);
// Site yalnızca bu bilgisayardan açılır (ASPNETCORE_URLS ile değiştirilebilir)
if (string.IsNullOrEmpty(builder.Configuration["urls"])) builder.WebHost.UseUrls("http://localhost:5080");

builder.Services.AddRazorPages();
builder.Services.AddSingleton(HtmlEncoder.Create(UnicodeRanges.All));   // Türkçe harfler sayfa kaynağında olduğu gibi yazılsın
builder.Services.Configure<Microsoft.AspNetCore.Mvc.CookieTempDataProviderOptions>(o => o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest);
builder.Services.AddMemoryCache();
builder.Services.AddHttpContextAccessor();
builder.Services.AddAntiforgery(o => { o.HeaderName = "X-CSRF"; o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; });
builder.Services.AddSingleton<EmailCodes>();
builder.Services.AddSingleton<LoginGuard>();
builder.Services.AddScoped<WebSession>();
builder.Services.AddHostedService<TripPreparer>();
builder.Services.AddPublicAccess();
// Sunucuda oturum anahtarları site klasörünün dışındaki özel klasörde durur; site uyuyup uyanınca kimsenin oturumu kapanmaz
if (PublicAccess.Hosted)
    builder.Services.AddDataProtection().SetApplicationName("BiletRota")
        .PersistKeysToFileSystem(Directory.CreateDirectory(Path.Combine(builder.Environment.ContentRootPath, "..", "private", "keys")));
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.Cookie.Name = "BiletRota";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;   // https üzerinden açılınca yalnızca https ile gider
    o.ExpireTimeSpan = TimeSpan.FromDays(7);
    o.SlidingExpiration = true;
});

var app = builder.Build();
app.UsePublicAccess();
app.UseExceptionHandler("/hata");
app.UseStatusCodePagesWithReExecute("/hata", "?kod={0}");
app.UseRateLimiter();
app.RequireHttpsForForms();
app.Use((http, next) =>
{
    var h = http.Response.Headers;
    h.ContentSecurityPolicy = "default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'; form-action 'self'; base-uri 'self'";
    h.XContentTypeOptions = "nosniff";
    h["Referrer-Policy"] = "same-origin";
    AppSettings.ReloadIfChanged();
    return next(http);
});
app.UseStaticFiles();
app.Use((http, next) =>
{
    // Sayfalar kişiye özel olabilir: aradaki sunucular (Netlify, Cloudflare) saklamasın. Şehir fotoğrafları kendi süresini yazar.
    http.Response.Headers.CacheControl = "private, no-store";
    return next(http);
});
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();
app.Run();
