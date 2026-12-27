using System.Data.Common;
using System.Net;
using GeziRota.Data;
using Microsoft.Data.SqlClient;

namespace GeziRota.Web;

/// <summary>
/// Site açılırken veritabanına ulaşılamazsa nedenini söyleyen sayfa. Şifre, sunucu adı ve hata ayrıntısı yazılmaz.
/// Yarım dakika sonra site kapanır; sunucu bir sonraki ziyarette onu yeniden başlatır, sorun geçtiyse normal açılır.
/// </summary>
public static class StartupProblem
{
    public static void Run(string[] args, Exception ex)
    {
        Console.Error.WriteLine(ex);   // ayrıntı yalnızca sunucunun günlüğünde
        var (reason, code) = Explain(ex);
        var app = WebApplication.CreateBuilder(args).Build();
        var html = $"""
            <!DOCTYPE html><html lang="tr"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width"><meta name="robots" content="noindex"><title>BiletRota kısa süre kapalı</title>
            <style>body{"{"}font:17px/1.6 "Segoe UI",sans-serif;background:#f0f6f6;color:#0b2b33;margin:0;padding:12vh 24px{"}"}main{"{"}max-width:560px;margin:auto{"}"}small{"{"}color:#4b666d{"}"}</style></head>
            <body><main><h1>BiletRota şu an açılamıyor</h1><p>{WebUtility.HtmlEncode(reason)}</p><p>Yarım dakika sonra sayfayı yenile.</p><small>Kod: {code}</small></main></body></html>
            """;
        app.Run(http =>
        {
            http.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            http.Response.ContentType = "text/html; charset=utf-8";
            http.Response.Headers.CacheControl = "no-store";
            return http.Response.WriteAsync(html);
        });
        _ = Task.Delay(TimeSpan.FromSeconds(30)).ContinueWith(_ => app.Lifetime.StopApplication());
        app.Run();
    }

    private static (string reason, string code) Explain(Exception ex) => ex switch
    {
        SqlException { Number: 18456 } => ("Veritabanı kullanıcı adını ya da şifreyi kabul etmedi.", "VT-SIFRE"),
        SqlException { Number: 4060 } => ("Veritabanı adı bulunamadı.", "VT-AD"),
        DbException => ("Veritabanına ulaşılamadı.", $"VT-BAGLANTI-{(ex as SqlException)?.Number}"),
        InvalidOperationException when !Database.HasServerSetting => ("Veritabanı ayarı bulunamadı.", "VT-AYAR-YOK"),
        InvalidOperationException => ("Veritabanı ayarı hatalı ya da veritabanı boş.", "VT-AYAR"),
        _ => ("Site başlatılamadı.", ex.GetType().Name)
    };
}
