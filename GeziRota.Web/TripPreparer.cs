using System.Data.Common;
using GeziRota.Services;

namespace GeziRota.Web;

/// <summary>Site açıkken arka planda her şehrin önümüzdeki günlerdeki seferlerini hazır tutar; sayfaları bekletmez.</summary>
public sealed class TripPreparer(ILogger<TripPreparer> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try { await Task.Run(() => AppServices.Trips.PrepareDepartures(), stop); }
            catch (DbException ex) { log.LogWarning("Seferler hazırlanamadı, bir saat sonra yeniden denenecek. ({Type})", ex.GetType().Name); }
        }
        while (await timer.WaitForNextTickAsync(stop));
    }
}
