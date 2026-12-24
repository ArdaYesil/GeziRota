using System.Security.Cryptography;

namespace GeziRota.Services;

public enum CardBrand { Unknown, Visa, Mastercard, Troy, Amex }

/// <summary>Ödeme formunda hatanın ait olduğu alan.</summary>
public enum PaymentField { None, Holder, Number, Expiry, Cvv }

/// <summary>Ödeme sırasında girilen kart bilgisi. Hiçbir yere kaydedilmez, yalnızca doğrulamada kullanılır.</summary>
public sealed record CardInfo(string Holder, string Number, string Expiry, string Cvv);

public sealed record PaymentResult(bool Success, string? Error, PaymentField Field, string? Reference, string? MaskedCard)
{
    public static PaymentResult Fail(PaymentField field, string error) => new(false, error, field, null, null);
}

/// <summary>Bir taksit seçeneği. Taksit sayısı arttıkça taksit bedeli de artar.</summary>
public sealed record InstallmentPlan(int Count, decimal RatePercent, decimal Monthly, decimal Total, decimal Fee)
{
    /// <summary>Taksit sayısı ve toplam tutara eklenen bedel (yüzde).</summary>
    private static readonly (int count, decimal rate)[] Rates = [(1, 0m), (2, 2m), (3, 3m), (6, 7m), (9, 11m), (12, 15m)];

    /// <summary>
    /// Tutar için bütün seçenekler. Aylık tutar kuruşa yukarı yuvarlanır, toplam aylık × taksit sayısıdır;
    /// böylece ekrandaki tutarlar her zaman birbirini tutar. Örnek: 10.000 ₺, 2 taksit → 2 × 5.100 = 10.200 ₺.
    /// </summary>
    public static List<InstallmentPlan> For(decimal amount) => Rates.Select(r =>
    {
        if (r.count == 1) return new InstallmentPlan(1, 0, amount, amount, 0);
        var monthly = Math.Ceiling(amount * (1 + r.rate / 100) / r.count * 100) / 100;
        var total = monthly * r.count;
        return new InstallmentPlan(r.count, r.rate, monthly, total, total - amount);
    }).ToList();

    private static string Money(decimal v) => v == Math.Truncate(v) ? $"{v:#,##0} ₺" : $"{v:#,##0.00} ₺";

    public string Name => Count == 1 ? "Tek çekim" : $"{Count} taksit";
    public override string ToString() => Count == 1
        ? $"Tek çekim · {Money(Total)}"
        : $"{Count} taksit · {Count} × {Money(Monthly)} = {Money(Total)}";
}

/// <summary>Ödeme alma sözleşmesi. Şu an yalnızca demo uygulaması var; gerçek bir ödeme kuruluşu aynı arayüzle eklenebilir.</summary>
public interface IPaymentService
{
    PaymentResult Pay(CardInfo card, decimal amount);
}

/// <summary>Kart numarası, son kullanma tarihi ve CVV kuralları.</summary>
public static class CardValidator
{
    public static string Digits(string? s) => new((s ?? "").Where(char.IsDigit).ToArray());

    /// <summary>Kartın türü, numaranın ilk hanelerinden anlaşılır.</summary>
    public static CardBrand BrandOf(string number)
    {
        var d = Digits(number);
        if (d.StartsWith("34") || d.StartsWith("37")) return CardBrand.Amex;
        if (d.StartsWith("9792") || d.StartsWith("65")) return CardBrand.Troy;
        if (d.StartsWith('4')) return CardBrand.Visa;
        if (d.Length >= 2 && int.Parse(d[..2]) is >= 51 and <= 55) return CardBrand.Mastercard;
        if (d.Length >= 4 && int.Parse(d[..4]) is >= 2221 and <= 2720) return CardBrand.Mastercard;
        return CardBrand.Unknown;
    }

    public static int LengthOf(CardBrand brand) => brand == CardBrand.Amex ? 15 : 16;
    /// <summary>Güvenlik kodu bütün kartlarda 3 hane olarak alınır.</summary>
    public const int CvvLength = 3;

    /// <summary>Luhn algoritması: kart numarasının son hanesi, diğer hanelerden hesaplanan kontrol hanesidir.</summary>
    public static bool Luhn(string number)
    {
        var d = Digits(number);
        if (d.Length < 12) return false;
        int sum = 0;
        for (int i = 0; i < d.Length; i++)
        {
            int n = d[d.Length - 1 - i] - '0';
            if (i % 2 == 1) { n *= 2; if (n > 9) n -= 9; }
            sum += n;
        }
        return sum % 10 == 0;
    }

    /// <summary>"4111111111111111" → "4111 1111 1111 1111" (Amex: 4-6-5).</summary>
    public static string Format(string number) => Group(Digits(number), BrandOf(number));

    /// <summary>Fazla haneleri atar: Amex 15, diğer kartlar 16 hane.</summary>
    public static string Limit(string number)
    {
        var d = Digits(number);
        return d[..Math.Min(d.Length, LengthOf(BrandOf(d)))];
    }

    /// <summary>
    /// Yalnızca ilk 4 ve son 4 hane görünür: "4111 •••• •••• 1111".
    /// Henüz yazılmamış haneler "·" ile gösterilir.
    /// </summary>
    public static string MaskMiddle(string number)
    {
        var d = Limit(number);
        var brand = BrandOf(d);
        int len = LengthOf(brand);
        var chars = Enumerable.Range(0, len).Select(i => i >= d.Length ? '·' : i < 4 || i >= len - 4 ? d[i] : '•');
        return Group(new string(chars.ToArray()), brand);
    }

    /// <summary>
    /// Son kullanma tarihini yazarken biçimlendirir; ilk değer ay, ikincisi yıldır.
    /// "8" → "08/" (83. ay olamaz), "831" → "08/31", "1234" → "12/34", "131" → "01/31".
    /// </summary>
    public static string FormatExpiry(string typed)
    {
        var d = Digits(typed);
        if (d.Length == 0) return "";
        if (d[0] > '1' || (d[0] == '1' && d.Length > 1 && d[1] > '2')) d = "0" + d;   // tek haneli ay
        if (d.Length == 1) return d;
        if (d.StartsWith("00")) return "0";                                          // 0. ay yok
        var year = d[2..];
        if (year.Length >= 4 && year.StartsWith("20")) year = year[2..];              // "08/2031" yapıştırılırsa
        return d[..2] + "/" + year[..Math.Min(2, year.Length)];
    }

    /// <summary>
    /// Alandan çıkınca eksik kalan tarihi yorumlar: "12/7" (1, 2, 7) → "01/27".
    /// Sonuç geçmiş bir yıl oluyorsa dokunmaz.
    /// </summary>
    public static string CompleteExpiry(string text, DateTime today)
    {
        var d = Digits(text);
        if (d.Length != 3 || d[0] != '1') return text;
        return 2000 + int.Parse(d[1..]) >= today.Year ? $"01/{d[1..]}" : text;
    }

    private static string Group(string d, CardBrand brand)
    {
        int[] groups = brand == CardBrand.Amex ? [4, 6, 5] : [4, 4, 4, 4, 3];
        var parts = new List<string>();
        int pos = 0;
        foreach (var g in groups)
        {
            if (pos >= d.Length) break;
            parts.Add(d.Substring(pos, Math.Min(g, d.Length - pos)));
            pos += g;
        }
        return string.Join(" ", parts);
    }

    /// <summary>Yalnızca son 4 hane görünür: "Visa •••• 1111".</summary>
    public static string Mask(string number)
    {
        var d = Digits(number);
        return $"{BrandOf(d)} •••• {(d.Length >= 4 ? d[^4..] : d)}";
    }

    /// <summary>Alanları sırayla doğrular; ilk hatayı ve alanını döndürür, sorun yoksa (None, null).</summary>
    public static (PaymentField field, string? error) Validate(CardInfo card, DateTime today)
    {
        var holder = card.Holder.Trim();
        if (holder.Length == 0) return (PaymentField.Holder, "Kartın üzerindeki adı yaz.");
        if (holder.Length < 5 || !holder.Contains(' ') || holder.Any(char.IsDigit))
            return (PaymentField.Holder, "Ad ve soyadı kartta yazdığı gibi yaz (rakam olmadan).");

        var number = Digits(card.Number);
        var brand = BrandOf(number);
        if (number.Length == 0) return (PaymentField.Number, "Kart numarasını yaz.");
        if (brand == CardBrand.Unknown) return (PaymentField.Number, "Bu kart türü desteklenmiyor. Visa, Mastercard, Troy ya da American Express kullan.");
        if (number.Length != LengthOf(brand)) return (PaymentField.Number, $"{brand} kart numarası {LengthOf(brand)} haneli olmalı.");
        if (!Luhn(number)) return (PaymentField.Number, "Kart numarası geçersiz. Rakamları kontrol et.");

        var exp = Digits(card.Expiry);
        if (exp.Length != 4) return (PaymentField.Expiry, "Son kullanma tarihini AA/YY biçiminde yaz (örnek: 08/28).");
        int month = int.Parse(exp[..2]), year = 2000 + int.Parse(exp[2..]);
        if (month is < 1 or > 12) return (PaymentField.Expiry, "Ay 01 ile 12 arasında olmalı.");
        var lastDay = new DateTime(year, month, 1).AddMonths(1).AddDays(-1);
        if (lastDay < today.Date) return (PaymentField.Expiry, "Kartın süresi dolmuş.");
        if (year > today.Year + 20) return (PaymentField.Expiry, "Son kullanma yılı geçerli görünmüyor.");

        var cvv = Digits(card.Cvv);
        if (cvv.Length != CvvLength || cvv.Length != card.Cvv.Trim().Length)
            return (PaymentField.Cvv, $"Güvenlik kodu (CVV) {CvvLength} haneli olmalı; kartın arkasında yazar.");

        return (PaymentField.None, null);
    }
}

/// <summary>
/// Demo ödeme: kart bilgilerini doğrular ama gerçek ödeme almaz ve kart bilgisini hiçbir yere kaydetmez.
/// Başarılı ödemede bir ödeme referansı ve maskelenmiş kart ("Visa •••• 1111") döner.
/// </summary>
public sealed class DemoPaymentService : IPaymentService
{
    public PaymentResult Pay(CardInfo card, decimal amount)
    {
        if (amount <= 0) return PaymentResult.Fail(PaymentField.None, "Ödenecek tutar yok.");
        var (field, error) = CardValidator.Validate(card, DateTime.Today);
        if (error != null) return PaymentResult.Fail(field, error);
        var reference = "ODM-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(4));
        return new PaymentResult(true, null, PaymentField.None, reference, CardValidator.Mask(card.Number));
    }
}
