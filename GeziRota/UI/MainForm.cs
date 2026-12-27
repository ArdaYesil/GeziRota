using DevExpress.XtraBars.Navigation;
using DevExpress.XtraEditors;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>Ana pencere: solda koyu turkuaz menü, sağda açık renkli içerik alanı.</summary>
public class MainForm : XtraForm
{
    private const int SideWidth = 256;

    private readonly AccordionControl _menu = new() { Dock = DockStyle.Fill };
    private readonly PanelControl _host = new() { Dock = DockStyle.Fill, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
    private readonly Dictionary<string, Control> _views = new();
    private readonly Dictionary<string, AccordionControlElement> _navItems = new();
    private readonly LabelControl _userName = new();
    private readonly LabelControl _aiInfo = new();
    private readonly SimpleButton _btnLogin;
    private AccordionControlElement? _guestGroup;
    private AccordionControlElement? _accountGroup;
    private AccordionControlElement? _adminGroup;

    /// <summary>Yalnızca giriş yapmış kullanıcıya açık sayfalar.</summary>
    private static readonly string[] AccountKeys = ["account", "mytrips", "bookings", "plans", "admin", "mail", "database", "checkout"];

    /// <summary>Yalnızca admine açık sayfalar.</summary>
    private static readonly string[] AdminKeys = ["admin", "mail", "database"];
    private string? _currentKey;
    private const string LoginKey = "login";
    private string _returnKey = "discover";
    private string? _afterLoginKey;
    private Action? _afterLogin;

    public MainForm()
    {
        Text = "BiletRota – Bilet & Tatil Planlayıcı";
        WindowState = FormWindowState.Maximized;
        // En küçük boy hiçbir zaman ekrandan büyük olmasın; yoksa sayfanın altı görünmez
        var screen = Screen.PrimaryScreen!.WorkingArea.Size;
        MinimumSize = new Size(Math.Min(Theme.Px(1200), screen.Width), Math.Min(Theme.Px(720), screen.Height));
        Theme.Back(_host, Theme.Background);

        // ---- Menü
        var gezi = Group("GEZİ");
        gezi.Elements.Add(NavItem("Keşfet", "discover", () => new DiscoverView(), Icons.Discover));
        gezi.Elements.Add(NavItem("Bilet Ara", "tickets", () => new TicketSearchView(), Icons.Ticket));
        gezi.Elements.Add(NavItem("Otel Ara", "hotels", () => new HotelSearchView(), Icons.Hotel));
        gezi.Elements.Add(NavItem("AI Asistan", "assistant", () => new AssistantView(), Icons.Assistant));

        // Misafir: giriş yap / kayıt ol. Üye: hesap sayfaları. Hangisinin görüneceğini UpdateStatus belirler.
        var misafir = _guestGroup = Group("HESAP");
        misafir.Elements.Add(ActionItem("Giriş Yap", Icons.Login, () => ShowLogin(null, null, register: false, afterKey: "account")));
        misafir.Elements.Add(ActionItem("Kayıt Ol", Icons.Register, () => ShowLogin("Birkaç saniyede ücretsiz hesap oluştur.", null, register: true, afterKey: "account")));

        var hesap = _accountGroup = Group("HESABIM");
        hesap.Elements.Add(NavItem("Hesabım", "account", () => new AccountView(), Icons.Account));
        hesap.Elements.Add(NavItem("Seferlerim", "mytrips", () => new MyTripsView(), Icons.MyTrips));
        hesap.Elements.Add(NavItem("Rezervasyonlarım", "bookings", () => new BookingsView(), Icons.Suitcase));
        hesap.Elements.Add(NavItem("Gezi Planlarım", "plans", () => new PlansView(), Icons.Map));

        // Yönetim bölümü yalnızca admin yetkisi olan kullanıcıya görünür
        var yonetim = _adminGroup = Group("YÖNETİM");
        yonetim.Elements.Add(NavItem("Admin Paneli", "admin", () => new AdminView(), Icons.Admin));
        yonetim.Elements.Add(ActionItem("API Anahtarları", Icons.Settings, () =>
        {
            using var f = new SettingsForm();
            if (f.ShowDialog(this) == DialogResult.OK) UpdateStatus();
        }));

        yonetim.Elements.Add(NavItem("E-posta Ayarları", "mail", () => new MailSettingsView(), Icons.Mail));
        yonetim.Elements.Add(NavItem("Veritabanı", "database", () => new DatabaseView(), Icons.Database));

        _menu.Elements.AddRange([gezi, yonetim, misafir, hesap]);
        _menu.AllowItemSelection = true;
        _menu.ExpandElementMode = ExpandElementMode.Multiple;
        _menu.ScrollBarMode = ScrollBarMode.Touch;   // sığmazsa fareyle kaydırılır
        StyleMenu();

        // ---- Sol panel: logo + menü + kullanıcı kutusu
        var side = new PanelControl { Dock = DockStyle.Left, Width = Theme.Px(SideWidth), BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        Theme.Back(side, Theme.PrimaryDark);
        side.Controls.Add(_menu);
        side.Controls.Add(Brand());
        _btnLogin = Ui.AccentButton("Giriş Yap", (_, _) => ToggleLogin());
        side.Controls.Add(UserBox());

        Controls.Add(_host);
        Controls.Add(side);

        AppServices.Auth.SessionChanged += (_, _) => UpdateStatus();
        UpdateStatus();
        Show("discover");
    }

    // ---------- Menü yapımı

    private readonly Dictionary<string, Func<Control>> _factories = new();

    /// <summary>Menü, Windows ölçeğini satır boyuna kendisi uygular; Px kullanılırsa iki kez büyür.</summary>
    private static int MenuItemHeight => Theme.Scaled(0, 40).Height;

    private static AccordionControlElement Group(string text) =>
        new(ElementStyle.Group) { Text = text, Expanded = true };

    private AccordionControlElement NavItem(string text, string key, Func<Control> factory, DevExpress.Utils.Svg.SvgImage svg)
    {
        var e = new AccordionControlElement(ElementStyle.Item) { Text = text, Tag = key, Height = MenuItemHeight };
        e.ImageOptions.SvgImage = svg;
        e.ImageOptions.SvgImageSize = Theme.Scaled(22, 22);
        e.Click += (_, _) => Show(key);
        _factories[key] = factory;
        _navItems[key] = e;
        return e;
    }

    private AccordionControlElement ActionItem(string text, DevExpress.Utils.Svg.SvgImage svg, Action action)
    {
        var e = new AccordionControlElement(ElementStyle.Item) { Text = text, Height = MenuItemHeight };
        e.ImageOptions.SvgImage = svg;
        e.ImageOptions.SvgImageSize = Theme.Scaled(22, 22);
        e.Click += (_, _) =>
        {
            action();
            // Diyalog kapandıktan sonra seçim açık olan ekranda kalsın
            if (_currentKey != null) _menu.SelectedElement = _navItems.GetValueOrDefault(_currentKey);
        };
        return e;
    }

    private void StyleMenu()
    {
        var a = _menu.Appearance;
        a.AccordionControl.BackColor = Theme.PrimaryDark;
        a.AccordionControl.Options.UseBackColor = true;

        a.Group.Normal.ForeColor = Color.FromArgb(150, 196, 202);
        a.Group.Normal.Font = Theme.Font(8.5f, FontStyle.Bold);
        a.Group.Normal.Options.UseForeColor = a.Group.Normal.Options.UseFont = true;
        a.Group.Hovered.ForeColor = Color.White;
        a.Group.Hovered.Options.UseForeColor = true;

        a.Item.Normal.ForeColor = Color.FromArgb(230, 242, 244);
        a.Item.Normal.Font = Theme.Font(10f);
        a.Item.Normal.Options.UseForeColor = a.Item.Normal.Options.UseFont = true;
        a.Item.Hovered.BackColor = Color.FromArgb(18, 96, 110);
        a.Item.Hovered.ForeColor = Color.White;
        a.Item.Hovered.Options.UseBackColor = a.Item.Hovered.Options.UseForeColor = true;
        a.Item.Pressed.BackColor = Theme.Primary;
        a.Item.Pressed.ForeColor = Color.White;
        a.Item.Pressed.Font = Theme.Font(10f, FontStyle.Bold);
        a.Item.Pressed.Options.UseBackColor = a.Item.Pressed.Options.UseForeColor = a.Item.Pressed.Options.UseFont = true;
    }

    private static Control Brand()
    {
        var p = new PanelControl { Dock = DockStyle.Top, Height = Theme.Px(78), BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Padding = Theme.Px(20, 14, 12, 6) };
        Theme.Back(p, Theme.PrimaryDark);
        var sub = new LabelControl { Text = "Bilet && Tatil Planlayıcı", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = Theme.Px(20) };
        sub.Appearance.ForeColor = Color.FromArgb(150, 196, 202);
        sub.Appearance.Options.UseForeColor = true;
        var logo = new LabelControl { Text = "✈ BiletRota", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = Theme.Px(36) };
        logo.Appearance.Font = Theme.Font(18f, FontStyle.Bold);
        logo.Appearance.ForeColor = Color.White;
        logo.Appearance.Options.UseFont = logo.Appearance.Options.UseForeColor = true;
        p.Controls.Add(sub);
        p.Controls.Add(logo);
        return p;
    }

    private Control UserBox()
    {
        var p = new PanelControl { Dock = DockStyle.Bottom, Height = Theme.Px(128), BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Padding = Theme.Px(16, 10, 16, 12) };
        Theme.Back(p, Color.FromArgb(7, 58, 68));

        _userName.Dock = DockStyle.Top;
        _userName.AutoSizeMode = LabelAutoSizeMode.None;
        _userName.Height = Theme.Px(24);
        _userName.Appearance.Font = Theme.Font(10.5f, FontStyle.Bold);
        _userName.Appearance.ForeColor = Color.White;
        _userName.Appearance.Options.UseFont = _userName.Appearance.Options.UseForeColor = true;
        _userName.Appearance.TextOptions.Trimming = DevExpress.Utils.Trimming.EllipsisCharacter;
        _userName.Cursor = Cursors.Hand;
        _userName.Click += (_, _) => { if (AppServices.Auth.IsLoggedIn) Show("account"); else ToggleLogin(); };

        _aiInfo.Dock = DockStyle.Top;
        _aiInfo.AutoSizeMode = LabelAutoSizeMode.None;
        _aiInfo.Height = Theme.Px(40);
        _aiInfo.Appearance.ForeColor = Color.FromArgb(150, 196, 202);
        _aiInfo.Appearance.Font = Theme.Font(8.5f);
        _aiInfo.Appearance.Options.UseForeColor = _aiInfo.Appearance.Options.UseFont = true;
        _aiInfo.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;

        _btnLogin.Dock = DockStyle.Bottom;
        p.Controls.Add(_aiInfo);
        p.Controls.Add(_userName);
        p.Controls.Add(_btnLogin);
        return p;
    }

    // ---------- Davranış

    private void ToggleLogin()
    {
        if (AppServices.Auth.IsLoggedIn)
        {
            if (XtraMessageBox.Show(this, "Çıkış yapılsın mı?", "Çıkış", MessageBoxButtons.YesNo) == DialogResult.Yes)
                AppServices.Auth.Logout();
        }
        else ShowLogin(null, null, afterKey: "account");
    }

    private const string CheckoutKey = "checkout";
    private string _checkoutReturnKey = "discover";

    /// <summary>Ödeme sayfasını sepetteki ürünlerle açar (giriş kontrolü CheckoutView.Buy'da yapılır).</summary>
    public void ShowCheckout(List<Models.CartItem> items)
    {
        if (_currentKey != CheckoutKey && _currentKey != LoginKey) _checkoutReturnKey = _currentKey ?? "discover";
        if (!_factories.ContainsKey(CheckoutKey))
            _factories[CheckoutKey] = () =>
            {
                var v = new CheckoutView();
                v.NavigateRequested += key => Show(key == "back" ? _checkoutReturnKey : key);
                return v;
            };
        Show(CheckoutKey);
        ((CheckoutView)_views[CheckoutKey]).Start(items);
    }

    /// <summary>Başka bir ekrandan (ör. Seferlerim'deki "Bilet Ara") sayfa açmak için.</summary>
    public void Navigate(string key)
    {
        if (_factories.ContainsKey(key)) Show(key);
    }

    /// <summary>
    /// Giriş sayfasını içerik alanında açar. Giriş yapılınca <paramref name="afterKey"/> verildiyse o sayfaya,
    /// yoksa önceki sayfaya dönülür ve <paramref name="then"/> (ör. yarım kalan satın alma) çalıştırılır.
    /// </summary>
    public void ShowLogin(string? reason, Action? then, bool register = false, string? afterKey = null)
    {
        OpenLoginView(then, afterKey).Prepare(reason, register);
    }

    /// <summary>
    /// Doğrulanmamış hesapla satın almaya çalışınca açılır: "Hesabınızı doğrulayın" uyarısı ve kod alanı.
    /// Kod onaylanınca yarım kalan satın alma (<paramref name="then"/>) devam eder.
    /// </summary>
    public void ShowVerify(Action then) => OpenLoginView(then, null).PrepareVerify();

    private LoginView OpenLoginView(Action? then, string? afterKey)
    {
        if (_currentKey != LoginKey) _returnKey = _currentKey ?? "discover";
        _afterLogin = then;
        _afterLoginKey = afterKey;
        if (!_factories.ContainsKey(LoginKey))
            _factories[LoginKey] = () =>
            {
                var v = new LoginView();
                v.LoggedIn += (_, _) =>
                {
                    var next = _afterLogin;
                    _afterLogin = null;
                    Show(_afterLoginKey ?? _returnKey);
                    next?.Invoke();
                };
                v.Cancelled += (_, _) => { _afterLogin = null; Show(_returnKey); };
                return v;
            };
        Show(LoginKey);
        return (LoginView)_views[LoginKey];
    }

    private void Show(string key)
    {
        if (AdminKeys.Contains(key) && !AppServices.Admin.IsAdmin) key = "discover";
        if (!_views.TryGetValue(key, out var view))
        {
            Cursor = Cursors.WaitCursor;
            try { view = _factories[key](); }
            finally { Cursor = Cursors.Default; }
            _views[key] = view;
            _host.Controls.Add(view);
        }
        _currentKey = key;
        foreach (var other in _views.Values) other.Visible = other == view;
        view.BringToFront();
        _menu.SelectedElement = _navItems.GetValueOrDefault(key);
        if (view is AccountViewBase acc) acc.RefreshView();
    }

    private void UpdateStatus()
    {
        var u = AppServices.Auth.CurrentUser;
        _userName.Text = u == null ? "👤 Misafir" : $"👤 {u.FullName}";
        _userName.ToolTip = u?.Email ?? "Satın almak için giriş yap";
        _btnLogin.Text = u == null ? "Giriş Yap / Kayıt Ol" : "Çıkış Yap";
        if (_accountGroup != null) _accountGroup.Visible = u != null;
        if (_guestGroup != null) _guestGroup.Visible = u == null;
        var isAdmin = u?.IsAdmin == true;
        if (_adminGroup != null) _adminGroup.Visible = isAdmin;
        // Admin olmayan biri (ör. başka hesapla giriş yapıldıysa) admin panelinde kalmasın
        if (!isAdmin && _currentKey != null && AdminKeys.Contains(_currentKey)) Show("discover");
        if (!isAdmin && AdminKeys.Contains(_returnKey)) _returnKey = "discover";
        if (!isAdmin && _afterLoginKey != null && AdminKeys.Contains(_afterLoginKey)) _afterLoginKey = null;
        // Çıkış yapılınca hesap sayfasında kalınmasın
        if (u == null && _currentKey != null && AccountKeys.Contains(_currentKey)) Show("discover");
        if (u == null && AccountKeys.Contains(_returnKey)) _returnKey = "discover";
        _aiInfo.Text = (AiService.HasKey ? "🤖 Yapay zekâ: Gemini" : "🤖 Yapay zekâ: çevrimdışı öneri") + "\n" +
                       (AppServices.Flights.IsConfigured ? "✈ Uçuşlar: Ignav (gerçek fiyat)" : "✈ Uçuşlar: örnek veri");
    }
}
