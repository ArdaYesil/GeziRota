using System.Security.Cryptography;
using GeziRota.Data;
using GeziRota.Models;

namespace GeziRota.Services;

/// <summary>
/// Admin işlemleri. Veritabanı işini repository'ler yapar; bu sınıf yalnızca yetkiyi ve
/// iş kurallarını (fiyat sınırı, kendi yetkisini kaldıramama vb.) denetler.
/// </summary>
public sealed class AdminService(IAuthService auth, ITripRepository trips, IBookingRepository bookings, IUserRepository users, IMailSender mail, IBookingMailer bookingMail) : IAdminService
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

    public List<Booking> CancelTrip(int tripId)
    {
        RequireAdmin();
        var ids = trips.CancelTrip(tripId).ToHashSet();
        return ids.Count == 0 ? [] : bookings.GetAll().Where(b => ids.Contains(b.Id)).ToList();
    }

    public async Task<CancelNotice> NotifyCancelledAsync(List<Booking> tickets)
    {
        RequireAdmin();
        int sent = 0, failed = 0, skipped = 0;
        // Aynı seferde birden çok bileti olan yolcuya tek e-posta gider
        foreach (var group in tickets.GroupBy(t => t.UserId))
        {
            var first = group.First();
            var user = new User { Id = first.UserId, FullName = first.UserName, Email = first.UserEmail, EmailState = first.UserEmailState };
            if (!bookingMail.CanSend(user)) { skipped++; continue; }
            try { await bookingMail.SendCancelledAsync(user, group.ToList()); sent++; }
            catch (MailSendException) { failed++; }
        }
        return new CancelNotice(sent, failed, skipped);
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

    public void SaveMailAccount(string address, string? appPassword)
    {
        RequireAdmin();
        var s = AppSettings.Current;
        address = address.Trim();
        // Google şifreyi dörtlü gruplar hâlinde gösterir; boşluklar şifreye dahil değildir
        var password = appPassword == null ? null : string.Concat(appPassword.Where(c => !char.IsWhiteSpace(c)));
        if (address.Length == 0) password = "";
        else
        {
            if (!AuthService.IsValidEmail(address)) throw new InvalidOperationException("Gmail adresi geçerli görünmüyor (örnek: ad@gmail.com).");
            if (string.IsNullOrEmpty(password))
            {
                if (s.MailPassword.Length == 0 || !address.Equals(s.MailAddress, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Bu adresin 16 haneli uygulama şifresini de yapıştır.");
                password = s.MailPassword;
            }
            else if (password.Length != 16)
                throw new InvalidOperationException("Uygulama şifresi 16 harften oluşur. Gmail'in normal şifresini değil, Google'ın verdiği uygulama şifresini yapıştır.");
        }
        (s.MailAddress, s.MailPassword) = (address, password);
        s.Save();
    }

    public async Task<int?> ConnectDatabaseAsync(string connectionString)
    {
        RequireAdmin();
        var copied = await Task.Run(() => Database.MoveTo(connectionString));
        AppSettings.Current.DatabaseConnection = connectionString.Trim();
        AppSettings.Current.Save();
        return copied;
    }

    public void DisconnectDatabase()
    {
        RequireAdmin();
        AppSettings.Current.DatabaseConnection = "";
        AppSettings.Current.Save();
    }

    public async Task<string> SendTestMailAsync()
    {
        RequireAdmin();
        var address = AppSettings.Current.MailAddress;
        await mail.SendAsync(address, "BiletRota deneme e-postası",
            "Merhaba,\n\nBu bir deneme e-postasıdır. Bunu okuyorsan BiletRota doğrulama kodlarını gönderebiliyor demektir.\n\nBiletRota");
        return address;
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
