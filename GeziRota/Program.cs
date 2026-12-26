using System.Globalization;
using DevExpress.AIIntegration;
using GeziRota.Services;
using GeziRota.UI;

namespace GeziRota;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        var tr = new CultureInfo("tr-TR");
        CultureInfo.DefaultThreadCurrentCulture = tr;
        CultureInfo.DefaultThreadCurrentUICulture = tr;
        Thread.CurrentThread.CurrentCulture = tr;
        Thread.CurrentThread.CurrentUICulture = tr;

        ApplicationConfiguration.Initialize();
        // Tema: WXI + turkuaz/mercan renk paleti (UI/Theme.cs)
        Theme.Apply();

        // Veritabanı + repository ve servis nesneleri
        AppServices.Initialize();

        // Gömülü AI: DevExpress AI bileşenleri (AIChatControl) Gemini'yi kullanır
        AIExtensionsContainerDesktop.Default.RegisterChatClient(AiService.CreateChatClient());

        Application.Run(new MainForm());
    }
}
