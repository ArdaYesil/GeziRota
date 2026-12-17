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
    private AccordionControlElement? _profileItem;
    private AccordionControlElement? _accountGroup;

    /// <summary>Yalnızca giriş yapmış kullanıcıya açık sayfalar.</summary>
    private static readonly string[] AccountKeys = ["bookings", "plans"];
    private string? _currentKey;
    private const string LoginKey = "login";
    private string _returnKey = "discover";
    private Action? _afterLogin;

    public MainForm()
    {
        Text = "GeziRota – Bilet & Tatil Planlayıcı";
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(Theme.Px(1200), Theme.Px(720));
        Theme.Back(_host, Theme.Background);

        // ---- Menü
        var gezi = Group("GEZİ");
        gezi.Elements.Add(NavItem("Keşfet", "discover", () => new DiscoverView(), Icons.Discover));
        gezi.Elements.Add(NavItem("Bilet Ara", "tickets", () => new TicketSearchView(), Icons.Ticket));
        gezi.Elements.Add(NavItem("Otel Ara", "hotels", () => new HotelSearchView(), Icons.Hotel));
        gezi.Elements.Add(NavItem("AI Asistan", "assistant", () => new AssistantView(), Icons.Assistant));

        // Hesap bölümü yalnızca giriş yapılınca görünür (UpdateStatus)
        var hesap = _accountGroup = Group("HESABIM");
        hesap.Elements.Add(NavItem("Rezervasyonlarım", "bookings", () => new BookingsView(), Icons.Suitcase));
        hesap.Elements.Add(NavItem("Gezi Planlarım", "plans", () => new PlansView(), Icons.Map));
        void OpenProfile()
        {
            using var f = new ProfileForm();
            f.ShowDialog(this);
        }
        _profileItem = ActionItem("Profilim", Icons.User, () =>
        {
            if (LoginView.EnsureLoggedIn(this, "Profilini görmek için giriş yap.", OpenProfile)) OpenProfile();
        });
        hesap.Elements.Add(_profileItem);

        var app = Group("UYGULAMA");
        app.Elements.Add(ActionItem("Ayarlar", Icons.Settings, () =>
        {
            using var f = new SettingsForm();
            if (f.ShowDialog(this) == DialogResult.OK) UpdateStatus();
        }));

        _menu.Elements.AddRange([gezi, hesap, app]);
        _menu.AllowItemSelection = true;
        _menu.ExpandElementMode = ExpandElementMode.Multiple;
        _menu.ScrollBarMode = ScrollBarMode.Hidden;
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

    private static AccordionControlElement Group(string text) =>
        new(ElementStyle.Group) { Text = text, Expanded = true };

    private AccordionControlElement NavItem(string text, string key, Func<Control> factory, DevExpress.Utils.Svg.SvgImage svg)
    {
        var e = new AccordionControlElement(ElementStyle.Item) { Text = text, Tag = key, Height = Theme.Px(42) };
        e.ImageOptions.SvgImage = svg;
        e.ImageOptions.SvgImageSize = new Size(22, 22);
        e.Click += (_, _) => Show(key);
        _factories[key] = factory;
        _navItems[key] = e;
        return e;
    }

    private AccordionControlElement ActionItem(string text, DevExpress.Utils.Svg.SvgImage svg, Action action)
    {
        var e = new AccordionControlElement(ElementStyle.Item) { Text = text, Height = Theme.Px(42) };
        e.ImageOptions.SvgImage = svg;
        e.ImageOptions.SvgImageSize = new Size(22, 22);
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
        a.Group.Normal.Font = new Font(Theme.FontName, 8.5f, FontStyle.Bold);
        a.Group.Normal.Options.UseForeColor = a.Group.Normal.Options.UseFont = true;
        a.Group.Hovered.ForeColor = Color.White;
        a.Group.Hovered.Options.UseForeColor = true;

        a.Item.Normal.ForeColor = Color.FromArgb(230, 242, 244);
        a.Item.Normal.Font = new Font(Theme.FontName, 10f);
        a.Item.Normal.Options.UseForeColor = a.Item.Normal.Options.UseFont = true;
        a.Item.Hovered.BackColor = Color.FromArgb(18, 96, 110);
        a.Item.Hovered.ForeColor = Color.White;
        a.Item.Hovered.Options.UseBackColor = a.Item.Hovered.Options.UseForeColor = true;
        a.Item.Pressed.BackColor = Theme.Primary;
        a.Item.Pressed.ForeColor = Color.White;
        a.Item.Pressed.Font = new Font(Theme.FontName, 10f, FontStyle.Bold);
        a.Item.Pressed.Options.UseBackColor = a.Item.Pressed.Options.UseForeColor = a.Item.Pressed.Options.UseFont = true;
    }

    private static Control Brand()
    {
        var p = new PanelControl { Dock = DockStyle.Top, Height = Theme.Px(86), BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Padding = Theme.Px(20, 18, 12, 8) };
        Theme.Back(p, Theme.PrimaryDark);
        var sub = new LabelControl { Text = "Bilet && Tatil Planlayıcı", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = Theme.Px(20) };
        sub.Appearance.ForeColor = Color.FromArgb(150, 196, 202);
        sub.Appearance.Options.UseForeColor = true;
        var logo = new LabelControl { Text = "✈ GeziRota", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = Theme.Px(36) };
        logo.Appearance.Font = new Font(Theme.FontName, 18f, FontStyle.Bold);
        logo.Appearance.ForeColor = Color.White;
        logo.Appearance.Options.UseFont = logo.Appearance.Options.UseForeColor = true;
        p.Controls.Add(sub);
        p.Controls.Add(logo);
        return p;
    }

    private Control UserBox()
    {
        var p = new PanelControl { Dock = DockStyle.Bottom, Height = Theme.Px(150), BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Padding = Theme.Px(16, 12, 16, 14) };
        Theme.Back(p, Color.FromArgb(7, 58, 68));

        _userName.Dock = DockStyle.Top;
        _userName.AutoSizeMode = LabelAutoSizeMode.None;
        _userName.Height = Theme.Px(24);
        _userName.Appearance.Font = new Font(Theme.FontName, 10.5f, FontStyle.Bold);
        _userName.Appearance.ForeColor = Color.White;
        _userName.Appearance.Options.UseFont = _userName.Appearance.Options.UseForeColor = true;
        _userName.Appearance.TextOptions.Trimming = DevExpress.Utils.Trimming.EllipsisCharacter;

        _aiInfo.Dock = DockStyle.Top;
        _aiInfo.AutoSizeMode = LabelAutoSizeMode.None;
        _aiInfo.Height = Theme.Px(52);
        _aiInfo.Appearance.ForeColor = Color.FromArgb(150, 196, 202);
        _aiInfo.Appearance.Font = new Font(Theme.FontName, 8.5f);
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
        else ShowLogin("GeziRota hesabına giriş yap ya da yeni hesap oluştur.", null);
    }

    /// <summary>
    /// Giriş sayfasını içerik alanında açar. Giriş yapılınca önceki sayfaya dönülür ve
    /// <paramref name="then"/> (ör. yarım kalan satın alma) çalıştırılır.
    /// </summary>
    public void ShowLogin(string? reason, Action? then)
    {
        if (_currentKey != LoginKey) _returnKey = _currentKey ?? "discover";
        _afterLogin = then;
        if (!_factories.ContainsKey(LoginKey))
            _factories[LoginKey] = () =>
            {
                var v = new LoginView();
                v.LoggedIn += (_, _) =>
                {
                    var next = _afterLogin;
                    _afterLogin = null;
                    Show(_returnKey);
                    next?.Invoke();
                };
                v.Cancelled += (_, _) => { _afterLogin = null; Show(_returnKey); };
                return v;
            };
        Show(LoginKey);
        ((LoginView)_views[LoginKey]).Prepare(reason);
    }

    private void Show(string key)
    {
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
        // Çıkış yapılınca hesap sayfasında kalınmasın
        if (u == null && _currentKey != null && AccountKeys.Contains(_currentKey)) Show("discover");
        if (u == null && AccountKeys.Contains(_returnKey)) _returnKey = "discover";
        _aiInfo.Text = (AiService.HasExplicitKey ? "🤖 Yapay zekâ: Claude" : "🤖 AI anahtarı yok · çevrimdışı öneri") + "\n" +
                       (AppServices.Flights.IsConfigured ? "✈ Uçuşlar: Ignav (gerçek fiyat)" : "✈ Uçuşlar: örnek veri");
    }
}
