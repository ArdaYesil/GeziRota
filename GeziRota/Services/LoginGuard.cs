namespace GeziRota.Services;

/// <summary>
/// Arka arkaya yanlış şifre denemelerini yavaşlatır: 5 yanlıştan sonra 1 dakika beklenir, her yeni yanlışta süre
/// iki katına çıkar (en çok 15 dakika). Kayıtlı olmayan adres de aynı sayılır, adresin varlığı belli olmaz.
/// Sayaç yalnızca bellektedir. Web sitesinde aynı anda birden çok istek geldiği için erişim kilitlidir.
/// </summary>
public sealed class LoginGuard(TimeProvider? clock = null)
{
    public const int FreeAttempts = 5;
    private static readonly TimeSpan MaxWait = TimeSpan.FromMinutes(15);

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly Dictionary<string, (int Failures, DateTimeOffset Until)> _entries = new();

    private static string Key(string email) => email.Trim().ToLowerInvariant();

    /// <summary>Yeni deneme için beklenecek saniye; beklemek gerekmiyorsa 0.</summary>
    public int WaitSeconds(string email)
    {
        lock (_entries)
            return _entries.TryGetValue(Key(email), out var e) ? Math.Max(0, (int)Math.Ceiling((e.Until - _clock.GetUtcNow()).TotalSeconds)) : 0;
    }

    public void Failed(string email)
    {
        lock (_entries)
        {
            var failures = _entries.GetValueOrDefault(Key(email)).Failures + 1;
            var wait = failures < FreeAttempts ? TimeSpan.Zero : TimeSpan.FromMinutes(Math.Min(MaxWait.TotalMinutes, Math.Pow(2, Math.Min(failures - FreeAttempts, 10))));
            _entries[Key(email)] = (failures, _clock.GetUtcNow() + wait);
        }
    }

    public void Reset(string email)
    {
        lock (_entries) _entries.Remove(Key(email));
    }
}
