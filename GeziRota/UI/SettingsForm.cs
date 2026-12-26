using DevExpress.XtraEditors;
using DevExpress.XtraLayout;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>API anahtarları: Gemini (yapay zekâ) ve Ignav (gerçek uçuş verisi).</summary>
public class SettingsForm : XtraForm
{
    private readonly TextEdit _key = new();
    private readonly TextEdit _flightKey = new();

    public SettingsForm()
    {
        Text = "Ayarlar";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ClientSize = new Size(Theme.Px(560), Theme.Px(500));

        _key.Properties.UseSystemPasswordChar = true;
        _key.Properties.NullValuePrompt = "Gemini API anahtarı (aistudio.google.com/apikey)";
        _key.Text = AppSettings.Current.ApiKey;
        _flightKey.Properties.UseSystemPasswordChar = true;
        _flightKey.Properties.NullValuePrompt = "Ignav API anahtarı (ignav.com → Dashboard → API keys)";
        _flightKey.Text = AppSettings.Current.FlightApiKey;

        var aiInfo = Info("<b>🤖 Yapay zekâ</b><br>Öneriler ve sohbet asistanı <b>Google Gemini</b> (" + AiService.Model + ") ile çalışır; yoğunsa " + AiService.FastModel + " kullanılır. " +
                          "Ücretsiz anahtar: <b>aistudio.google.com/apikey</b>. Anahtar yoksa <b>çevrimdışı öneri motoru</b> devreye girer. " +
                          "Ücretsiz sürümde Google yazılanları inceleyebilir; kişisel bilgi yazma.");
        var flightInfo = Info("<b>✈ Gerçek uçuş verisi</b><br>Ignav anahtarı girersen uçuşlar havayollarının <b>gerçek fiyat ve saatleriyle</b> gelir " +
                              "(ücretsiz 1.000 istek, bir kereye mahsus). Aynı gün ve güzergâh bir kez sorgulanır, sonra veritabanından gelir. " +
                              "Anahtar yoksa uçuşlar örnek veridir. Otobüs ve tren için herkese açık kaynak olmadığından bunlar her zaman örnektir.");
        var note = Info("<color=gray>Anahtarlar yalnızca bu bilgisayarda saklanır: %LOCALAPPDATA%\\GeziRota\\settings.json</color>");

        var lc = new LayoutControl { Dock = DockStyle.Fill };
        lc.Root.GroupBordersVisible = false;
        AddInfo(lc, aiInfo);
        lc.Root.AddItem("Gemini API anahtarı", _key).TextLocation = DevExpress.Utils.Locations.Top;
        lc.Root.AddItem(new EmptySpaceItem { SizeConstraintsType = SizeConstraintsType.Custom, MinSize = new Size(10, 14), MaxSize = new Size(0, 14) });
        AddInfo(lc, flightInfo);
        lc.Root.AddItem("Ignav API anahtarı", _flightKey).TextLocation = DevExpress.Utils.Locations.Top;
        AddInfo(lc, note);
        var save = Ui.Button("Kaydet", (_, _) => Save(), true);
        AcceptButton = save;   // Enter'a basınca da kaydedilsin
        var si = lc.Root.AddItem("", save);
        si.TextVisible = false;
        si.SizeConstraintsType = SizeConstraintsType.Custom;
        si.MinSize = new Size(100, 40);
        si.MaxSize = new Size(0, 40);
        lc.Root.AddItem(new EmptySpaceItem());
        Controls.Add(lc);
    }

    private static LabelControl Info(string html) =>
        new() { AllowHtmlString = true, AutoSizeMode = LabelAutoSizeMode.Vertical, Text = html };

    private static void AddInfo(LayoutControl lc, LabelControl label) => lc.Root.AddItem("", label).TextVisible = false;

    private void Save()
    {
        AppSettings.Current.ApiKey = _key.Text.Trim();
        AppSettings.Current.FlightApiKey = _flightKey.Text.Trim();
        try { AppSettings.Current.Save(); }
        catch (Exception ex) { Ui.Warn(this, "Ayarlar kaydedilemedi: " + ex.Message); return; }
        Ui.Info(this, "Ayarlar kaydedildi.\n\n" + (AiService.HasKey
            ? "🤖 Öneriler ve AI Asistan artık Gemini ile çalışacak.\n"
            : "🤖 Gemini anahtarı boş: öneriler çevrimdışı motordan gelecek.\n") + (AppServices.Flights.IsConfigured
            ? "✈ Uçuşlar artık Ignav'dan gerçek fiyatlarla gelecek."
            : "✈ Ignav anahtarı boş: uçuşlar örnek veri olarak gösterilecek."));
        DialogResult = DialogResult.OK;
        Close();
    }
}
