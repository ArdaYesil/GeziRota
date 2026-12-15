using DevExpress.XtraBars;
using DevExpress.XtraBars.Ribbon;
using DevExpress.XtraEditors;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>Ana pencere: Ribbon menü + içerik alanı + durum çubuğu.</summary>
public class MainForm : RibbonForm
{
    private readonly RibbonControl _ribbon = new();
    private readonly RibbonStatusBar _status = new();
    private readonly PanelControl _host = new() { Dock = DockStyle.Fill, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
    private readonly Dictionary<string, Control> _views = new();
    private readonly BarButtonItem _btnLogin;
    private readonly BarButtonItem _btnProfile;
    private readonly BarStaticItem _userInfo = new();
    private readonly BarStaticItem _aiInfo = new();
    private readonly List<BarButtonItem> _navButtons = new();

    public MainForm()
    {
        Text = "GeziRota – Bilet & Tatil Planlayıcı";
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(1150, 720);

        _ribbon.Dock = DockStyle.Top;
        _ribbon.ShowApplicationButton = DevExpress.Utils.DefaultBoolean.False;
        _ribbon.ShowToolbarCustomizeItem = false;
        _ribbon.RibbonStyle = RibbonControlStyle.Office2019;
        _ribbon.ShowPageHeadersMode = ShowPageHeadersMode.Hide;
        _status.Ribbon = _ribbon;

        var page = new RibbonPage("GeziRota");
        var nav = new RibbonPageGroup("Gezi") { AllowTextClipping = false };
        var account = new RibbonPageGroup("Hesabım") { AllowTextClipping = false };
        var other = new RibbonPageGroup("Uygulama") { AllowTextClipping = false };
        page.Groups.AddRange([nav, account, other]);
        _ribbon.Pages.Add(page);

        nav.ItemLinks.Add(NavButton("Keşfet (AI)", "discover", () => new DiscoverView(), Icons.Discover));
        nav.ItemLinks.Add(NavButton("Bilet Ara", "tickets", () => new TicketSearchView(), Icons.Ticket));
        nav.ItemLinks.Add(NavButton("Otel Ara", "hotels", () => new HotelSearchView(), Icons.Hotel));
        nav.ItemLinks.Add(NavButton("AI Asistan", "assistant", () => new AssistantView(), Icons.Assistant));
        account.ItemLinks.Add(NavButton("Rezervasyonlarım", "bookings", () => new BookingsView(), Icons.Suitcase));
        account.ItemLinks.Add(NavButton("Gezi Planlarım", "plans", () => new PlansView(), Icons.Map));

        _btnLogin = new BarButtonItem(_ribbon.Manager, "Giriş Yap") { RibbonStyle = RibbonItemStyles.Large };
        _btnLogin.ImageOptions.SvgImage = Icons.User;
        _btnLogin.ItemClick += (_, _) =>
        {
            if (AppServices.Auth.IsLoggedIn)
            {
                if (XtraMessageBox.Show(this, "Çıkış yapılsın mı?", "Çıkış", MessageBoxButtons.YesNo) == DialogResult.Yes)
                    AppServices.Auth.Logout();
            }
            else LoginForm.EnsureLoggedIn(this, "GeziRota hesabına giriş yap.");
        };
        account.ItemLinks.Add(_btnLogin);

        _btnProfile = new BarButtonItem(_ribbon.Manager, "Profilim") { RibbonStyle = RibbonItemStyles.Large };
        _btnProfile.ImageOptions.SvgImage = Icons.User;
        _btnProfile.ItemClick += (_, _) =>
        {
            if (!LoginForm.EnsureLoggedIn(this, "Profilini görmek için giriş yap.")) return;
            using var f = new ProfileForm();
            f.ShowDialog(this);
        };
        account.ItemLinks.Add(_btnProfile);

        var settings = new BarButtonItem(_ribbon.Manager, "Ayarlar") { RibbonStyle = RibbonItemStyles.Large };
        settings.ImageOptions.SvgImage = Icons.Settings;
        settings.ItemClick += (_, _) =>
        {
            using var f = new SettingsForm();
            if (f.ShowDialog(this) == DialogResult.OK) UpdateStatus();
        };
        other.ItemLinks.Add(settings);

        var skins = new SkinDropDownButtonItem(_ribbon.Manager) { Caption = "Tema", RibbonStyle = RibbonItemStyles.Large };
        other.ItemLinks.Add(skins);

        _status.ItemLinks.Add(_userInfo);
        _status.ItemLinks.Add(_aiInfo);

        Controls.Add(_host);
        Controls.Add(_status);
        Controls.Add(_ribbon);
        Ribbon = _ribbon;
        StatusBar = _status;

        AppServices.Auth.SessionChanged += (_, _) => UpdateStatus();
        UpdateStatus();
        Show("discover", () => new DiscoverView());
    }

    private BarButtonItem NavButton(string caption, string key, Func<Control> factory, DevExpress.Utils.Svg.SvgImage svg)
    {
        var b = new BarButtonItem(_ribbon.Manager, caption)
        {
            RibbonStyle = RibbonItemStyles.Large,
            ButtonStyle = BarButtonStyle.Check,
            GroupIndex = 1,
            Tag = key
        };
        b.ImageOptions.SvgImage = svg;
        b.ItemClick += (_, _) => Show(key, factory);
        _navButtons.Add(b);
        return b;
    }


    private void Show(string key, Func<Control> factory)
    {
        if (!_views.TryGetValue(key, out var view))
        {
            Cursor = Cursors.WaitCursor;
            try { view = factory(); }
            finally { Cursor = Cursors.Default; }
            _views[key] = view;
            _host.Controls.Add(view);
        }
        view.BringToFront();
        view.Visible = true;
        foreach (var b in _navButtons) b.Down = (string)b.Tag == key;
        if (view is AccountViewBase acc) acc.RefreshView();
    }

    private void UpdateStatus()
    {
        var u = AppServices.Auth.CurrentUser;
        _userInfo.Caption = u == null ? "👤 Misafir (satın almak için giriş yap)" : $"👤 {u.FullName}  ({u.Email})";
        _btnLogin.Caption = u == null ? "Giriş Yap" : "Çıkış Yap";
        _btnProfile.Enabled = u != null;
        _aiInfo.Caption = AiService.HasExplicitKey
            ? $"🤖 Yapay zekâ: Claude ({AiService.Model})"
            : "🤖 Yapay zekâ: API anahtarı yok – ant oturumu denenir, yoksa çevrimdışı öneri";
    }
}
