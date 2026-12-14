using System.Globalization;
using DevExpress.AIIntegration;
using DevExpress.LookAndFeel;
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
        DevExpress.Skins.SkinManager.EnableFormSkins();
        DevExpress.UserSkins.BonusSkins.Register();
        UserLookAndFeel.Default.SetSkinStyle(SkinStyle.WXI);

        // Veritabanı + repository ve servis nesneleri
        AppServices.Initialize();

        // Gömülü AI: DevExpress AI bileşenleri (AIChatControl) Claude'u kullanır
        AIExtensionsContainerDesktop.Default.RegisterChatClient(AiService.CreateChatClient());

        Application.Run(new MainForm());
    }
}
