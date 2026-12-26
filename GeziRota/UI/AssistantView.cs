using DevExpress.AIIntegration.WinForms.Chat;
using DevExpress.XtraEditors;
using Markdig;

namespace GeziRota.UI;

/// <summary>DevExpress AIChatControl + Gemini: uygulamaya gömülü seyahat sohbet asistanı.</summary>
public class AssistantView : XtraUserControl
{
    public AssistantView()
    {
        Dock = DockStyle.Fill;
        Theme.Back(this, Theme.Background);

        Control content;
        try
        {
            var chat = new AIChatControl
            {
                Dock = DockStyle.Fill,
                UseStreaming = DevExpress.Utils.DefaultBoolean.True,
                ContentFormat = DevExpress.AIIntegration.Blazor.Chat.ResponseContentFormat.Markdown,
            };
            chat.MarkdownConvert += (_, e) =>
                e.HtmlText = (Microsoft.AspNetCore.Components.MarkupString)Markdown.ToHtml(e.MarkdownText);
            ZoomWeb(chat);
            content = chat;
        }
        catch (Exception ex)
        {
            content = new LabelControl
            {
                Padding = new Padding(20), AutoSizeMode = LabelAutoSizeMode.None,
                Text = "Sohbet asistanı açılamadı: " + ex.Message
            };
        }
        Controls.Add(Ui.Card(content));
        Controls.Add(Ui.Header("🤖 AI Seyahat Asistanı",
            "Gezi fikri, rota, bavul listesi ya da bütçe sor. Örn: \"Şubatta 3 günlük, 15 bin TL'ye kar görebileceğim bir yer?\""));
    }

    /// <summary>Sohbet bir web sayfasıdır; uygulamanın yakınlaştırması ona ayrıca verilir.</summary>
    private static void ZoomWeb(Control control)
    {
        if (control is Microsoft.Web.WebView2.WinForms.WebView2 web)
        {
            web.ZoomFactor = Theme.Zoom;
            web.NavigationCompleted += (_, _) => web.ZoomFactor = Theme.Zoom;
            return;
        }
        // Tarayıcı bileşeni sonradan eklendiği için eklenmesi beklenir
        foreach (Control child in control.Controls) ZoomWeb(child);
        control.ControlAdded += (_, e) => ZoomWeb(e.Control!);
    }
}
