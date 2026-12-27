using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using GeziRota.Data;
using GeziRota.Models;
using GeziRota.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace GeziRota.Web;

/// <summary>
/// Bir ziyaretçinin oturumu; her istekte yeniden kurulur. Çerezde yalnızca kullanıcı numarası ve şifre damgası durur,
/// ad ve yetki veritabanından okunur. Şifre değişirse (masaüstünden de) damga tutmaz ve oturum kapanır.
/// </summary>
public sealed class WebSession
{
    private const string StampClaim = "damga";
    private readonly HttpContext _http;
    private readonly UserRepository _users = new();

    public WebSession(IHttpContextAccessor http, EmailCodes codes, LoginGuard guard)
    {
        _http = http.HttpContext!;
        Auth = new AuthService(_users, AppServices.Mail, codes, guard);

        if (int.TryParse(_http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            && _http.User.FindFirstValue(StampClaim) == Stamp(id) && _users.FindById(id) is { } user)
            Auth.Resume(user);

        // Uçuş ve otobüs servislerinin istek hakkı az: internetten gelen misafirler ve arama robotları yeni sorgu başlatamaz,
        // kayıtlı seferleri görür. LastNotice aramaya özel olduğu için sefer deposu da isteğe özeldir.
        var live = !_http.IsPublic() || User is { EmailState: not EmailState.Unverified };
        Trips = new TripRepository(AppServices.Cities, live ? AppServices.Flights : null, live ? AppServices.Buses : null);
        Admin = new AdminService(Auth, Trips, AppServices.Bookings, _users, AppServices.Mail, AppServices.BookingMail);
    }

    public AuthService Auth { get; }
    public ITripRepository Trips { get; }
    public IAdminService Admin { get; }
    public User? User => Auth.CurrentUser;

    private string? Stamp(int userId) => _users.GetPassword(userId) is { } p
        ? Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(p.Hash)))[..24] : null;

    /// <summary>Giriş yapan (ya da şifresini değiştiren) kullanıcının çerezini yazar.</summary>
    public Task SignInAsync() => _http.SignInAsync(new ClaimsPrincipal(new ClaimsIdentity(
        [new Claim(ClaimTypes.NameIdentifier, User!.Id.ToString()), new Claim(StampClaim, Stamp(User.Id)!)],
        CookieAuthenticationDefaults.AuthenticationScheme)), new AuthenticationProperties { IsPersistent = true });

    public Task SignOutAsync()
    {
        Auth.Logout();
        return _http.SignOutAsync();
    }
}
