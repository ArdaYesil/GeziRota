using DevExpress.XtraEditors;
using DevExpress.XtraLayout;
using DevExpress.XtraTab;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>Giriş yapmış kullanıcının ad/e-posta bilgisini ve şifresini günceller.</summary>
public class ProfileForm : XtraForm
{
    private readonly TextEdit _name = new();
    private readonly TextEdit _email = new();
    private readonly TextEdit _current = new();
    private readonly TextEdit _new = new();
    private readonly TextEdit _new2 = new();

    public ProfileForm()
    {
        var user = AppServices.Auth.CurrentUser!;
        Text = "Profilim";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ClientSize = new Size(440, 360);

        _name.Text = user.FullName;
        _email.Text = user.Email;
        foreach (var t in new[] { _current, _new, _new2 }) t.Properties.UseSystemPasswordChar = true;
        _new.Properties.NullValuePrompt = "En az 6 karakter, harf + rakam";

        var tabs = new XtraTabControl { Dock = DockStyle.Fill };
        var info = new XtraTabPage { Text = "Bilgilerim" };
        info.Controls.Add(BuildLayout(Ui.Button("Bilgileri Kaydet", (_, _) => SaveProfile(), true),
            ("Ad Soyad", _name), ("E-posta", _email)));
        var pass = new XtraTabPage { Text = "Şifre Değiştir" };
        pass.Controls.Add(BuildLayout(Ui.Button("Şifreyi Değiştir", (_, _) => ChangePassword(), true),
            ("Mevcut şifre", _current), ("Yeni şifre", _new), ("Yeni şifre (tekrar)", _new2)));
        tabs.TabPages.AddRange([info, pass]);
        Controls.Add(tabs);
    }

    private static Control BuildLayout(SimpleButton button, params (string caption, Control editor)[] fields)
    {
        var lc = new LayoutControl { Dock = DockStyle.Fill };
        lc.Root.GroupBordersVisible = false;
        foreach (var (caption, editor) in fields)
            lc.Root.AddItem(caption, editor).TextLocation = DevExpress.Utils.Locations.Top;
        var bi = lc.Root.AddItem("", button);
        bi.TextVisible = false;
        bi.SizeConstraintsType = SizeConstraintsType.Custom;
        bi.MinSize = new Size(100, 40);
        bi.MaxSize = new Size(0, 40);
        lc.Root.AddItem(new EmptySpaceItem());
        return lc;
    }

    private void SaveProfile()
    {
        if (!AppServices.Auth.UpdateProfile(_name.Text, _email.Text, out var error)) { Ui.Warn(this, error); return; }
        Ui.Info(this, "Bilgilerin güncellendi.");
        DialogResult = DialogResult.OK;
        Close();
    }

    private void ChangePassword()
    {
        if (_new.Text != _new2.Text) { Ui.Warn(this, "Yeni şifreler aynı değil."); return; }
        if (!AppServices.Auth.ChangePassword(_current.Text, _new.Text, out var error)) { Ui.Warn(this, error); return; }
        Ui.Info(this, "Şifren değiştirildi.");
        DialogResult = DialogResult.OK;
        Close();
    }
}
