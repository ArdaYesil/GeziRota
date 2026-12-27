using System.Security.Cryptography;
using System.Text;

namespace GeziRota.Services;

/// <summary>
/// E-postayla gönderilen 6 haneli tek kullanımlık kodlar. Kodlar yalnızca bellekte tutulur:
/// 10 dakika geçerlidir, 5 yanlış denemede iptal olur, uygulama kapanınca silinir.
/// </summary>
public sealed class EmailCodes(TimeProvider? clock = null)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan ResendWait = TimeSpan.FromSeconds(60);
    private const int MaxAttempts = 5, MaxPerHour = 5;

    private sealed class Entry
    {
        public required string Code { get; init; }
        public required DateTimeOffset SentAt { get; init; }
        public int Attempts { get; set; }
    }

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    // Web sitesinde istekler aynı anda gelebildiği için sözlüklere yalnızca bu kilitle erişilir
    private readonly Lock _gate = new();
    private readonly Dictionary<(CodePurpose, string), Entry> _codes = [];
    private readonly Dictionary<string, List<DateTimeOffset>> _sent = [];

    private static string Key(string email) => email.Trim().ToLowerInvariant();

    /// <summary>Kullanıcının elinde, en az 2 dakika daha geçerli bir kod var mı?</summary>
    public bool IsPending(CodePurpose purpose, string email)
    {
        lock (_gate)
            return _codes.TryGetValue((purpose, Key(email)), out var e) && _clock.GetUtcNow() - e.SentAt < Lifetime - TimeSpan.FromMinutes(2);
    }

    private int WaitSeconds(CodePurpose purpose, string email) =>
        _codes.TryGetValue((purpose, Key(email)), out var e)
            ? Math.Max(0, (int)Math.Ceiling((e.SentAt + ResendWait - _clock.GetUtcNow()).TotalSeconds)) : 0;

    /// <summary>Yeni kod üretir (eskisi geçersiz olur). Çok sık istenirse null döner ve nedenini yazar.</summary>
    public string? Create(CodePurpose purpose, string email, out string error)
    {
        error = "";
        using var _ = _gate.EnterScope();
        var now = _clock.GetUtcNow();
        if (WaitSeconds(purpose, email) is > 0 and var wait) { error = $"Yeni kod istemek için {wait} saniye bekle."; return null; }

        if (!_sent.TryGetValue(Key(email), out var times)) _sent[Key(email)] = times = [];
        times.RemoveAll(t => now - t > TimeSpan.FromHours(1));
        if (times.Count >= MaxPerHour) { error = "Bu adres için çok fazla kod istendi. Bir saat sonra yeniden dene."; return null; }

        times.Add(now);
        var code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");
        _codes[(purpose, Key(email))] = new Entry { Code = code, SentAt = now };
        return code;
    }

    /// <summary>E-posta gönderilemediyse kodu geri alır; kullanıcı beklemeden yeniden deneyebilir.</summary>
    public void Cancel(CodePurpose purpose, string email)
    {
        using var _ = _gate.EnterScope();
        _codes.Remove((purpose, Key(email)));
        if (_sent.TryGetValue(Key(email), out var times) && times.Count > 0) times.RemoveAt(times.Count - 1);
    }

    /// <summary>Kod doğruysa true döner ve kodu siler (ikinci kez kullanılamaz).</summary>
    public bool Verify(CodePurpose purpose, string email, string? code)
    {
        using var _ = _gate.EnterScope();
        var key = (purpose, Key(email));
        if (!_codes.TryGetValue(key, out var entry)) return false;
        if (_clock.GetUtcNow() - entry.SentAt > Lifetime) { _codes.Remove(key); return false; }

        var typed = string.Concat((code ?? "").Where(char.IsAsciiDigit));   // "123 456" de kabul edilir
        if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(typed), Encoding.ASCII.GetBytes(entry.Code)))
        {
            _codes.Remove(key);
            return true;
        }
        if (++entry.Attempts >= MaxAttempts) _codes.Remove(key);
        return false;
    }
}
