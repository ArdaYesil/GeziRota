using DevExpress.AIIntegration.WinForms.Chat;
using DevExpress.XtraEditors;
using Markdig;

namespace GeziRota.UI;

/// <summary>DevExpress AIChatControl + Claude: uygulamaya gömülü seyahat sohbet asistanı.</summary>
public class AssistantView : XtraUserControl
{
    public AssistantView()
    {
        Dock = DockStyle.Fill;
        var tip = new LabelControl
        {
            Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.Vertical, Padding = new Padding(12, 0, 12, 8),
            Text = "Gezi fikri, rota, bavul listesi ya da bütçe sor. Örn: \"Şubatta 3 günlük, 15 bin TL'ye kar görebileceğim bir yer?\""
        };
        tip.Appearance.ForeColor = Color.Gray;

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
            Controls.Add(chat);
        }
        catch (Exception ex)
        {
            Controls.Add(new LabelControl
            {
                Dock = DockStyle.Fill, Padding = new Padding(20), AutoSizeMode = LabelAutoSizeMode.None,
                Text = "Sohbet asistanı açılamadı: " + ex.Message
            });
        }
        Controls.Add(tip);
        Controls.Add(Ui.Header("🤖 AI Seyahat Asistanı"));
    }
}
