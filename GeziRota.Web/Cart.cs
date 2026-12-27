using GeziRota.Models;
using GeziRota.Services;
using Microsoft.AspNetCore.Mvc;

namespace GeziRota.Web;

/// <summary>
/// Sepet adres satırında yalnızca numaralarla taşınır (gidiş, dönüş, otel). Fiyat, saat ve boş yer her istekte
/// veritabanından okunur; adres değiştirilerek fiyat değiştirilemez.
/// </summary>
public sealed class Cart
{
    [FromQuery(Name = "gidis")] public int? Outbound { get; set; }
    [FromQuery(Name = "donus")] public int? Inbound { get; set; }
    [FromQuery(Name = "otel")] public int? Hotel { get; set; }
    [FromQuery(Name = "sehir")] public int? City { get; set; }
    [FromQuery(Name = "giris")] public DateTime? CheckIn { get; set; }
    [FromQuery(Name = "cikis")] public DateTime? CheckOut { get; set; }
    [FromQuery(Name = "kisi")] public int People { get; set; } = 1;

    public static string Url(Trip? outbound, Trip? inbound, Hotel? hotel, DateTime checkIn, DateTime checkOut, int people)
    {
        var parts = new List<string>();
        if (outbound != null) parts.Add($"gidis={outbound.Id}");
        if (inbound != null) parts.Add($"donus={inbound.Id}");
        if (hotel != null) parts.Add($"otel={hotel.Id}&sehir={hotel.CityId}&giris={checkIn:yyyy-MM-dd}&cikis={checkOut:yyyy-MM-dd}");
        return "/satin-al?" + string.Join("&", parts) + $"&kisi={people}";
    }

    /// <summary>Kalemleri veritabanından kurar; satın alınamayacak bir şey varsa nedenini döndürür.</summary>
    public (List<CartItem> items, string? error) Load(ITripRepository trips)
    {
        var items = new List<CartItem>();
        if (People is < TripRequest.MinPeople or > TripRequest.MaxPeople) return (items, "Kişi sayısı 1 ile 9 arasında olmalı.");

        foreach (var (id, direction) in new[] { (Outbound, "Gidiş"), (Inbound, "Dönüş") })
        {
            if (id == null) continue;
            var trip = trips.GetById(id.Value);
            if (trip == null || trip.IsCancelled) return (items, "Seçtiğin sefer artık satışta değil. Başka bir sefer seç.");
            if (trip.DepartTime <= Clock.Now) return (items, $"{trip.Code} seferi kalktı. Başka bir sefer seç.");
            if (trip.FreeSeats < People) return (items, $"{trip.Code} seferinde {People} kişilik boş yer kalmadı.");
            trip.Direction = direction;
            items.Add(new CartItem { Trip = trip, People = People });
        }
        if (items is [var first, var second] && second.Trip!.DepartTime < first.Trip!.ArriveTime)
            return ([], $"Dönüş seferi, gidiş seferi {first.Trip.ArriveTime:dd MMM HH:mm} saatinde varmadan kalkıyor. Daha geç bir dönüş seç.");

        if (Hotel != null)
        {
            if (CheckIn is not { } from || CheckOut is not { } to || Dates.StayError(from, to) != null)
                return (items, "Otel için geçerli giriş ve çıkış tarihleri seç.");
            var hotel = AppServices.Hotels.Search(City ?? 0, from.Date, to.Date, People).FirstOrDefault(h => h.Id == Hotel);
            if (hotel == null) return (items, "Bu otelde seçtiğin tarihlerde yeterli boş oda kalmadı.");
            items.Add(new CartItem { Hotel = hotel, CheckIn = from.Date, CheckOut = to.Date, People = People });
        }
        return items.Count == 0 ? (items, "Sepetin boş. Önce bir bilet ya da otel seç.") : (items, null);
    }
}

/// <summary>Adres satırından gelen tarihlerin sınırları.</summary>
public static class Dates
{
    public static DateTime Max => Clock.Today.AddYears(1);

    public static DateTime Clamp(DateTime? value, DateTime fallback)
    {
        var d = (value ?? fallback).Date;
        return d < Clock.Today ? Clock.Today : d > Max ? Max : d;
    }

    public static string? StayError(DateTime from, DateTime to) =>
        from.Date < Clock.Today ? "Giriş tarihi geçmişte kalmış."
        : to.Date <= from.Date ? "Çıkış tarihi girişten sonra olmalı."
        : (to.Date - from.Date).Days > 30 ? "En fazla 30 gece seçebilirsin."
        : from.Date > Max ? "En fazla bir yıl sonrası için rezervasyon yapılabilir." : null;
}
