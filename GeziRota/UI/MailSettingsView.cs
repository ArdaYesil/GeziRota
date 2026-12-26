using DevExpress.XtraEditors;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>
/// E-posta Ayarları: doğrulama kodlarını gönderen Gmail hesabı. Yalnızca admin açabilir;
/// kayıtlı uygulama şifresi ekrana hiç getirilmez.
/// </summary>
public class MailSettingsView : AccountViewBase
{
    private readonly TextEdit _address = new();
    private readonly TextEdit _password = new();
    private readonly LabelControl _status = new() { AllowHtmlString = true, AutoSizeMode = LabelAutoSizeMode.Vertical };
    private readonly LabelControl _steps = new() { AllowHtmlString = true, AutoSizeMode = LabelAutoSizeMode.Vertical };
    private readonly FormFeedback _saveFeedback = new();
    private readonly FormFeedback _testFeedback = new();
    private readonly SimpleButton _test;

    public MailSettingsView() : base("✉ E-posta Ayarları", "Doğrulama kodlarını ve bilet bilgilerini gönderen Gmail hesabı.")
    {
        _password.Properties.UseSystemPasswordChar = true;
        _address.Properties.NullValuePrompt = "ornek@gmail.com";
        _password.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) Save(); };
        _status.HyperlinkClick += (_, _) => Remove();
        _saveFeedback.Watch(_address, _password);
        _steps.Text = "1. Gmail hesabında <b>2 Adımlı Doğrulama</b>'yı aç.<br>" +
                      "2. <b>myaccount.google.com/apppasswords</b> sayfasından uygulama şifresi al.<br>" +
                      "3. Gmail adresini ve 16 haneli şifreyi soldaki alanlara yapıştırıp kaydet.<br>" +
                      "4. Aşağıdaki düğmeyle dene. E-posta, yazdığın Gmail adresinin kendisine gider.<br><br>" +
                      $"<color={Theme.Hex(Theme.Muted)}>Hesap girilmezse doğrulama istenmez, biletler e-postayla gitmez ve \"Şifremi unuttum\" çalışmaz. " +
                      "Şifre bu bilgisayarda şifreli saklanır.</color>";

        _test = Ui.Button("Deneme E-postası Gönder", (_, _) => Test());
        var account = AccountView.FormCard("🔐 Gönderen Hesap", "Kodlar ve biletler kullanıcılara bu adresten gider.", _saveFeedback,
            Ui.Button("Kaydet", (_, _) => Save(), true), null,
            ("Gmail adresi", _address), ("Uygulama şifresi (16 hane)", _password), ("Durum", _status));
        var help = AccountView.FormCard("📨 Kurulum ve Deneme", "Kaydettikten sonra bir kez dene.", _testFeedback, _test, null, ("Adımlar", _steps));
        Content.Controls.Add(AccountView.SideBySide(account, help));
    }

    protected override void LoadData(int userId)
    {
        _saveFeedback.Clear();
        _testFeedback.Clear();
        _password.Text = "";
        // Hesap yalnızca admine gösterilir; oturum değişirse alanlar boşalır
        _address.Text = AppServices.Admin.IsAdmin ? AppSettings.Current.MailAddress : "";
        ShowStatus();
    }

    private void ShowStatus()
    {
        var on = AppServices.Mail.IsConfigured;
        _status.Text = on
            ? $"<color={Theme.Hex(Theme.Success)}><b>✔ Açık</b></color>   <href=remove>Hesabı kaldır</href>"
            : $"<color={Theme.Hex(Theme.Muted)}>Kapalı: henüz hesap girilmedi</color>";
        _password.Properties.NullValuePrompt = on ? "Kayıtlı ✔  Değiştirmek için yenisini yapıştır" : "Google'ın verdiği uygulama şifresi";
        _test.Enabled = on;
    }

    private void Save()
    {
        _saveFeedback.Clear();
        _testFeedback.Clear();
        if (_address.Text.Trim().Length == 0) { _saveFeedback.Error("Kaydedilemedi", "Gmail adresini yaz."); return; }
        if (Try(() => AppServices.Admin.SaveMailAccount(_address.Text, _password.Text.Length == 0 ? null : _password.Text)))
            _saveFeedback.Success("Kaydedildi", "Şimdi yandaki düğmeyle deneme e-postası gönder.");
    }

    private void Remove()
    {
        if (XtraMessageBox.Show(FindForm(), "Gönderen hesap kaldırılsın mı? Doğrulama istenmez, biletler e-postayla gitmez, \"Şifremi unuttum\" kapanır.",
                "E-posta Ayarları", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        if (!Try(() => AppServices.Admin.SaveMailAccount("", null))) return;
        _address.Text = "";
        _saveFeedback.Success("Hesap kaldırıldı", "Bu bilgisayardan artık e-posta gönderilmeyecek.");
    }

    private bool Try(Action save)
    {
        try { save(); }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            _saveFeedback.Error("Kaydedilemedi", ex.Message);
            return false;
        }
        _password.Text = "";
        ShowStatus();
        return true;
    }

    private async void Test()
    {
        _testFeedback.Clear();
        _test.Enabled = false;
        try
        {
            var address = await AppServices.Admin.SendTestMailAsync();
            _testFeedback.Success("Deneme e-postası gönderildi", $"{address} gelen kutusuna bak. Görünmüyorsa spam klasörünü de kontrol et.");
        }
        catch (Exception ex) when (ex is MailSendException or UnauthorizedAccessException) { _testFeedback.Error("Gönderilemedi", ex.Message); }
        finally { _test.Enabled = AppServices.Mail.IsConfigured; }
    }
}
