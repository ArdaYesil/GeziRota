using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraLayout;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>Yalnızca adminin açabildiği API anahtarları penceresi. Kayıtlı anahtarın kendisi ekrana hiç getirilmez.
/// Gemini (yapay zekâ), Ignav (gerçek uçuş verisi) ve CollectAPI (güncel otobüs seferleri).</summary>
public class SettingsForm : XtraForm
{
    private readonly ButtonEdit _key = KeyBox(AppSettings.Current.ApiKey != "", "Gemini API anahtarı (aistudio.google.com/apikey)");
    private readonly ButtonEdit _flightKey = KeyBox(AppSettings.Current.FlightApiKey != "", "Ignav API anahtarı (ignav.com → Dashboard → API keys)");
    private readonly ButtonEdit _busKey = KeyBox(AppSettings.Current.BusApiKey != "", "CollectAPI anahtarı (app.collectapi.com → Profil → API Token)");

    public SettingsForm()
    {
        Text = "API Anahtarları";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ClientSize = new Size(Theme.Px(560), Theme.Px(610));

        var aiInfo = Info("<b>🤖 Yapay zekâ</b><br>Öneriler ve sohbet asistanı <b>Google Gemini</b> (" + AiService.Model + ") ile çalışır; yoğunsa " + AiService.FastModel + " kullanılır. " +
                          "Ücretsiz anahtar: <b>aistudio.google.com/apikey</b>. Anahtar yoksa <b>çevrimdışı öneri motoru</b> devreye girer. " +
                          "Ücretsiz sürümde Google yazılanları inceleyebilir; kişisel bilgi yazma.");
        var flightInfo = Info("<b>✈ Gerçek uçuş verisi</b><br>Ignav anahtarı girersen uçuşlar havayollarının <b>gerçek fiyat ve saatleriyle</b> gelir " +
                              "(ücretsiz 1.000 istek, bir kereye mahsus). Aynı gün ve güzergâh bir kez sorgulanır, sonra veritabanından gelir. " +
                              "Anahtar yoksa uçuşlar örnek veridir.");
        var busInfo = Info("<b>🚌 Güncel otobüs seferleri</b><br>CollectAPI anahtarı girersen otobüsler <b>güncel firma, saat ve fiyatlarla</b> gelir " +
                           "(ücretsiz pakette ayda 100 istek). Her güzergâh haftada bir kez sorgulanır. Tren için açık kaynak yoktur, fiyatı tahminidir.");
        var note = Info("<color=gray>Anahtarlar bu bilgisayarda şifreli saklanır; bu pencereyi yalnızca admin açabilir.</color>");

        var lc = new LayoutControl { Dock = DockStyle.Fill };
        lc.Root.GroupBordersVisible = false;
        AddInfo(lc, aiInfo);
        lc.Root.AddItem("Gemini API anahtarı", _key).TextLocation = DevExpress.Utils.Locations.Top;
        lc.Root.AddItem(new EmptySpaceItem { SizeConstraintsType = SizeConstraintsType.Custom, MinSize = Theme.Scaled(10, 14), MaxSize = Theme.Scaled(0, 14) });
        AddInfo(lc, flightInfo);
        lc.Root.AddItem("Ignav API anahtarı", _flightKey).TextLocation = DevExpress.Utils.Locations.Top;
        lc.Root.AddItem(new EmptySpaceItem { SizeConstraintsType = SizeConstraintsType.Custom, MinSize = Theme.Scaled(10, 14), MaxSize = Theme.Scaled(0, 14) });
        AddInfo(lc, busInfo);
        lc.Root.AddItem("CollectAPI anahtarı", _busKey).TextLocation = DevExpress.Utils.Locations.Top;
        AddInfo(lc, note);
        var save = Ui.Button("Kaydet", (_, _) => Save(), true);
        AcceptButton = save;   // Enter'a basınca da kaydedilsin
        var si = lc.Root.AddItem("", save);
        si.TextVisible = false;
        si.SizeConstraintsType = SizeConstraintsType.Custom;
        si.MinSize = Theme.Scaled(100, 40);
        si.MaxSize = Theme.Scaled(0, 40);
        lc.Root.AddItem(new EmptySpaceItem());
        Controls.Add(lc);
    }

    private static LabelControl Info(string html) =>
        new() { AllowHtmlString = true, AutoSizeMode = LabelAutoSizeMode.Vertical, Text = html };

    private static void AddInfo(LayoutControl lc, LabelControl label) => lc.Root.AddItem("", label).TextVisible = false;

    /// <summary>Anahtar kutusu: kayıtlı anahtar yerine yalnızca "kayıtlı" bilgisi görünür, çöp kutusu düğmesi siler.</summary>
    private static ButtonEdit KeyBox(bool saved, string prompt)
    {
        var e = new ButtonEdit();
        e.Properties.UseSystemPasswordChar = true;
        e.Properties.NullValuePrompt = saved ? "Kayıtlı ✔  Değiştirmek için yeni anahtarı yapıştır" : prompt;
        e.Properties.Buttons.Clear();
        if (!saved) return e;
        e.Properties.Buttons.Add(new EditorButton(ButtonPredefines.Delete) { ToolTip = "Kayıtlı anahtarı sil" });
        e.ButtonClick += (_, _) =>
        {
            e.Text = "";
            e.Tag = Deleted;
            e.Properties.Buttons[0].Visible = false;
            e.Properties.NullValuePrompt = "Kaydet'e basınca silinecek";
        };
        return e;
    }

    private const string Deleted = "sil";

    /// <summary>Yeni yazılan anahtar; dokunulmadıysa null (değişmez), silindiyse boş metin.</summary>
    private static string? NewValue(ButtonEdit e) =>
        e.Text.Trim() is { Length: > 0 } text ? text : Equals(e.Tag, Deleted) ? "" : null;

    private void Save()
    {
        try { AppServices.Admin.SaveApiKeys(NewValue(_key), NewValue(_flightKey), NewValue(_busKey)); }
        catch (Exception ex) { Ui.Warn(this, "Anahtarlar kaydedilemedi: " + ex.Message); return; }
        Ui.Info(this, "Anahtarlar kaydedildi.\n\n" + (AiService.HasKey
            ? "🤖 Öneriler ve AI Asistan artık Gemini ile çalışacak.\n"
            : "🤖 Gemini anahtarı boş: öneriler çevrimdışı motordan gelecek.\n") + (AppServices.Flights.IsConfigured
            ? "✈ Uçuşlar artık Ignav'dan gerçek fiyatlarla gelecek.\n"
            : "✈ Ignav anahtarı boş: uçuşlar örnek veri olarak gösterilecek.\n") + (AppServices.Buses.IsConfigured
            ? "🚌 Otobüsler artık CollectAPI'den güncel seferlerle gelecek."
            : "🚌 CollectAPI anahtarı boş: otobüsler örnek veri olarak gösterilecek."));
        DialogResult = DialogResult.OK;
        Close();
    }
}
