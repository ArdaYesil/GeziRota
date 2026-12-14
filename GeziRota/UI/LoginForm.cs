using DevExpress.XtraEditors;
using DevExpress.XtraLayout;
using DevExpress.XtraTab;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>Giriş yap / kayıt ol penceresi.</summary>
public class LoginForm : XtraForm
{
    private readonly TextEdit _loginEmail = new();
    private readonly TextEdit _loginPass = new();
    private readonly TextEdit _regName = new();
    private readonly TextEdit _regEmail = new();
    private readonly TextEdit _regPass = new();
    private readonly TextEdit _regPass2 = new();
    private readonly XtraTabControl _tabs = new() { Dock = DockStyle.Fill };

    /// <summary>Kullanıcı giriş yapmamışsa pencereyi açar. Giriş yapıldıysa true döner.</summary>
    public static bool EnsureLoggedIn(IWin32Window? owner, string? reason = null)
    {
        if (AppServices.Auth.IsLoggedIn) return true;
        using var f = new LoginForm(reason);
        return f.ShowDialog(owner) == DialogResult.OK && AppServices.Auth.IsLoggedIn;
    }

    public LoginForm(string? reason = null)
    {
        Text = "GeziRota – Giriş";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ClientSize = new Size(440, 380);

        _loginPass.Properties.UseSystemPasswordChar = true;
        _regPass.Properties.UseSystemPasswordChar = true;
        _regPass2.Properties.UseSystemPasswordChar = true;
        _loginEmail.Properties.NullValuePrompt = "ornek@eposta.com";
        _regEmail.Properties.NullValuePrompt = "ornek@eposta.com";
        _regPass.Properties.NullValuePrompt = "En az 6 karakter, harf + rakam";

        var loginPage = new XtraTabPage { Text = "Giriş Yap" };
        loginPage.Controls.Add(BuildLayout(Ui.Button("Giriş Yap", (_, _) => DoLogin(), true),
            ("E-posta", _loginEmail), ("Şifre", _loginPass)));
        var regPage = new XtraTabPage { Text = "Kayıt Ol" };
        regPage.Controls.Add(BuildLayout(Ui.Button("Hesap Oluştur", (_, _) => DoRegister(), true),
            ("Ad Soyad", _regName), ("E-posta", _regEmail), ("Şifre", _regPass), ("Şifre (tekrar)", _regPass2)));
        _tabs.TabPages.AddRange([loginPage, regPage]);
        Controls.Add(_tabs);

        var info = new LabelControl
        {
            Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.Vertical, Padding = new Padding(12),
            Text = reason ?? "Bilet ve otel satın almak için giriş yapmalısın."
        };
        info.Appearance.ForeColor = Color.FromArgb(0, 90, 170);
        info.Appearance.FontStyleDelta = FontStyle.Bold;
        Controls.Add(info);

        _loginPass.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) DoLogin(); };
        _regPass2.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) DoRegister(); };
    }

    private static Control BuildLayout(SimpleButton button, params (string caption, Control editor)[] fields)
    {
        var lc = new LayoutControl { Dock = DockStyle.Fill };
        lc.Root.GroupBordersVisible = false;
        foreach (var (caption, editor) in fields)
        {
            var item = lc.Root.AddItem(caption, editor);
            item.TextLocation = DevExpress.Utils.Locations.Top;
        }
        var bi = lc.Root.AddItem("", button);
        bi.TextVisible = false;
        bi.SizeConstraintsType = SizeConstraintsType.Custom;
        bi.MinSize = new Size(100, 40);
        bi.MaxSize = new Size(0, 40);
        lc.Root.AddItem(new EmptySpaceItem());
        return lc;
    }

    private void DoLogin()
    {
        if (AppServices.Auth.Login(_loginEmail.Text, _loginPass.Text, out var error))
        {
            DialogResult = DialogResult.OK;
            Close();
        }
        else Ui.Warn(this, error);
    }

    private void DoRegister()
    {
        if (_regPass.Text != _regPass2.Text) { Ui.Warn(this, "Şifreler aynı değil."); return; }
        if (!AppServices.Auth.Register(_regName.Text, _regEmail.Text, _regPass.Text, out var error)) { Ui.Warn(this, error); return; }
        AppServices.Auth.Login(_regEmail.Text, _regPass.Text, out _);
        Ui.Info(this, $"Hoş geldin {AppServices.Auth.CurrentUser?.FullName}! Hesabın oluşturuldu.");
        DialogResult = DialogResult.OK;
        Close();
    }
}
