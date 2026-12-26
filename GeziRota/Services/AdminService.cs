using System.Security.Cryptography;
using GeziRota.Models;

namespace GeziRota.Services;

/// <summary>
/// Admin işlemleri. Veritabanı işini repository'ler yapar; bu sınıf yalnızca yetkiyi ve
/// iş kurallarını (fiyat sınırı, kendi yetkisini kaldıramama vb.) denetler.
/// </summary>
public sealed class AdminService(IAuthService auth, ITripRepository trips, IBookingRepository bookings, IUserRepository users) : IAdminService
{
    public const decimal MaxPrice = 1_000_000m;

    public bool IsAdmin => auth.CurrentUser?.IsAdmin == true;

    private void RequireAdmin()
    {
        if (!IsAdmin) throw new UnauthorizedAccessException("Bu işlem için admin yetkisi gerekir.");
    }

    public AdminStats GetStats()
    {
        RequireAdmin();
        var all = bookings.GetAll();
        var active = all.Where(b => !b.IsCancelled).ToList();
        return new AdminStats(users.GetAll().Count, active.Count, active.Sum(b => b.TotalPrice),
            active.Count(b => b.IsTicket && b.IsUpcoming), trips.CountCancelled());
    }

    public List<Trip> SearchTrips(int? fromId, int? toId, DateTime? day, string? type)
    {
        RequireAdmin();
        // Güzergâh ve gün belliyse o günün seferleri henüz hazırlanmamış olabilir: önce hazırlat
        if (fromId is { } f && toId is { } t && day is { } d && f != t) trips.Search(f, t, d);
        return trips.AdminSearch(fromId, toId, day, type);
    }

    public void UpdatePrice(int tripId, decimal price)
    {
        RequireAdmin();
        if (price <= 0 || price > MaxPrice)
            throw new ArgumentOutOfRangeException(nameof(price), $"Fiyat 1 ile {MaxPrice:#,##0} ₺ arasında olmalı.");
        trips.UpdatePrice(tripId, Math.Round(price));
    }

    public int CancelTrip(int tripId)
    {
        RequireAdmin();
        return trips.CancelTrip(tripId);
    }

    public List<Booking> GetAllBookings()
    {
        RequireAdmin();
        return bookings.GetAll();
    }

    public void CancelBooking(int bookingId)
    {
        RequireAdmin();
        bookings.CancelAny(bookingId);
    }

    public List<User> GetUsers()
    {
        RequireAdmin();
        return users.GetAll();
    }

    public void SetAdmin(int userId, bool isAdmin)
    {
        RequireAdmin();
        if (!isAdmin && userId == auth.CurrentUser!.Id)
            throw new InvalidOperationException("Kendi admin yetkini kaldıramazsın (panelde admin kalmayabilir).");
        users.SetAdmin(userId, isAdmin);
    }

    public string ResetPassword(int userId)
    {
        RequireAdmin();
        if (userId == auth.CurrentUser!.Id)
            throw new InvalidOperationException("Kendi şifreni Hesabım sayfasından değiştirebilirsin.");
        if (users.GetPassword(userId) == null) throw new InvalidOperationException("Kullanıcı bulunamadı.");
        var password = NewTemporaryPassword();
        users.UpdatePassword(userId, PasswordHash.Create(password));
        return password;
    }

    public void SaveApiKeys(string? gemini, string? flight, string? bus)
    {
        RequireAdmin();
        var s = AppSettings.Current;
        s.ApiKey = gemini?.Trim() ?? s.ApiKey;
        s.FlightApiKey = flight?.Trim() ?? s.FlightApiKey;
        s.BusApiKey = bus?.Trim() ?? s.BusApiKey;
        s.Save();
    }

    /// <summary>Şifre kurallarına uyan (harf + rakam) 10 karakter; karışan karakterler (0/O, 1/l) kullanılmaz.</summary>
    private static string NewTemporaryPassword()
    {
        string password;
        do password = RandomNumberGenerator.GetString("abcdefghjkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789", 10);
        while (!password.Any(char.IsLetter) || !password.Any(char.IsDigit));
        return password;
    }
}
