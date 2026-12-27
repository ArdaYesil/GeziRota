using System.Data.Common;
using DevExpress.XtraEditors;
using GeziRota.Data;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>
/// Veritabanı: kayıtların bu bilgisayarda mı yoksa online SQL Server'da mı duracağı. Yalnızca admin açabilir;
/// kayıtlı bağlantı bilgisi ekrana hiç getirilmez.
/// </summary>
public class DatabaseView : AccountViewBase
{
    private readonly TextEdit _connection = new();
    private readonly LabelControl _status = new() { AllowHtmlString = true, AutoSizeMode = LabelAutoSizeMode.Vertical };
    private readonly LabelControl _steps = new() { AllowHtmlString = true, AutoSizeMode = LabelAutoSizeMode.Vertical };
    private readonly FormFeedback _feedback = new();
    private readonly FormFeedback _localFeedback = new();
    private readonly SimpleButton _connect, _local;

    public DatabaseView() : base("🗄 Veritabanı", "Hesapların, biletlerin ve planların saklandığı yer.")
    {
        _connection.Properties.UseSystemPasswordChar = true;
        _connection.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter && _connect!.Enabled) Connect(); };
        _feedback.Watch(_connection);
        _steps.Text = "1. Sunucu panelinde bir <b>MSSQL</b> veritabanı oluştur.<br>" +
                      "2. Veritabanında <b>Remote access</b>'i aç.<br>" +
                      "3. Uzaktan bağlantı için verilen <b>connection string</b> satırının tamamını kopyala.<br>" +
                      "4. Soldaki alana yapıştırıp düğmeye bas.<br><br>" +
                      $"<color={Theme.Hex(Theme.Muted)}>Online veritabanı boşsa bu bilgisayardaki bütün kayıtlar ona aktarılır; doluysa yalnızca bağlanılır. " +
                      "Bilgisayardaki dosya silinmez. Bağlantı bilgisi bu bilgisayarda şifreli saklanır.</color>";

        _connect = Ui.Button("Bağlan ve Aktar", (_, _) => Connect(), true);
        _local = Ui.Button("Bu Bilgisayardaki Dosyaya Dön", (_, _) => BackToLocal());
        var online = AccountView.FormCard("🌐 Online Veritabanı", "Site ve masaüstü her yerden aynı kayıtları kullanır.", _feedback, _connect, null,
            ("Bağlantı bilgisi (connection string)", _connection), ("Durum", _status));
        var help = AccountView.FormCard("📋 Kurulum", "Bilgiyi sunucu panelinden al.", _localFeedback, _local, null, ("Adımlar", _steps));
        Content.Controls.Add(AccountView.SideBySide(online, help));
    }

    protected override void LoadData(int userId)
    {
        _feedback.Clear();
        _localFeedback.Clear();
        _connection.Text = "";
        ShowStatus();
    }

    private void ShowStatus()
    {
        var saved = AppSettings.Current.DatabaseConnection.Length > 0;
        _status.Text = Database.IsOnline
            ? $"<color={Theme.Hex(Theme.Success)}><b>✔ Online veritabanı kullanılıyor</b></color>"
            : $"<color={Theme.Hex(Theme.Muted)}>Bu bilgisayardaki dosya kullanılıyor</color>";
        if (saved != Database.IsOnline) _status.Text += "<br>Değişiklik, uygulama yeniden açılınca geçerli olur.";
        _connection.Properties.NullValuePrompt = saved ? "Kayıtlı ✔  Değiştirmek için yenisini yapıştır" : "Server=...;Database=...;User Id=...;Password=...";
        _local.Visible = saved;
    }

    private async void Connect()
    {
        _feedback.Clear();
        _localFeedback.Clear();
        if (_connection.Text.Trim().Length == 0) { _feedback.Error("Bağlanılamadı", "Bağlantı bilgisini yapıştır."); return; }
        _connect.Enabled = _connection.Enabled = _local.Enabled = false;
        UseWaitCursor = true;
        try
        {
            var copied = await AppServices.Admin.ConnectDatabaseAsync(_connection.Text);
            _connection.Text = "";
            Restart(copied is { } n
                ? $"Bağlantı kuruldu ve {n:#,##0} kayıt online veritabanına aktarıldı."
                : "Bağlantı kuruldu. Online veritabanında zaten kayıt olduğu için bu bilgisayardaki kayıtlar aktarılmadı.");
        }
        catch (DbException ex) { _feedback.Error("Bağlanılamadı", Database.Explain(ex)); }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException) { _feedback.Error("Bağlanılamadı", ex.Message); }
        finally
        {
            _connect.Enabled = _connection.Enabled = _local.Enabled = true;
            UseWaitCursor = false;
            ShowStatus();
        }
    }

    private void BackToLocal()
    {
        if (XtraMessageBox.Show(FindForm(), "Bu bilgisayardaki dosyaya dönülsün mü? Online veritabanına sonradan eklenen hesaplar ve biletler burada görünmez.",
                "Veritabanı", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        try { AppServices.Admin.DisconnectDatabase(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _localFeedback.Error("Kaydedilemedi", ex.Message); return; }
        Restart("Bu bilgisayardaki dosya kullanılacak.");
    }

    /// <summary>Şehirler ve oturum bellekte tutulduğu için yeni veritabanı uygulama yeniden açılınca kullanılır.</summary>
    private void Restart(string message)
    {
        ShowStatus();
        Ui.Info(FindForm(), message + "\n\nBiletRota şimdi yeniden açılacak.");
        Application.Restart();
    }
}
