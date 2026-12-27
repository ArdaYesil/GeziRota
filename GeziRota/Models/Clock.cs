namespace GeziRota;

/// <summary>Türkiye saati. Site başka ülkedeki bir sunucuda çalışsa da kalkış saatleri ve "bugün" Türkiye'ye göre belirlenir.</summary>
public static class Clock
{
    private static readonly TimeZoneInfo Turkey = TimeZoneInfo.FindSystemTimeZoneById("Turkey Standard Time");

    public static DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Turkey);
    public static DateTime Today => Now.Date;
}
