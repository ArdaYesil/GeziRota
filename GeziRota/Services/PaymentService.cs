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
    public static int CvvLengthOf(CardBrand brand) => brand == CardBrand.Amex ? 4 : 3;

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
    public static string Format(string number)
    {
        var d = Digits(number);
        int[] groups = BrandOf(d) == CardBrand.Amex ? [4, 6, 5] : [4, 4, 4, 4, 3];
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
        if (cvv.Length != CvvLengthOf(brand) || cvv.Length != card.Cvv.Trim().Length)
            return (PaymentField.Cvv, $"Güvenlik kodu (CVV) {CvvLengthOf(brand)} haneli olmalı; kartın arkasında yazar.");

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
