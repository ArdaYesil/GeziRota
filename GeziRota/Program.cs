using System.Data.Common;
using System.Globalization;
using DevExpress.AIIntegration;
using GeziRota.Data;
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
        if (!OpenDatabase()) return;

        // Kullanım sırasında veritabanına ulaşılamazsa uygulama kapanmaz, ne olduğu söylenir
        Application.ThreadException += (_, e) =>
        {
            if (e.Exception is DbException db) Ui.Warn(Form.ActiveForm, Database.Explain(db));
            else if (new ThreadExceptionDialog(e.Exception).ShowDialog() == DialogResult.Abort) Application.Exit();
        };

        // Gömülü AI: DevExpress AI bileşenleri (AIChatControl) Gemini'yi kullanır
        AIExtensionsContainerDesktop.Default.RegisterChatClient(AiService.CreateChatClient());

        Application.Run(new MainForm());
    }

    /// <summary>Veritabanını ve servisleri hazırlar; online veritabanı açılmazsa kullanıcıya sorar.</summary>
    private static bool OpenDatabase()
    {
        while (true)
        {
            string problem;
            try { AppServices.Initialize(); return true; }
            catch (DbException ex) when (Database.IsOnline) { problem = Database.Explain(ex); }
            catch (InvalidOperationException ex) when (Database.IsOnline) { problem = ex.Message; }

            TaskDialogButton retry = new("Yeniden dene"), local = new("Yerel dosyayla aç"), close = new("Kapat");
            var choice = TaskDialog.ShowDialog(new TaskDialogPage
            {
                Caption = "BiletRota", Heading = "Online veritabanı açılamadı", Icon = TaskDialogIcon.Warning, AllowCancel = true,
                Text = problem + "\n\nYerel dosyada online kayıtlar görünmez, orada yapılanlar da online veritabanına geçmez. Bunu yalnızca bağlantı ayarını düzeltmek için kullan.",
                Buttons = { retry, local, close }
            });
            if (choice == local) Database.UseLocal();
            else if (choice != retry) return false;
        }
    }
}
