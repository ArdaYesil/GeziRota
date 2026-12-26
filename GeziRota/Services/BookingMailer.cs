using System.Net;
using System.Text;
using GeziRota.Models;

namespace GeziRota.Services;

/// <summary>Satın alınan biletlerin ve iptal edilen seferlerin bilgilerini kullanıcının doğrulanmış e-posta adresine gönderir.</summary>
public sealed class BookingMailer(IMailSender mail, IBookingRepository bookings) : IBookingMailer
{
    /// <summary>Yalnızca doğrulanmış adrese gönderilir; örnek hesapların adresleri uydurma olabilir.</summary>
    public bool CanSend(User user) => mail.IsConfigured && user.EmailState == EmailState.Verified;

    public async Task SendAsync(User user, string code)
    {
        if (!CanSend(user)) return;
        var items = bookings.GetByUser(user.Id).Where(b => b.PackageCode == code || b.Pnr == code)
            .OrderBy(b => b.StartDate.Date).ThenBy(b => !b.IsTicket).ThenBy(b => b.StartDate).ToList();
        if (items.Count == 0) return;
        var subject = items.Any(b => b.IsTicket) ? "BiletRota biletin" : "BiletRota rezervasyonun";
        await mail.SendAsync(user.Email, $"{subject}: {code}", PlainText(user, "Satın alman tamamlandı.", code, items, Footer), Html(user, "Satın alman tamamlandı.", code, items, Footer));
    }

    public async Task SendCancelledAsync(User user, List<Booking> tickets)
    {
        if (!CanSend(user) || tickets.Count == 0) return;
        const string intro = "Aşağıdaki sefer iptal edildiği için biletin de iptal oldu. Bilet Ara sayfasından başka bir sefer seçebilirsin.";
        await mail.SendAsync(user.Email, $"BiletRota: {tickets[0].FromCity} - {tickets[0].ToCity} seferin iptal edildi",
            PlainText(user, intro, null, tickets, CancelFooter), Html(user, intro, null, tickets, CancelFooter));
    }

    /// <summary>Bir rezervasyonun e-postada görünen satırları (başlık, değer).</summary>
    private static List<(string Label, string Value)> Lines(Booking b)
    {
        var lines = new List<(string, string)> { ("PNR", b.Pnr) };
        if (b.IsTicket)
        {
            lines.Add(("Kalkış", $"{b.FromCity}, {b.StartDate:dd MMMM yyyy dddd, HH:mm}"));
            if (b.EndDate is { } arrive) lines.Add(("Varış", $"{b.ToCity}, {arrive:dd MMMM yyyy dddd, HH:mm}"));
            lines.Add(("Yolcu", $"{b.People} kişi"));
            if (b.Seats.Length > 0) lines.Add(("Koltuk", b.Seats));
        }
        else
        {
            lines.Add(("Giriş", $"{b.StartDate:dd MMMM yyyy dddd}"));
            if (b.EndDate is { } leave) lines.Add(("Çıkış", $"{leave:dd MMMM yyyy dddd}"));
            lines.Add(("Konaklama", $"{b.Detail}, {b.People} kişi"));
        }
        lines.Add(("Tutar", Money(b.TotalPrice)));
        return lines;
    }

    private static string Name(Booking b) => b.IsTicket ? $"{b.FromCity} → {b.ToCity} ({b.TripType}, {b.Company} {b.TripCode})" : b.Title;
    private static string Money(decimal v) => v == Math.Truncate(v) ? $"{v:#,##0} TL" : $"{v:#,##0.00} TL";
    private const string Footer = "Bu bir öğrenci projesidir: ödeme demodur, karttan para çekilmedi ve bu bilet gerçek bir yolculukta kullanılamaz.";
    private const string CancelFooter = "Bu bir öğrenci projesidir: ödeme demo olduğu için karttan para çekilmemişti, iade gerekmez.";

    private static string PlainText(User user, string intro, string? code, List<Booking> items, string footer)
    {
        var sb = new StringBuilder($"Merhaba {user.FullName},\n\n{intro}\n{(code == null ? "" : $"Rezervasyon kodun: {code}\n")}");
        foreach (var b in items)
        {
            sb.Append($"\n{Name(b)}\n");
            foreach (var (label, value) in Lines(b)) sb.Append($"  {label}: {value}\n");
        }
        return sb.Append($"\nToplam: {Money(items.Sum(b => b.TotalPrice))}\n\n{footer}\n\nBiletRota").ToString();
    }

    private static string Html(User user, string intro, string? code, List<Booking> items, string footer)
    {
        static string H(string s) => WebUtility.HtmlEncode(s);
        var sb = new StringBuilder("<div style=\"font-family:Segoe UI,Arial,sans-serif;max-width:560px;margin:0 auto;color:#1f2d33\">")
            .Append("<div style=\"background:#0a4a56;color:#ffffff;padding:18px 24px;font-size:20px;font-weight:bold\">✈ BiletRota</div>")
            .Append($"<div style=\"padding:20px 24px;border:1px solid #dfe6ea\"><p style=\"margin:0 0 12px\">Merhaba {H(user.FullName)},<br>{H(intro)}</p>")
            .Append(code == null ? "" : $"<div style=\"background:#e0f3f5;padding:12px 16px;text-align:center\">Rezervasyon kodun<br><b style=\"font-size:24px;color:#0a4a56\">{H(code)}</b></div>");
        foreach (var b in items)
        {
            sb.Append($"<h3 style=\"margin:22px 0 6px;font-size:16px\">{b.Icon} {H(Name(b))}</h3><table style=\"width:100%;border-collapse:collapse\">");
            foreach (var (label, value) in Lines(b))
                sb.Append($"<tr><td style=\"padding:6px 0;width:110px;color:#5c6b73;border-bottom:1px solid #edf1f3\">{label}</td><td style=\"padding:6px 0;border-bottom:1px solid #edf1f3\"><b>{H(value)}</b></td></tr>");
            sb.Append("</table>");
        }
        return sb.Append($"<p style=\"margin:20px 0 0;font-size:17px\"><b>Toplam: {Money(items.Sum(b => b.TotalPrice))}</b></p>")
            .Append($"<p style=\"margin:18px 0 0;font-size:12px;color:#5c6b73\">{footer}</p></div></div>").ToString();
    }
}
