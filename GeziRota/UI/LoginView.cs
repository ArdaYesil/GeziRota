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
    private readonly FormFeedback _loginFeedback = new();
    private readonly FormFeedback _regFeedback = new();

    // E-posta kodu adımları: aynı sayfada, sekmelerin yerine açılır
    private readonly TextEdit _code = new();
    private readonly TextEdit _forgotEmail = new();
    private readonly TextEdit _resetCode = new();
    private readonly TextEdit _resetPass = new();
    private readonly TextEdit _resetPass2 = new();
    private readonly LabelControl _codeInfo = InfoLabel();
    private readonly LabelControl _resetInfo = InfoLabel();
    private readonly FormFeedback _codeFeedback = new();
    private readonly FormFeedback _forgotFeedback = new();
    private readonly FormFeedback _resetFeedback = new();
    private readonly XtraTabPage _loginPage = new() { Text = "Giriş Yap" };
    private readonly XtraTabPage _regPage = new() { Text = "Kayıt Ol" };
    private readonly XtraTabPage _codePage = new() { Text = "Hesabını Doğrula", PageVisible = false };
    private readonly XtraTabPage _forgotPage = new() { Text = "Şifremi Unuttum", PageVisible = false };
    private readonly XtraTabPage _resetPage = new() { Text = "Yeni Şifre", PageVisible = false };
    private bool _sending;
    private int _visit;   // sayfa her açıldığında artar; önceki açılıştan kalan gönderim sonucu yok sayılır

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

        // Hatalar formun içinde, renkli kutuda gösterilir (açılır pencere yok)
        _loginFeedback.Watch(_loginEmail, _loginPass);
        _regFeedback.Watch(_regName, _regEmail, _regPass, _regPass2);
        _regFeedback.LinkClicked += link =>
        {
            if (link != "login") return;
            _loginEmail.Text = _regEmail.Text;
            ShowPage(_loginPage);
            BeginInvoke(() => _loginPass.Focus());
        };
        _regPass2.Properties.NullValuePrompt = "Şifreni tekrar yaz";
        _regName.Properties.NullValuePrompt = "Adın ve soyadın";

        _loginPage.Controls.Add(BuildLayout(_loginFeedback, Ui.Button("Giriş Yap", (_, _) => DoLogin(), true), null,
            Links(("Şifremi unuttum", OpenForgot)),
            ("E-posta", _loginEmail), ("Şifre", _loginPass)));
        var regLayout = BuildLayout(_regFeedback, Ui.AccentButton("Hesap Oluştur", (_, _) => DoRegister()), null, null,
            ("Ad Soyad", _regName), ("E-posta", _regEmail), ("Şifre", _regPass), ("Şifre (tekrar)", _regPass2));
        // Şifre kuralları, şifre tekrarı alanının altında canlı gösterilir
        var hint = new PasswordHint(_regPass, _regPass2);
        hint.AddBelow(regLayout, regLayout.Root.Items.OfType<DevExpress.XtraLayout.LayoutControlItem>().First(i => i.Control == _regPass2));
        _regPage.Controls.Add(regLayout);
        BuildCodePages();
        _tabs.TabPages.AddRange([_loginPage, _regPage, _codePage, _forgotPage, _resetPage]);
        _tabs.SelectedPageChanged += (_, _) => ClearFeedback();

        BuildHero();
        BuildForm();
        Controls.Add(_formSide);
        Controls.Add(_hero);
        Resize += (_, _) => Arrange();
        // Doğrulama adımındayken çıkış yapılırsa giriş formuna dön
        AppServices.Auth.SessionChanged += (_, _) => { if (!AppServices.Auth.IsLoggedIn && _codePage.PageVisible) ShowPage(_loginPage); };

        _loginPass.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) DoLogin(); };
        _regPass2.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) DoRegister(); };
    }

    // ---------- E-posta kodu adımları

    private void BuildCodePages()
    {
        foreach (var t in new[] { _code, _resetCode })
        {
            t.Properties.NullValuePrompt = "6 haneli kod";
            t.Properties.MaxLength = 10;
        }
        _resetPass.Properties.UseSystemPasswordChar = _resetPass2.Properties.UseSystemPasswordChar = true;
        _resetPass.Properties.NullValuePrompt = "En az 6 karakter, harf + rakam";
        _resetPass2.Properties.NullValuePrompt = "Yeni şifreni tekrar yaz";
        _forgotEmail.Properties.NullValuePrompt = "ornek@eposta.com";
        _codeFeedback.Watch(_code);
        _forgotFeedback.Watch(_forgotEmail);
        _resetFeedback.Watch(_resetCode, _resetPass, _resetPass2);

        _codePage.Controls.Add(BuildLayout(_codeFeedback, Ui.AccentButton("Hesabımı Doğrula", (_, _) => ConfirmCode()), _codeInfo,
            Links(("Yeni kod gönder", () => SendVerifyCode(resend: true)), ("Adresim yanlış", () => (FindForm() as MainForm)?.Navigate("account")),
                  ("Sonra doğrula", () => Cancelled?.Invoke(this, EventArgs.Empty))),
            ("Doğrulama kodu", _code)));

        var forgotInfo = InfoLabel();
        forgotInfo.Text = "Hesabının e-posta adresini yaz, şifreni yenilemen için 6 haneli bir kod gönderelim.";
        _forgotPage.Controls.Add(BuildLayout(_forgotFeedback, Ui.Button("Kod Gönder", (_, _) => SendResetCode(resend: false), true), forgotInfo,
            Links(("Girişe dön", () => ShowPage(_loginPage))),
            ("E-posta", _forgotEmail)));

        var resetLayout = BuildLayout(_resetFeedback, Ui.Button("Şifreyi Yenile", (_, _) => FinishReset(), true), _resetInfo,
            Links(("Yeni kod gönder", () => SendResetCode(resend: true)), ("Girişe dön", () => ShowPage(_loginPage))),
            ("Doğrulama kodu", _resetCode), ("Yeni şifre", _resetPass), ("Yeni şifre (tekrar)", _resetPass2));
        new PasswordHint(_resetPass, _resetPass2).AddBelow(resetLayout, resetLayout.GetItemByControl(_resetPass2));
        _resetPage.Controls.Add(resetLayout);

        _code.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) ConfirmCode(); };
        _forgotEmail.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) SendResetCode(resend: false); };
        _resetPass2.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) FinishReset(); };
    }

    private static LabelControl InfoLabel()
    {
        var l = new LabelControl { AutoSizeMode = LabelAutoSizeMode.Vertical, Padding = Theme.Px(0, 4, 0, 6) };
        l.Appearance.ForeColor = Theme.Muted;
        l.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        l.Appearance.Options.UseForeColor = true;
        return l;
    }

    /// <summary>Düğmenin altındaki küçük bağlantılar.</summary>
    private static LabelControl Links(params (string text, Action click)[] links)
    {
        var l = new LabelControl
        {
            AllowHtmlString = true, AutoSizeMode = LabelAutoSizeMode.Vertical, Padding = Theme.Px(2, 6, 0, 0),
            Text = string.Join("      ", links.Select((x, i) => $"<href={i}>{x.text}</href>"))
        };
        l.HyperlinkClick += (_, e) => links[int.Parse(e.Link)].click();
        return l;
    }

    /// <summary>Giriş ve Kayıt sekmeleri birlikte görünür; kod adımlarında yalnızca o adımın sayfası kalır.</summary>
    private void ShowPage(XtraTabPage page)
    {
        page.PageVisible = true;
        _tabs.SelectedTabPage = page;
        var main = page == _loginPage || page == _regPage;
        foreach (XtraTabPage p in _tabs.TabPages)
            p.PageVisible = p == page || main && (p == _loginPage || p == _regPage);
        ClearFeedback();
    }

    private void ClearFeedback()
    {
        foreach (var f in new[] { _loginFeedback, _regFeedback, _codeFeedback, _forgotFeedback, _resetFeedback }) f.Clear();
    }

    /// <summary>Kod gönderir; gönderilirken form kapalı kalır. Sonuç yalnızca kullanıcı hâlâ bu sayfadaysa işlenir.</summary>
    private async void SendCode(CodePurpose purpose, string email, bool resend, FormFeedback feedback, Action sent)
    {
        if (_sending) return;
        _sending = true;
        var visit = _visit;
        ClearFeedback();
        _tabs.Enabled = false;
        string? error;
        try { error = await AppServices.Auth.SendCodeAsync(purpose, email, resend); }
        finally { _sending = false; _tabs.Enabled = true; }
        if (IsDisposed || visit != _visit) return;
        if (error != null) feedback.Error("Kod gönderilemedi", error);
        else sent();
    }

    /// <summary>Doğrulama adımını açar: oturumdaki hesabın adresine kod gider, kod onaylanınca akış devam eder.</summary>
    /// <param name="forPurchase">Doğrulanmamış hesapla satın almaya çalışıldı.</param>
    private void OpenVerify(bool forPurchase)
    {
        var email = AppServices.Auth.CurrentUser!.Email;
        _codeInfo.Text = $"{email} adresine 6 haneli bir kod gönderiyoruz. Kod {EmailCodes.Lifetime.TotalMinutes:0} dakika geçerli. Görünmüyorsa spam klasörüne bak.";
        _code.Text = "";
        ShowPage(_codePage);
        SendVerifyCode(resend: false, forPurchase);
    }

    private void SendVerifyCode(bool resend, bool forPurchase = false)
    {
        if (AppServices.Auth.CurrentUser is not { } user) return;
        void Message()
        {
            if (forPurchase) _codeFeedback.Error("Hesabınızı doğrulayın", "Satın alma için e-postana gelen kodu yaz. Onaylanınca satın alma kaldığı yerden devam eder.");
            else if (resend) _codeFeedback.Success("Yeni kod gönderildi", "Önceki kod artık geçerli değil.");
            else _codeFeedback.Success("Hesabın oluşturuldu", "Bilet ve otel satın alabilmek için e-postana gelen kodu yaz.");
        }
        SendCode(CodePurpose.ConfirmEmail, user.Email, resend, _codeFeedback, () =>
        {
            _codeInfo.Text = _codeInfo.Text.Replace("gönderiyoruz", "gönderdik");
            Message();
            _code.Focus();
        });
        if (_sending && !resend) Message();   // e-posta giderken de neden bu sayfanın açıldığı görünsün
    }

    private void ConfirmCode()
    {
        _codeFeedback.Clear();
        if (AppServices.Auth.ConfirmEmail(_code.Text, out var error)) { LoggedIn?.Invoke(this, EventArgs.Empty); return; }
        _codeFeedback.Error("Hesap doğrulanamadı", error);
    }

    private void OpenForgot()
    {
        _forgotEmail.Text = _loginEmail.Text.Trim();
        ShowPage(_forgotPage);
        if (!AppServices.Auth.UsesEmailCodes)
            _forgotFeedback.Error("E-posta gönderimi kapalı", "Bu bilgisayarda kod gönderilemiyor. Yönetici sana geçici şifre oluşturabilir.");
        BeginInvoke(() => _forgotEmail.Focus());
    }

    private void SendResetCode(bool resend)
    {
        var email = _forgotEmail.Text.Trim();
        SendCode(CodePurpose.ResetPassword, email, resend, resend ? _resetFeedback : _forgotFeedback, () =>
        {
            // Adresin kayıtlı olup olmadığı bilerek söylenmez
            _resetInfo.Text = $"{email} doğrulanmış bir hesaba aitse 6 haneli kod gönderildi. Görünmüyorsa spam klasörüne bak.";
            _resetCode.Text = _resetPass.Text = _resetPass2.Text = "";
            ShowPage(_resetPage);
            if (resend) _resetFeedback.Success("Yeni kod istendi", "Önceki kod artık geçerli değil.");
            _resetCode.Focus();
        });
    }

    private void FinishReset()
    {
        _resetFeedback.Clear();
        if (_resetPass.Text != _resetPass2.Text)
        {
            _resetFeedback.Error("Şifreler eşleşmiyor", "\"Yeni şifre\" ve \"Yeni şifre (tekrar)\" alanlarına aynı şifreyi yaz.");
            return;
        }
        if (!AppServices.Auth.ResetPassword(_forgotEmail.Text, _resetCode.Text, _resetPass.Text, out var error))
        {
            _resetFeedback.Error("Şifre yenilenemedi", error);
            return;
        }
        _loginEmail.Text = _forgotEmail.Text.Trim();
        _loginPass.Text = _resetCode.Text = _resetPass.Text = _resetPass2.Text = "";
        ShowPage(_loginPage);
        _loginFeedback.Success("Şifren yenilendi", "Yeni şifrenle giriş yapabilirsin.");
        BeginInvoke(() => _loginPass.Focus());
    }

    // ---------- Sol: tanıtım bölümü

    private static LabelControl TextLabel(string text, float size, Color color, int height, FontStyle style = FontStyle.Regular)
    {
        var l = new LabelControl { Text = text, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = Theme.Px(height) };
        l.Appearance.Font = Theme.Font(size, style);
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
        _heroBox.Controls.Add(TextLabel("✈ BiletRota", 30f, Color.White, 62, FontStyle.Bold));
        _heroBox.Controls.Add(_reason);
        _hero.Controls.Add(_heroBox);
    }

    // ---------- Sağ: form bölümü

    private void BuildForm()
    {
        Theme.Back(_formSide, Theme.Surface);
        Theme.Back(_formBox, Theme.Surface);
        _formBox.Size = new Size(Theme.Px(420), Theme.Px(660));   // hata kutusu ve şifre ipucu için yer

        var back = Ui.Button("← Vazgeç, geri dön", (_, _) => Cancelled?.Invoke(this, EventArgs.Empty));
        back.Dock = DockStyle.Bottom;
        var tabsHost = new PanelControl { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder, Padding = Theme.Px(0, 0, 0, 14) };
        Theme.Back(tabsHost, Theme.Surface);
        tabsHost.Controls.Add(_tabs);

        _formBox.Controls.Add(tabsHost);
        _formBox.Controls.Add(Gap(6, Theme.Surface));
        _formBox.Controls.Add(TextLabel("Hesabına giriş yap ya da birkaç saniyede yeni hesap oluştur.", 10.5f, Theme.Muted, 30));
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
        _visit++;
        _loginPass.Text = _regPass.Text = _regPass2.Text = _code.Text = _resetCode.Text = _resetPass.Text = _resetPass2.Text = "";
        ShowPage(register ? _regPage : _loginPage);
        Arrange();
        BeginInvoke(() => (register ? _regName : _loginEmail).Focus());
    }

    /// <summary>Sayfa, doğrulanmamış hesapla satın almaya çalışınca açıldı.</summary>
    public void PrepareVerify()
    {
        _reason.Text = "🔒  Satın alma için önce hesabını doğrula.";
        _visit++;
        Arrange();
        OpenVerify(forPurchase: true);
    }

    private static LayoutControl BuildLayout(FormFeedback feedback, SimpleButton button, LabelControl? info, LabelControl? links,
        params (string caption, Control editor)[] fields)
    {
        var lc = new LayoutControl { Dock = DockStyle.Fill };
        lc.Root.GroupBordersVisible = false;
        if (info != null) lc.Root.AddItem("", info).TextVisible = false;
        foreach (var (caption, editor) in fields)
        {
            var item = lc.Root.AddItem(caption, editor);
            item.TextLocation = DevExpress.Utils.Locations.Top;
        }
        feedback.Attach(lc);   // uyarı kutusu düğmenin hemen üstünde
        var bi = lc.Root.AddItem("", button);
        bi.TextVisible = false;
        bi.SizeConstraintsType = SizeConstraintsType.Custom;
        bi.MinSize = Theme.Scaled(100, 42);
        bi.MaxSize = Theme.Scaled(0, 42);
        if (links != null) lc.Root.AddItem("", links).TextVisible = false;
        lc.Root.AddItem(new EmptySpaceItem());
        return lc;
    }

    private void DoLogin()
    {
        _loginFeedback.Clear();
        if (AppServices.Auth.Login(_loginEmail.Text, _loginPass.Text, out var error))
        {
            LoggedIn?.Invoke(this, EventArgs.Empty);
            return;
        }
        // Hangi bilginin yanlış olduğu bilerek söylenmez
        _loginFeedback.Error("Giriş yapılamadı", error);
    }

    private void DoRegister()
    {
        _regFeedback.Clear();
        // Şifre tekrarı yalnızca ekranda var: önce burada kontrol edilir
        if (_regPass.Text.Length > 0 && _regPass2.Text.Length == 0)
        {
            _regFeedback.Error("Kayıt tamamlanamadı", "Şifreni onaylamak için \"Şifre (tekrar)\" alanına bir kez daha yaz.");
            return;
        }
        if (_regPass.Text != _regPass2.Text)
        {
            _regFeedback.Error("Şifreler eşleşmiyor", "\"Şifre\" ve \"Şifre (tekrar)\" alanlarına aynı şifreyi yaz.");
            return;
        }
        if (!AppServices.Auth.Register(_regName.Text, _regEmail.Text, _regPass.Text, out var error))
        {
            switch (AppServices.Auth.LastErrorField)
            {
                case AuthField.EmailTaken:
                    _regFeedback.Error("Bu e-posta zaten kayıtlı",
                        $"{_regEmail.Text.Trim()} adresiyle daha önce hesap açılmış. Şifreni hatırlıyorsan giriş yapabilirsin.",
                        "login", "Bu e-postayla giriş yap");
                    break;
                case AuthField.Name:
                    _regFeedback.Error("Ad soyad eksik", error);
                    break;
                case AuthField.Email:
                    _regFeedback.Error("E-posta adresini kontrol et", error);
                    break;
                case AuthField.Password:
                    _regFeedback.Error("Şifre yeterince güçlü değil", error);
                    break;
                default:
                    _regFeedback.Error("Kayıt tamamlanamadı", error);
                    break;
            }
            return;
        }
        AppServices.Auth.Login(_regEmail.Text, _regPass.Text, out _);
        _regName.Text = _regEmail.Text = _regPass.Text = _regPass2.Text = "";
        // E-posta gönderimi açıksa kod gönderilir; hesap açıktır ama doğrulanana kadar satın alma yapılamaz
        if (AppServices.Auth.MustVerify) { OpenVerify(forPurchase: false); return; }
        Ui.Info(FindForm(), $"Hoş geldin {AppServices.Auth.CurrentUser?.FullName}! Hesabın oluşturuldu." +
            (AppServices.Auth.CurrentUser?.IsAdmin == true ? "\n\nBu bilgisayardaki ilk hesap olduğu için yönetici yetkisi de verildi." : ""));
        LoggedIn?.Invoke(this, EventArgs.Empty);
    }
}
