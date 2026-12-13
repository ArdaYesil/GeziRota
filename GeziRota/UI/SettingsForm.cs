using DevExpress.XtraEditors;
using DevExpress.XtraLayout;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>Yapay zekâ (Claude) API anahtarı ayarı.</summary>
public class SettingsForm : XtraForm
{
    private readonly TextEdit _key = new();

    public SettingsForm()
    {
        Text = "Ayarlar – Yapay Zekâ";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ClientSize = new Size(520, 300);

        _key.Properties.UseSystemPasswordChar = true;
        _key.Properties.NullValuePrompt = "sk-ant-...";
        _key.Text = AppSettings.Current.ApiKey;

        var info = new LabelControl
        {
            AllowHtmlString = true, AutoSizeMode = LabelAutoSizeMode.Vertical,
            Text = "Öneriler ve sohbet asistanı <b>Claude</b> (" + AiService.Model + ") ile çalışır.<br>" +
                   "Anahtarı boş bırakırsan ANTHROPIC_API_KEY ortam değişkeni ya da <b>ant auth login</b> oturumu kullanılır.<br>" +
                   "Hiçbiri yoksa uygulama <b>çevrimdışı öneri motoruyla</b> çalışmaya devam eder.<br><br>" +
                   "Anahtar yalnızca bu bilgisayarda saklanır: %LOCALAPPDATA%\\GeziRota\\settings.json"
        };

        var lc = new LayoutControl { Dock = DockStyle.Fill };
        lc.Root.GroupBordersVisible = false;
        var infoItem = lc.Root.AddItem("", info);
        infoItem.TextVisible = false;
        var keyItem = lc.Root.AddItem("Claude API anahtarı", _key);
        keyItem.TextLocation = DevExpress.Utils.Locations.Top;
        var save = Ui.Button("Kaydet", (_, _) => Save(), true);
        var si = lc.Root.AddItem("", save);
        si.TextVisible = false;
        si.SizeConstraintsType = SizeConstraintsType.Custom;
        si.MinSize = new Size(100, 40);
        si.MaxSize = new Size(0, 40);
        lc.Root.AddItem(new EmptySpaceItem());
        Controls.Add(lc);
    }

    private void Save()
    {
        AppSettings.Current.ApiKey = _key.Text.Trim();
        AppSettings.Current.Save();
        DialogResult = DialogResult.OK;
        Close();
    }
}
