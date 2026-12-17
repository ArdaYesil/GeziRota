using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraLayout;
using DevExpress.XtraTab;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>
/// Giriş yap / kayıt ol sayfası. Ayrı pencere değil, ana pencerenin içinde açılır ve
/// tüm alanı kaplar: solda turkuaz tanıtım bölümü, sağda beyaz form bölümü.
/// </summary>
public class LoginView : XtraUserControl
{
    private readonly TextEdit _loginEmail = new();
    private readonly TextEdit _loginPass = new();
    private readonly TextEdit _regName = new();
    private readonly TextEdit _regEmail = new();
    private readonly TextEdit _regPass = new();
    private readonly TextEdit _regPass2 = new();
    private readonly XtraTabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly LabelControl _reason = new();

    private readonly PanelControl _hero = new() { Dock = DockStyle.Left, BorderStyle = BorderStyles.NoBorder };
    private readonly PanelControl _heroBox = new() { BorderStyle = BorderStyles.NoBorder };
    private readonly PanelControl _formSide = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder };
    private readonly PanelControl _formBox = new() { BorderStyle = BorderStyles.NoBorder };

    /// <summary>Giriş ya da kayıt başarılı olunca tetiklenir.</summary>
    public event EventHandler? LoggedIn;

    /// <summary>"Vazgeç"e basılınca tetiklenir.</summary>
    public event EventHandler? Cancelled;

    /// <summary>
    /// Kullanıcı giriş yapmışsa true döner. Yapmamışsa ana penceredeki giriş sayfasını açar ve false döner;
    /// giriş yapılınca <paramref name="then"/> çalıştırılır (ör. yarım kalan satın alma devam eder).
    /// </summary>
    public static bool EnsureLoggedIn(IWin32Window? owner, string? reason = null, Action? then = null)
    {
        if (AppServices.Auth.IsLoggedIn) return true;
        var main = owner as MainForm
                   ?? (owner as Control)?.FindForm() as MainForm
                   ?? Application.OpenForms.OfType<MainForm>().FirstOrDefault();
        if (main != null) main.ShowLogin(reason, then);
        else Ui.Warn(owner, reason ?? "Bu işlem için giriş yapmalısın.");
        return false;
    }

    public LoginView()
    {
        Dock = DockStyle.Fill;
        Theme.Back(this, Theme.Surface);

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
        regPage.Controls.Add(BuildLayout(Ui.AccentButton("Hesap Oluştur", (_, _) => DoRegister()),
            ("Ad Soyad", _regName), ("E-posta", _regEmail), ("Şifre", _regPass), ("Şifre (tekrar)", _regPass2)));
        _tabs.TabPages.AddRange([loginPage, regPage]);

        BuildHero();
        BuildForm();
        Controls.Add(_formSide);
        Controls.Add(_hero);
        Resize += (_, _) => Arrange();

        _loginPass.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) DoLogin(); };
        _regPass2.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) DoRegister(); };
    }

    // ---------- Sol: tanıtım bölümü

    private static LabelControl TextLabel(string text, float size, Color color, int height, FontStyle style = FontStyle.Regular)
    {
        var l = new LabelControl { Text = text, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = Theme.Px(height) };
        l.Appearance.Font = new Font(Theme.FontName, size, style);
        l.Appearance.ForeColor = color;
        l.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        l.Appearance.Options.UseFont = l.Appearance.Options.UseForeColor = true;
        return l;
    }

    private static Control Gap(int height, Color back)
    {
        var p = new PanelControl { Dock = DockStyle.Top, Height = Theme.Px(height), BorderStyle = BorderStyles.NoBorder };
        Theme.Back(p, back);
        return p;
    }

    private void BuildHero()
    {
        Theme.Back(_hero, Theme.Primary);
        Theme.Back(_heroBox, Theme.Primary);
        _heroBox.Size = new Size(Theme.Px(400), Theme.Px(560));

        var light = Color.FromArgb(236, 248, 249);
        var soft = Color.FromArgb(196, 232, 236);
        var cities = AppServices.Cities.All;

        // Rozet gibi duran popüler yerler
        var chips = new FlowLayoutPanel { Dock = DockStyle.Top, Height = Theme.Px(84), BackColor = Theme.Primary, Padding = Padding.Empty };
        foreach (var name in new[] { "🏖 Antalya", "🎈 Kapadokya", "🏛 Roma", "🗼 Paris", "⛷ Erzurum", "🕌 İstanbul" })
        {
            var chip = new LabelControl { Text = name, AutoSizeMode = LabelAutoSizeMode.Horizontal, Padding = Theme.Px(10, 5, 10, 5), Margin = Theme.Px(0, 0, 8, 8) };
            chip.Appearance.BackColor = Theme.PrimaryDark;
            chip.Appearance.ForeColor = Color.White;
            chip.Appearance.Options.UseBackColor = chip.Appearance.Options.UseForeColor = true;
            chips.Controls.Add(chip);
        }

        _reason.Dock = DockStyle.Bottom;
        _reason.AutoSizeMode = LabelAutoSizeMode.None;
        _reason.Height = Theme.Px(76);
        _reason.Padding = Theme.Px(14, 10, 14, 10);
        _reason.Appearance.BackColor = Theme.PrimaryDark;
        _reason.Appearance.ForeColor = Color.White;
        _reason.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        _reason.Appearance.Options.UseBackColor = _reason.Appearance.Options.UseForeColor = true;

        // Dock=Top olanlar ters sırayla eklenir (son eklenen en üstte durur)
        _heroBox.Controls.Add(TextLabel($"{cities.Count} şehir  ·  uçak, otobüs, tren  ·  yapay zekâ önerisi", 9.5f, soft, 26));
        _heroBox.Controls.Add(chips);
        _heroBox.Controls.Add(TextLabel("Popüler rotalar", 10f, soft, 26, FontStyle.Bold));
        _heroBox.Controls.Add(Gap(10, Theme.Primary));
        _heroBox.Controls.Add(TextLabel("✔  Yapay zekâ sana uygun yeri önerir\n✔  Uçak, otobüs ve tren biletleri\n✔  Otel rezervasyonu tek tıkla\n✔  Gezi planların hep elinin altında", 11f, light, 118));
        _heroBox.Controls.Add(Gap(16, Theme.Primary));
        _heroBox.Controls.Add(TextLabel("Bileti, oteli ve gezi planını tek yerden ayarla.", 15f, light, 64));
        _heroBox.Controls.Add(TextLabel("✈ GeziRota", 30f, Color.White, 62, FontStyle.Bold));
        _heroBox.Controls.Add(_reason);
        _hero.Controls.Add(_heroBox);
    }

    // ---------- Sağ: form bölümü

    private void BuildForm()
    {
        Theme.Back(_formSide, Theme.Surface);
        Theme.Back(_formBox, Theme.Surface);
        _formBox.Size = new Size(Theme.Px(420), Theme.Px(500));

        var back = Ui.Button("← Vazgeç, geri dön", (_, _) => Cancelled?.Invoke(this, EventArgs.Empty));
        back.Dock = DockStyle.Bottom;
        var tabsHost = new PanelControl { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder, Padding = Theme.Px(0, 0, 0, 14) };
        Theme.Back(tabsHost, Theme.Surface);
        tabsHost.Controls.Add(_tabs);

        _formBox.Controls.Add(tabsHost);
        _formBox.Controls.Add(Gap(18, Theme.Surface));
        _formBox.Controls.Add(TextLabel("Hesabına giriş yap ya da birkaç saniyede yeni hesap oluştur.", 10.5f, Theme.Muted, 46));
        _formBox.Controls.Add(TextLabel("Hoş geldin 👋", 22f, Theme.Text, 48, FontStyle.Bold));
        _formBox.Controls.Add(back);
        _formSide.Controls.Add(_formBox);
    }

    /// <summary>Sol bölüm genişliğin %45'i; iki bölümün içeriği kendi alanında ortalanır.</summary>
    private void Arrange()
    {
        _hero.Width = Math.Max(Theme.Px(420), (int)(Width * 0.45));
        Center(_heroBox, _hero);
        Center(_formBox, _formSide);
    }

    private static void Center(Control box, Control area) =>
        box.Location = new Point(Math.Max(Theme.Px(16), (area.Width - box.Width) / 2), Math.Max(Theme.Px(16), (area.Height - box.Height) / 2));

    /// <summary>Sayfa her açıldığında: neden giriş istendiğini yaz, alanları temizle.</summary>
    public void Prepare(string? reason, bool register = false)
    {
        _reason.Text = "🔒  " + (reason ?? "Giriş yapınca seferlerin, rezervasyonların, gezi planların ve ayarların açılır.");
        _loginPass.Text = _regPass.Text = _regPass2.Text = "";
        _tabs.SelectedTabPageIndex = register ? 1 : 0;
        Arrange();
        BeginInvoke(() => (register ? _regName : _loginEmail).Focus());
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
        bi.MinSize = new Size(100, 42);
        bi.MaxSize = new Size(0, 42);
        lc.Root.AddItem(new EmptySpaceItem());
        return lc;
    }

    private void DoLogin()
    {
        if (AppServices.Auth.Login(_loginEmail.Text, _loginPass.Text, out var error))
            LoggedIn?.Invoke(this, EventArgs.Empty);
        else Ui.Warn(FindForm(), error);
    }

    private void DoRegister()
    {
        if (_regPass.Text != _regPass2.Text) { Ui.Warn(FindForm(), "Şifreler aynı değil."); return; }
        if (!AppServices.Auth.Register(_regName.Text, _regEmail.Text, _regPass.Text, out var error)) { Ui.Warn(FindForm(), error); return; }
        AppServices.Auth.Login(_regEmail.Text, _regPass.Text, out _);
        Ui.Info(FindForm(), $"Hoş geldin {AppServices.Auth.CurrentUser?.FullName}! Hesabın oluşturuldu.");
        _regName.Text = _regEmail.Text = "";
        LoggedIn?.Invoke(this, EventArgs.Empty);
    }
}
