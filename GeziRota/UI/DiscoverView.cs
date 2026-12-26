using System.Text;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraLayout;
using DevExpress.XtraTab;
using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>
/// Keşfet: yapay zekâ kullanıcının isteğine göre yer önerir; seçilen yer için ulaşım biletleri,
/// oteller ve "bu bileti alırsan burada kalırsın" paket önerisi gösterilir.
/// </summary>
public class DiscoverView : XtraUserControl
{
    private readonly LookUpEdit _origin = new();
    private readonly DateEdit _start = new();
    private readonly DateEdit _end = new();
    private readonly SpinEdit _people = new();
    private readonly SpinEdit _budget = new();
    private readonly CheckedComboBoxEdit _interests = new();
    private readonly CheckEdit _domestic = new() { Text = "Sadece yurt içi" };
    private readonly MemoEdit _note = new();
    private readonly SimpleButton _btnAi;
    private readonly SimpleButton _btnRandom;
    private readonly MarqueeProgressBarControl _progress = new() { Height = 16 };

    private const int CardsHeight = 122;
    private readonly PanelControl _cardsPanel;
    private string? _warning;
    private readonly HtmlContentControl _recCards = new() { Dock = DockStyle.Fill };
    private readonly XtraTabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly HtmlContentControl _packageHtml = new() { Dock = DockStyle.Fill };
    private readonly MemoEdit _planMemo = new() { Dock = DockStyle.Fill };
    private readonly GridControl _tripGrid;
    private readonly GridView _tripView;
    private readonly GridControl _hotelGrid;
    private readonly GridView _hotelView;
    private readonly LabelControl _hotelFooter = OsmFooter("");
    private readonly GridControl _placeGrid;
    private readonly GridView _placeView;
    private readonly WikiCard _wikiCard = new() { Dock = DockStyle.Right, Width = Theme.Px(330) };
    private readonly HtmlContentControl _weatherHtml = new() { Dock = DockStyle.Fill };
    private readonly XtraTabPage _tabWeather = new() { Text = "🌤 Hava durumu" };
    private CancellationTokenSource? _weatherCts;
    private string _packageTemplate = "";
    private const string WeatherSlot = "<!--hava-->";
    private List<WeatherDay> _weatherDays = new();
    private DateTime? _openDay;   // saatleri açık olan gün
    private readonly XtraTabPage _tabPlaces = new() { Text = "📍 Gezilecek yerler" };
    private readonly XtraTabPage _tabPackage = new() { Text = "🎁 Paket" };
    private readonly XtraTabPage _tabPlan = new() { Text = "🗺 Gezi planı" };
    private readonly XtraTabPage _tabTrips = new() { Text = "🎫 Biletler" };
    private readonly XtraTabPage _tabHotels = new() { Text = "🏨 Oteller" };

    private TripRequest? _lastRequest;
    private List<Recommendation> _recs = new();
    private Recommendation? _current;
    private (Trip? o, Trip? b, Hotel? h) _package;
    private CancellationTokenSource? _cts;
    private LayoutControlItem? _progressItem;

    private static readonly (string tag, string label)[] InterestOptions =
    [
        ("deniz", "Deniz & plaj"), ("tarih", "Tarih"), ("doğa", "Doğa"), ("kültür", "Kültür & sanat"),
        ("gastronomi", "Yeme-içme"), ("gece", "Gece hayatı"), ("kayak", "Kayak & kış"),
        ("macera", "Macera & spor"), ("alışveriş", "Alışveriş"), ("sakin", "Sakin & dinlendirici")
    ];

    public DiscoverView()
    {
        Dock = DockStyle.Fill;
        Theme.Back(this, Theme.Background);

        // ---- Sol: istek formu
        _origin.Properties.DataSource = AppServices.Cities.All.Where(c => c.IsDomestic).ToList();
        _origin.Properties.DisplayMember = nameof(City.Name);
        _origin.Properties.ValueMember = nameof(City.Id);
        _origin.Properties.Columns.Add(new LookUpColumnInfo(nameof(City.Name), "Şehir"));
        _origin.Properties.Columns.Add(new LookUpColumnInfo(nameof(City.Region), "Bölge"));
        _origin.Properties.NullText = "";
        _origin.EditValue = AppServices.Cities.All.First(c => c.Name == "İstanbul").Id;

        _start.DateTime = DateTime.Today.AddDays(14);
        _end.DateTime = DateTime.Today.AddDays(18);
        _start.Properties.MinValue = DateTime.Today;
        _end.Properties.MinValue = DateTime.Today.AddDays(1);
        _start.EditValueChanged += (_, _) =>
        {
            if (_end.DateTime <= _start.DateTime) _end.DateTime = _start.DateTime.AddDays(3);
        };

        _people.Properties.MinValue = 1; _people.Properties.MaxValue = 9; _people.Properties.IsFloatValue = false;
        _people.Value = 2;
        _budget.Properties.MinValue = 0; _budget.Properties.MaxValue = 1_000_000; _budget.Properties.IsFloatValue = false;
        _budget.Properties.Increment = 1000;
        _budget.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Custom;
        _budget.Properties.DisplayFormat.FormatString = "#,##0 ₺";
        _budget.Properties.NullValuePrompt = "0 = sınırsız";
        _budget.Value = 25000;

        foreach (var (tag, label) in InterestOptions)
            _interests.Properties.Items.Add(tag, label);
        _interests.Properties.SeparatorChar = ',';
        _interests.Properties.NullText = "Seçiniz";
        _note.Properties.NullValuePrompt = "Örn: Kalabalıktan uzak, fotoğraf çekebileceğim, yürüyüş yapabileceğim bir yer…";

        _btnAi = Ui.Button("✨  Yapay Zekâ ile Öner", async (_, _) => await RunAsync(false), true);
        _btnRandom = Ui.Button("🎲  Rastgele Bir Yer Öner", async (_, _) => await RunAsync(true));

        var form = new LayoutControl { Dock = DockStyle.Fill };
        form.Root.GroupBordersVisible = false;
        form.Root.Padding = new DevExpress.XtraLayout.Utils.Padding(12, 12, 8, 8);
        AddItem(form, "Nereden yola çıkıyorsun?", _origin);
        AddPair(form, ("Gidiş", _start), ("Dönüş", _end));
        AddPair(form, ("Kişi", _people), ("Bütçe (ulaşım + otel)", _budget));
        AddItem(form, "Neleri seversin?", _interests);
        AddItem(form, "", _domestic).TextVisible = false;
        var noteItem = AddItem(form, "Aklındaki tatili anlat (isteğe bağlı)", _note);
        noteItem.SizeConstraintsType = SizeConstraintsType.Custom;
        noteItem.MinSize = Theme.Scaled(100, 90);
        noteItem.MaxSize = Theme.Scaled(0, 90);
        AddButton(form, _btnAi);
        AddButton(form, _btnRandom);
        _progressItem = AddItem(form, "", _progress);
        _progressItem.TextVisible = false;
        _progressItem.Visibility = DevExpress.XtraLayout.Utils.LayoutVisibility.Never;
        form.Root.AddItem(new EmptySpaceItem());

        var left = new PanelControl { Dock = DockStyle.Left, Width = Theme.Px(380), BorderStyle = BorderStyles.NoBorder };
        Theme.Back(left, Theme.Background);
        left.Controls.Add(Ui.Card(form, Theme.Px(24, 0, 12, 20)));
        left.Controls.Add(Ui.Header("✨  Nereye gitsem?", "Tercihlerini seç, sana uygun yerleri bulalım."));

        // ---- Sağ: öneri kartları + ayrıntı sekmeleri
        _recCards.HtmlTemplate.Styles = Theme.Css(CardCss);
        _recCards.ElementMouseClick += (_, e) =>
        {
            for (var el = e.Element; el != null; el = el.ParentElement)
                if (el.Id.StartsWith("rec-") && int.TryParse(el.Id[4..], out var i) && i < _recs.Count)
                {
                    ShowDetail(_recs[i]);
                    return;
                }
        };
        _recCards.Cursor = Cursors.Hand;
        RenderCards();

        _packageHtml.HtmlTemplate.Styles = Theme.Css(PackageCss);
        _packageHtml.HtmlTemplate.Template =
            "<div class='pkg'><div class='empty'>Soldan tercihlerini seçip <b>Yapay Zekâ ile Öner</b> ya da " +
            "<b>Rastgele Bir Yer Öner</b>'e bas. Önerilen yerin bileti, oteli ve toplam fiyatı burada görünür.</div></div>";
        var pkgButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = Theme.Px(56), Padding = Theme.Px(16, 8, 16, 8), BackColor = Theme.Surface, WrapContents = false };
        pkgButtons.Controls.Add(SizeBtn(Ui.AccentButton("🛒  Paketi Satın Al", (_, _) => BuyPackage()), 190));
        pkgButtons.Controls.Add(SizeBtn(Ui.Button("💾  Planı Kaydet", (_, _) => SavePlan(), true), 160));
        _tabPackage.Controls.Add(_packageHtml);
        _tabPackage.Controls.Add(pkgButtons);

        _planMemo.Properties.ReadOnly = true;
        _planMemo.Properties.ScrollBars = ScrollBars.Vertical;
        _planMemo.Properties.BorderStyle = BorderStyles.NoBorder;
        _planMemo.Properties.AppearanceReadOnly.BackColor = Theme.Surface;
        _planMemo.Font = Theme.Font(10.5f);
        _planMemo.Padding = new Padding(12);
        _tabPlan.Controls.Add(_planMemo);

        (_tripGrid, _tripView) = Ui.CreateGrid();
        Ui.Col(_tripView, nameof(Trip.Direction), "Yön", 60);
        Ui.Col(_tripView, nameof(Trip.Type), "Tür", 65);
        Ui.Col(_tripView, nameof(Trip.Company), "Firma", 130);
        Ui.Col(_tripView, nameof(Trip.Code), "Sefer", 70);
        Ui.Col(_tripView, nameof(Trip.FromCity), "Nereden", 95);
        Ui.Col(_tripView, nameof(Trip.ToCity), "Nereye", 95);
        Ui.Col(_tripView, nameof(Trip.DepartTime), "Kalkış", 115, "dd.MM.yyyy HH:mm");
        Ui.Col(_tripView, nameof(Trip.ArriveTime), "Varış", 115, "dd.MM HH:mm");
        Ui.Col(_tripView, nameof(Trip.Duration), "Süre", 80);
        Ui.Col(_tripView, nameof(Trip.FreeSeats), "Boş koltuk", 75);
        Ui.Col(_tripView, nameof(Trip.Price), "Kişi başı", 85, Ui.Money).AppearanceCell.FontStyleDelta = FontStyle.Bold;
        Ui.SourceCol(_tripView);
        Ui.AddActionColumn<Trip>(_tripGrid, _tripView, "Satın Al", t =>
            CheckoutView.Buy(FindForm(), new CartItem { Trip = t, People = _lastRequest?.People ?? 1 }));
        Ui.EmptyText(_tripView, "Önce bir öneri al; seçilen yerin gidiş ve dönüş seferleri burada listelenir.");
        _tabTrips.Controls.Add(_tripGrid);

        (_hotelGrid, _hotelView) = Ui.CreateGrid();
        Ui.Col(_hotelView, nameof(Hotel.Name), "Otel", 220).AppearanceCell.FontStyleDelta = FontStyle.Bold;
        Ui.Col(_hotelView, nameof(Hotel.StarText), "Yıldız", 100);
        Ui.RatingCol(_hotelView, 50);
        Ui.Col(_hotelView, nameof(Hotel.Features), "Özellik / adres", 210);
        Ui.Col(_hotelView, nameof(Hotel.PricePerNight), "Gecelik", 95, Ui.Money).MinWidth = Theme.Px(85);
        Ui.Col(_hotelView, nameof(Hotel.FreeRooms), "Boş oda", 75).MinWidth = Theme.Px(75);
        Ui.Col(_hotelView, nameof(Hotel.TotalPrice), "Toplam", 95, Ui.Money).AppearanceCell.FontStyleDelta = FontStyle.Bold;
        _hotelView.Columns[nameof(Hotel.TotalPrice)].MinWidth = Theme.Px(90);   // tutar dar ekranda da kesilmesin
        Ui.AddActionColumn<Hotel>(_hotelGrid, _hotelView, "Rezerve Et", h =>
        {
            if (_lastRequest == null) return;
            CheckoutView.Buy(FindForm(), new CartItem { Hotel = h, CheckIn = _lastRequest.Start, CheckOut = _lastRequest.End, People = _lastRequest.People });
        });
        Ui.EmptyText(_hotelView, "Önce bir öneri al; seçilen yerdeki oteller burada listelenir.");
        _tabHotels.Controls.Add(_hotelGrid);
        _tabHotels.Controls.Add(_hotelFooter);

        (_placeGrid, _placeView) = Ui.CreateGrid();
        Ui.Col(_placeView, nameof(Place.Name), "Yer", 320).AppearanceCell.FontStyleDelta = FontStyle.Bold;
        Ui.Col(_placeView, nameof(Place.Kind), "Tür", 160);
        Ui.AddActionColumn<Place>(_placeGrid, _placeView, "Haritada Gör", p => Ui.OpenMap(p.Lat, p.Lon), Theme.Primary);
        Ui.EmptyText(_placeView, () => _current == null
            ? "Önce bir öneri al; seçilen şehrin gezilecek yerleri burada listelenir."
            : "Bu şehir için gezilecek yer listesi henüz yok. Öne çıkan yerler Paket ve Gezi planı sekmelerinde.");
        _tabPlaces.Controls.Add(_placeGrid);
        _tabPlaces.Controls.Add(_wikiCard);
        _tabPlaces.Controls.Add(OsmFooter("Yer bilgileri: © OpenStreetMap katkıcıları (ODbL) · Tanıtım: Vikipedi (CC BY-SA 4.0)"));
        _placeView.FocusedRowObjectChanged += (_, _) => ShowWiki();
        // Tanıtım yalnızca sekme açıkken indirilir
        _tabs.SelectedPageChanged += (_, _) => ShowWiki();

        _weatherHtml.HtmlTemplate.Styles = Theme.Css(WeatherCss);
        _weatherHtml.HtmlTemplate.Template = WeatherMessage("Önce bir öneri al; gideceğin günlerin hava durumu burada görünür.");
        _weatherHtml.ElementMouseClick += (_, e) =>
        {
            for (var el = e.Element; el != null; el = el.ParentElement)
                if (el.Id.StartsWith("gun-") && int.TryParse(el.Id[4..], out var i) && i < _weatherDays.Count)
                {
                    ToggleDay(_weatherDays[i]);
                    return;
                }
        };
        _tabWeather.Controls.Add(_weatherHtml);
        _tabWeather.Controls.Add(OsmFooter("Hava durumu verisi: Open-Meteo.com (CC BY 4.0)"));

        _tabs.TabPages.AddRange([_tabPackage, _tabWeather, _tabPlan, _tabPlaces, _tabTrips, _tabHotels]);

        _cardsPanel = new PanelControl { Dock = DockStyle.Top, Height = Theme.Px(CardsHeight), BorderStyle = BorderStyles.NoBorder, Padding = Theme.Px(12, 0, 24, 12) };
        Theme.Back(_cardsPanel, Theme.Background);
        _cardsPanel.Controls.Add(_recCards);

        var right = new PanelControl { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder };
        Theme.Back(right, Theme.Background);
        right.Controls.Add(Ui.Card(_tabs, Theme.Px(12, 0, 24, 20)));
        right.Controls.Add(_cardsPanel);
        right.Controls.Add(Ui.Header("Sana önerdiklerim", "Bir karta tıkla: bileti, oteli ve gezi planı aşağıda açılır."));

        Controls.Add(right);
        Controls.Add(left);

        CheckoutView.Purchased += (_, _) => { if (_current != null && !IsDisposed) ShowDetail(_current); };
    }

    // ---------- Form yerleşimi

    private static LayoutControlItem AddItem(LayoutControl lc, string caption, Control c)
    {
        var item = lc.Root.AddItem(caption, c);
        item.TextLocation = DevExpress.Utils.Locations.Top;
        Narrow(item);
        return item;
    }

    /// <summary>İki alanı yan yana koyar (gidiş-dönüş, kişi-bütçe).</summary>
    private static void AddPair(LayoutControl lc, (string caption, Control c) a, (string caption, Control c) b)
    {
        var first = AddItem(lc, a.caption, a.c);
        var second = new LayoutControlItem(lc, b.c) { Text = b.caption, TextLocation = DevExpress.Utils.Locations.Top };
        second.Move(first, DevExpress.XtraLayout.Utils.InsertType.Right);
        Narrow(second);
    }

    /// <summary>Alanların dar pencerede de sığması için en küçük genişliği düşürür.</summary>
    private static void Narrow(LayoutControlItem item)
    {
        // MinSize ölçeklenmiş değer döner, atanan değer ise yeniden ölçeklenir: %100 karşılığına çevir
        var h = (int)Math.Round(item.MinSize.Height * 96f / Theme.Dpi);
        item.SizeConstraintsType = SizeConstraintsType.Custom;
        item.MinSize = new Size(60, h);
        item.MaxSize = new Size(0, h);
    }

    private static void AddButton(LayoutControl lc, SimpleButton b)
    {
        var item = lc.Root.AddItem("", b);
        item.TextVisible = false;
        item.SizeConstraintsType = SizeConstraintsType.Custom;
        item.MinSize = Theme.Scaled(100, 44);
        item.MaxSize = Theme.Scaled(0, 44);
    }

    private static SimpleButton SizeBtn(SimpleButton b, int width)
    {
        b.Width = Theme.Px(width);
        b.Height = Theme.Px(38);
        return b;
    }

    // ---------- Öneri alma

    private TripRequest? BuildRequest(bool surprise)
    {
        var origin = AppServices.Cities.GetById(Convert.ToInt32(_origin.EditValue ?? 0));
        if (origin == null) { Ui.Warn(FindForm(), "Kalkış şehrini seç."); return null; }
        if (_start.DateTime.Date < DateTime.Today) { Ui.Warn(FindForm(), "Gidiş tarihi bugünden önce olamaz."); return null; }
        if (_end.DateTime.Date <= _start.DateTime.Date) { Ui.Warn(FindForm(), "Dönüş tarihi gidişten sonra olmalı."); return null; }
        if ((_end.DateTime - _start.DateTime).TotalDays > 21) { Ui.Warn(FindForm(), "En fazla 21 günlük gezi planlanabilir."); return null; }

        return new TripRequest
        {
            Origin = origin,
            Start = _start.DateTime.Date,
            End = _end.DateTime.Date,
            People = (int)_people.Value,
            Budget = _budget.Value,
            Interests = _interests.Properties.Items.GetCheckedValues().Select(v => v.ToString()!).ToList(),
            Note = _note.Text,
            DomesticOnly = _domestic.Checked,
            Surprise = surprise
        };
    }

    private async Task RunAsync(bool surprise)
    {
        var req = BuildRequest(surprise);
        if (req == null) return;

        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        SetBusy(true);
        try
        {
            var (list, warning) = await AppServices.Recommender.RecommendAsync(req, _cts.Token);
            _lastRequest = req;
            _warning = warning;
            _cardsPanel.Height = Theme.Px(CardsHeight + (warning != null ? 44 : 0));
            _recs = list;
            ShowDetail(list.FirstOrDefault());
        }
        catch (OperationCanceledException) { }
        finally { SetBusy(false); }
    }

    /// <summary>Paket kartında otelin altındaki satır: puan (varsa) ve özellikler.</summary>
    private static string HotelInfo(Hotel h) => string.Join(" · ",
        new[] { h.Rating > 0 ? $"Puan {h.Rating:0.0}" : "", h.Features, h.IsReal ? "Gerçek otel" : "" }.Where(s => s != ""));

    /// <summary>Tablonun altındaki gri kaynak satırı.</summary>
    private static LabelControl OsmFooter(string text)
    {
        var l = new LabelControl { Text = text, Dock = DockStyle.Bottom, AutoSizeMode = LabelAutoSizeMode.None, Height = Theme.Px(30), Padding = Theme.Px(12, 0, 0, 0) };
        l.Appearance.ForeColor = Theme.Muted;
        l.Appearance.Options.UseForeColor = true;
        return l;
    }

    private void SetBusy(bool busy)
    {
        _btnAi.Enabled = _btnRandom.Enabled = !busy;
        if (_progressItem != null)
            _progressItem.Visibility = busy ? DevExpress.XtraLayout.Utils.LayoutVisibility.Always : DevExpress.XtraLayout.Utils.LayoutVisibility.Never;
        _btnAi.Text = busy ? "Yapay zekâ düşünüyor…" : "✨  Yapay Zekâ ile Öner";
    }

    // ---------- Kartlar (HTML + CSS)

    /// <summary>HTML şablonuna metin koyarken &amp;, &lt; ve &gt; işaretlerini kaçırır.</summary>
    private static string H(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    private static readonly Dictionary<string, string> TagIcons = new()
    {
        ["deniz"] = "🏖", ["tarih"] = "🏛", ["doğa"] = "🌲", ["kültür"] = "🎭", ["gastronomi"] = "🍽",
        ["gece"] = "🌙", ["kayak"] = "⛷", ["macera"] = "🧗", ["alışveriş"] = "🛍", ["sakin"] = "🌿"
    };

    private static string Badges(IEnumerable<string> tags, int max = 3) =>
        string.Concat(tags.Take(max).Select(t =>
            $"<div class='badge'>{(TagIcons.TryGetValue(t, out var i) ? i + " " : "")}{H(char.ToUpper(t[0]) + t[1..])}</div>"));

    private static string CardCss => $$"""
        .row { display: flex; flex-direction: row; width: 100%; }
        .card { flex-grow: 1; flex-shrink: 1; flex-basis: 0; min-width: 0; margin-right: 12px; padding: 10px 14px;
                background-color: white; border: 1px solid {{Theme.Hex(Theme.Border)}}; border-radius: 10px; }
        .card:hover { border-color: {{Theme.Hex(Theme.Primary)}}; }
        .sel { border: 2px solid {{Theme.Hex(Theme.Primary)}}; background-color: #F2FAFB; }
        .city { font-size: 14pt; font-weight: bold; color: {{Theme.Hex(Theme.Text)}}; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
        .title { color: {{Theme.Hex(Theme.Muted)}}; margin-top: 2px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
        .head { display: flex; flex-direction: row; align-items: center; }
        .grow { flex-grow: 1; min-width: 0; }
        .badges { display: flex; flex-direction: row; flex-wrap: wrap; margin-top: 10px; height: 26px; overflow: hidden; }
        .badge { padding: 2px 9px; margin-right: 6px; margin-bottom: 4px; border-radius: 10px; font-size: 8.5pt;
                 background-color: {{Theme.Hex(Theme.PrimaryLight)}}; color: {{Theme.Hex(Theme.Primary)}}; }
        .src { white-space: nowrap; margin-left: 6px; font-size: 8pt; padding: 1px 7px; border-radius: 8px; background-color: #EEF1F4; color: {{Theme.Hex(Theme.Muted)}}; }
        .ai { background-color: #EFEAFE; color: #5B3FD6; }
        .warn { margin: 0 12px 10px 0; padding: 8px 12px; border-radius: 8px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis;
                background-color: {{Theme.Hex(Theme.WarningBack)}}; color: {{Theme.Hex(Theme.WarningText)}}; }
        .empty { flex-grow: 1; padding: 22px 20px; border: 1px dashed #C9D2DA; border-radius: 10px;
                 color: {{Theme.Hex(Theme.Muted)}}; background-color: white; }
        """;

    private void RenderCards()
    {
        var sb = new StringBuilder("<div>");
        if (_warning != null) sb.Append($"<div class='warn'>⚠ {H(_warning)}</div>");
        sb.Append("<div class='row'>");
        if (_recs.Count == 0)
            sb.Append("<div class='empty'>🧭 Henüz öneri yok. Soldaki formu doldurup <b>Yapay Zekâ ile Öner</b>'e bastığında " +
                      "sana uygun yerler burada kart olarak görünecek.</div>");
        for (var i = 0; i < _recs.Count; i++)
        {
            var r = _recs[i];
            sb.Append($"<div id='rec-{i}' class='card{(r == _current ? " sel" : "")}'>")
              .Append($"<div class='head'><div class='city grow'>{H(r.CityText)}</div>")
              .Append(r.Source.Contains("Gemini") ? "<div class='src ai'>✨ AI</div></div>" : "</div>")
              .Append($"<div class='title'>{H(r.Title)}</div>")
              .Append($"<div class='badges'>{Badges(r.City?.TagList ?? [])}</div>")
              .Append("</div>");
        }
        _recCards.HtmlTemplate.Template = sb.Append("</div></div>").ToString();
    }

    private static string PackageCss => $$"""
        .pkg { padding: 18px 22px; }
        .empty { color: {{Theme.Hex(Theme.Muted)}}; font-size: 11pt; }
        .head { display: flex; flex-direction: row; align-items: flex-end; }
        .city { font-size: 20pt; font-weight: bold; color: {{Theme.Hex(Theme.Text)}}; }
        .meta { color: {{Theme.Hex(Theme.Muted)}}; margin-left: 12px; margin-bottom: 5px; }
        .sub { color: {{Theme.Hex(Theme.Muted)}}; font-style: italic; margin-top: 2px; }
        .cols { display: flex; flex-direction: row; margin-top: 14px; }
        .box { flex-grow: 1; flex-basis: 0; margin-right: 12px; padding: 12px 14px; border-radius: 10px;
               border: 1px solid {{Theme.Hex(Theme.Border)}}; background-color: #FAFCFD; }
        .boxt { font-weight: bold; color: {{Theme.Hex(Theme.Primary)}}; margin-bottom: 6px; }
        .line { margin-top: 4px; }
        .price { font-weight: bold; color: {{Theme.Hex(Theme.Text)}}; }
        .muted { color: {{Theme.Hex(Theme.Muted)}}; }
        .real { color: {{Theme.Hex(Theme.Success)}}; font-size: 8.5pt; font-weight: bold; }
        .bad { color: {{Theme.Hex(Theme.Danger)}}; }
        .total { display: flex; flex-direction: row; align-items: center; margin-top: 14px; margin-right: 12px;
                 padding: 12px 16px; border-radius: 10px; background-color: {{Theme.Hex(Theme.PrimaryLight)}}; }
        .tlabel { color: {{Theme.Hex(Theme.PrimaryDark)}}; }
        .tsum { font-size: 17pt; font-weight: bold; color: {{Theme.Hex(Theme.PrimaryDark)}}; margin-left: 10px; }
        .ok { margin-left: 14px; padding: 3px 10px; border-radius: 10px; background-color: #DCF3E4; color: {{Theme.Hex(Theme.Success)}}; }
        .over { margin-left: 14px; padding: 3px 10px; border-radius: 10px; background-color: #FBE1E1; color: {{Theme.Hex(Theme.Danger)}}; }
        .sect { font-weight: bold; margin-top: 16px; color: {{Theme.Hex(Theme.Text)}}; }
        .text { margin-top: 4px; margin-right: 12px; color: #3A4650; }
        .badges { display: flex; flex-direction: row; flex-wrap: wrap; margin-top: 6px; }
        .badge { padding: 3px 10px; margin: 0 6px 6px 0; border-radius: 10px;
                 background-color: {{Theme.Hex(Theme.PrimaryLight)}}; color: {{Theme.Hex(Theme.Primary)}}; }
        """;

    private void ShowDetail(Recommendation? rec)
    {
        _current = rec;
        RenderCards();
        if (rec?.City == null || _lastRequest == null)
        {
            _tripGrid.DataSource = null;
            _hotelGrid.DataSource = null;
            _placeGrid.DataSource = null;
            _weatherCts?.Cancel();
            _weatherHtml.HtmlTemplate.Template = WeatherMessage("Önce bir öneri al; gideceğin günlerin hava durumu burada görünür.");
            _planMemo.Text = "";
            return;
        }
        var req = _lastRequest;
        var city = rec.City;

        Cursor = Cursors.WaitCursor;
        var outTrips = AppServices.Trips.Search(req.Origin.Id, city.Id, req.Start);
        var flightNotice = AppServices.Trips.LastNotice;
        var backTrips = AppServices.Trips.Search(city.Id, req.Origin.Id, req.End);
        flightNotice ??= AppServices.Trips.LastNotice;
        Cursor = Cursors.Default;
        backTrips.ForEach(t => t.Direction = "Dönüş");
        var hotels = AppServices.Hotels.Search(city.Id, req.Start, req.End, req.People);

        _tripGrid.DataSource = outTrips.Concat(backTrips).ToList();
        _hotelGrid.DataSource = hotels;
        _hotelFooter.Text = Ui.HotelNotice(hotels);
        _placeGrid.DataSource = AppServices.Places.GetByCity(city.Id);
        _planMemo.Text = rec.PlanText().Replace("\n", Environment.NewLine);

        _package = AppServices.Packages.Suggest(req, outTrips, backTrips, hotels);
        var (o, b, h) = _package;
        var rooms = Math.Max(1, (req.People + 1) / 2);

        string TripLine(string label, Trip t) =>
            $"<div class='line'>{t.Icon} <b>{label}:</b> {H(t.Company)} {H(t.Code)}" +
            (t.IsReal ? $" <span class='real'>✔ {(t.Type == "Otobüs" ? "Güncel" : "Gerçek")} fiyat</span>" : "") + "</div>" +
            $"<div class='line muted'>{H(t.FromCity)} {t.DepartTime:HH:mm} → {H(t.ToCity)} {t.ArriveTime:HH:mm} · {H(t.Duration)} · {t.DepartTime:dd MMMM ddd}</div>" +
            $"<div class='line price'>{t.Price * req.People:#,##0} ₺</div>";

        var sb = new StringBuilder("<div class='pkg'>");
        sb.Append($"<div class='head'><div class='city'>{H(city.Display)}</div>")
          .Append($"<div class='meta'>{H(city.Region)} · en iyi sezon: {H(city.BestSeason)}</div></div>")
          .Append($"<div class='sub'>{H(rec.Title)}</div>");

        sb.Append("<div class='cols'><div class='box'><div class='boxt'>🎫 Bu bileti alırsan</div>");
        if (o == null)
            sb.Append($"<div class='line bad'>{req.Start:dd.MM.yyyy} tarihinde {H(req.Origin.Name)} → {H(city.Name)} için doğrudan sefer yok.</div>" +
                      "<div class='line muted'>Başka bir tarih ya da öneri deneyebilirsin.</div>");
        else
        {
            sb.Append(TripLine("Gidiş", o));
            sb.Append(b != null ? TripLine("Dönüş", b) : "<div class='line bad'>Dönüş tarihinde uygun sefer yok.</div>");
        }
        sb.Append("</div><div class='box'><div class='boxt'>🏨 Burada kalırsın</div>");
        if (h == null) sb.Append("<div class='line bad'>Bu tarihlerde uygun otel bulunamadı.</div>");
        else
            sb.Append($"<div class='line'><b>{H(h.Name)}</b> {h.StarText}</div>")
              .Append($"<div class='line muted'>{H(HotelInfo(h))}</div>")
              .Append($"<div class='line muted'>{req.Start:dd.MM} – {req.End:dd.MM.yyyy} · {h.Nights} gece · {rooms} oda</div>")
              .Append($"<div class='line price'>{h.TotalPrice:#,##0} ₺{(h.IsReal ? " <span class='muted'>(tahmini)</span>" : "")}</div>");
        sb.Append("</div></div>");

        var total = (o?.Price ?? 0) * req.People + (b?.Price ?? 0) * req.People + (h?.TotalPrice ?? 0);
        sb.Append($"<div class='total'><div class='tlabel'>Paket toplamı ({req.People} kişi)</div><div class='tsum'>{total:#,##0} ₺</div>");
        if (req.Budget > 0)
            sb.Append(total <= req.Budget
                ? $"<div class='ok'>✔ Bütçene uygun · {req.Budget - total:#,##0} ₺ artıyor</div>"
                : $"<div class='over'>✖ Bütçeni {total - req.Budget:#,##0} ₺ aşıyor</div>");
        sb.Append("</div>");
        sb.Append(WeatherSlot);
        if (flightNotice != null)
            sb.Append($"<div class='text muted'>⚠ {H(flightNotice)}</div>");
        if (rec.EstimatedDailyCost > 0)
            sb.Append($"<div class='text muted'>Yeme-içme ve gezi için kişi başı günlük ~{rec.EstimatedDailyCost:#,##0} ₺ ayırmanı öneririm.</div>");

        sb.Append("<div class='sect'>Neden burası?</div>").Append($"<div class='text'>{H(rec.Reason)}</div>");
        if (rec.Highlights.Count > 0)
            sb.Append("<div class='sect'>Mutlaka gör</div><div class='badges'>")
              .Append(string.Concat(rec.Highlights.Select(x => $"<div class='badge'>📍 {H(x)}</div>")))
              .Append("</div>");
        sb.Append("</div>");

        _packageTemplate = sb.ToString();
        SetPackageWeather("Hava durumu alınıyor…");
        _tabs.SelectedTabPage = _tabPackage;
        _ = ShowWeatherAsync(city, req.Start, req.End);
    }

    // ---------- Hava durumu ve Vikipedi

    private void SetPackageWeather(string text) =>
        _packageHtml.HtmlTemplate.Template = _packageTemplate.Replace(WeatherSlot, $"<div class='text'>🌤 {H(text)}</div>");

    private static string WeatherMessage(string text) => $"<div class='wrap'><div class='note'>{H(text)}</div></div>";

    /// <summary>Gidilecek günlerin havasını arka planda getirir; ekran bu sırada donmaz.</summary>
    private async Task ShowWeatherAsync(City city, DateTime start, DateTime end)
    {
        _weatherCts?.Cancel();
        var cts = _weatherCts = new CancellationTokenSource();
        _weatherHtml.HtmlTemplate.Template = WeatherMessage("Hava durumu alınıyor…");
        try
        {
            var days = await AppServices.Weather.GetAsync(city, start, end, cts.Token);
            if (cts.IsCancellationRequested || IsDisposed) return;   // bu arada başka yer seçildi
            _weatherDays = days;
            _openDay = null;
            _weatherHtml.HtmlTemplate.Template = WeatherTemplate(city, days, null);
            SetPackageWeather(WeatherSummary(days));
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            if (cts.IsCancellationRequested || IsDisposed) return;
            const string message = "Hava durumu şu an alınamadı. İnternet bağlantını kontrol edip öneriye yeniden tıkla.";
            _weatherHtml.HtmlTemplate.Template = WeatherMessage(message);
            SetPackageWeather(message);
        }
    }

    /// <summary>Tıklanan günün saatlerini açar; aynı güne yeniden tıklanınca kapatır.</summary>
    private void ToggleDay(WeatherDay day)
    {
        if (!day.IsKnown || _current == null) return;
        _openDay = _openDay == day.Date ? null : day.Date;
        _weatherHtml.HtmlTemplate.Template = WeatherTemplate(_current.City, _weatherDays, _openDay);
    }

    private static string WeatherSummary(List<WeatherDay> days)
    {
        var known = days.Where(d => d.IsKnown).ToList();
        if (known.Count == 0)
            return "Bu tarihler için hava durumu bilinmiyor. Tahmin en fazla 16 gün önceden yapılabiliyor.";
        var rainy = known.Count(d => d.RainChance >= 50);
        return $"Gideceğin günlerde hava {known.Min(d => d.Min):0}° ile {known.Max(d => d.Max):0}° arasında, " +
               (rainy > 0 ? $"{rainy} gün yağış olasılığı yüksek"
                   : known.Any(d => d.RainChance >= 25 || d.Code >= 51) ? "ara ara yağış olabilir" : "yağış beklenmiyor") + "." +
               (known.Count < days.Count ? $" {days.Count - known.Count} günün hava durumu henüz bilinmiyor." : "");
    }

    private static string WeatherTemplate(City city, List<WeatherDay> days, DateTime? openDay)
    {
        var sb = new StringBuilder($"<div class='wrap'><div class='head'>{H(city.Name)} · {days[0].Date:dd MMMM} – {days[^1].Date:dd MMMM yyyy}</div>");
        sb.Append($"<div class='note'>{H(WeatherSummary(days))}</div>");

        // Saatler günlerin üstünde açılır ki uzun gezilerde de kaydırmadan görünsün
        if (days.FirstOrDefault(d => d.Date == openDay) is { } open)
        {
            sb.Append($"<div class='hourbox'><div class='date'>{open.Date:dd MMMM dddd} · saat saat</div><div class='hours'>");
            foreach (var h in open.Hours)
                sb.Append($"<div class='hour'><div class='time'>{h.Time:HH:mm}</div><div class='hicon'>{h.Look.icon}</div>")
                  .Append($"<div class='htemp'>{h.Temp:0}°</div><div class='rain'>%{h.RainChance}</div></div>");
            sb.Append("</div><div class='look'>Yüzdeler yağış olasılığıdır. Saatler gidilen yerin yerel saatidir.</div></div>");
        }
        else if (days.Any(d => d.IsKnown))
            sb.Append("<div class='note'>Saat saat görmek için bir güne tıkla.</div>");

        sb.Append("<div class='days'>");
        for (var i = 0; i < days.Count; i++)
        {
            var d = days[i];
            var (icon, text) = d.Look;
            sb.Append($"<div id='gun-{i}' class='{(d.Date == openDay ? "daysel" : d.IsKnown ? "day" : "dayoff")}'><div class='date'>{d.Date:dd MMM ddd}</div><div class='icon'>{icon}</div>");
            if (d.IsKnown) sb.Append($"<div class='temp'>{d.Max:0}° / {d.Min:0}°</div>");
            sb.Append($"<div class='look'>{H(text)}</div>");
            if (d.IsKnown) sb.Append($"<div class='rain'>Yağış %{d.RainChance}</div>");
            sb.Append("</div>");
        }
        return sb.Append("</div></div>").ToString();
    }

    private static string WeatherCss => $$"""
        .wrap { padding: 18px 22px; }
        .head { font-size: 15pt; font-weight: bold; color: {{Theme.Hex(Theme.Text)}}; }
        .note { margin-top: 6px; color: {{Theme.Hex(Theme.Muted)}}; }
        .days { display: flex; flex-direction: row; flex-wrap: wrap; margin-top: 14px; }
        .day { width: 122px; margin: 0 10px 10px 0; padding: 10px 8px; border-radius: 10px; text-align: center;
               background-color: white; border: 1px solid {{Theme.Hex(Theme.Border)}}; cursor: pointer; }
        .day:hover { border: 1px solid {{Theme.Hex(Theme.Primary)}}; }
        .daysel { width: 122px; margin: 0 10px 10px 0; padding: 10px 8px; border-radius: 10px; text-align: center;
               background-color: {{Theme.Hex(Theme.PrimaryLight)}}; border: 1px solid {{Theme.Hex(Theme.Primary)}}; cursor: pointer; }
        .dayoff { width: 122px; margin: 0 10px 10px 0; padding: 10px 8px; border-radius: 10px; text-align: center;
               border: 1px solid {{Theme.Hex(Theme.Border)}}; }
        .date { font-weight: bold; color: {{Theme.Hex(Theme.Primary)}}; }
        .icon { font-size: 22pt; margin-top: 4px; }
        .temp { font-size: 12pt; font-weight: bold; margin-top: 2px; color: {{Theme.Hex(Theme.Text)}}; }
        .look { margin-top: 2px; font-size: 8.5pt; color: {{Theme.Hex(Theme.Text)}}; }
        .rain { margin-top: 2px; font-size: 8.5pt; color: {{Theme.Hex(Theme.Muted)}}; }
        .hourbox { margin-top: 14px; padding: 12px 14px; border-radius: 10px; background-color: white; border: 1px solid {{Theme.Hex(Theme.Border)}}; }
        .hours { display: flex; flex-direction: row; flex-wrap: wrap; margin-top: 8px; }
        .hour { width: 52px; margin: 0 2px 8px 0; text-align: center; }
        .time { font-size: 8.5pt; color: {{Theme.Hex(Theme.Muted)}}; }
        .hicon { font-size: 14pt; margin-top: 2px; }
        .htemp { font-weight: bold; margin-top: 2px; color: {{Theme.Hex(Theme.Text)}}; }
        """;

    /// <summary>Seçili yerin tanıtımı; yerin Vikipedi sayfası yoksa şehrinki gösterilir.</summary>
    private void ShowWiki()
    {
        if (_tabs.SelectedTabPage != _tabPlaces) return;
        _ = _wikiCard.ShowAsync(_placeView.GetFocusedRow() as Place, _current?.City);
    }

    // ---------- Eylemler

    private void BuyPackage()
    {
        if (_current == null || _lastRequest == null) { Ui.Info(FindForm(), "Önce bir öneri al."); return; }
        var (o, b, h) = _package;
        var items = new List<CartItem>();
        if (o != null) items.Add(new CartItem { Trip = o, People = _lastRequest.People });
        if (b != null) items.Add(new CartItem { Trip = b, People = _lastRequest.People });
        if (h != null) items.Add(new CartItem { Hotel = h, CheckIn = _lastRequest.Start, CheckOut = _lastRequest.End, People = _lastRequest.People });
        if (items.Count == 0) { Ui.Warn(FindForm(), "Bu öneri için satın alınabilir bilet ya da otel yok."); return; }
        CheckoutView.Buy(FindForm(), items.ToArray());
    }

    private void SavePlan()
    {
        if (_current == null || _lastRequest == null) { Ui.Info(FindForm(), "Önce bir öneri al."); return; }
        if (!LoginView.EnsureLoggedIn(FindForm(), "Planını kaydetmek için giriş yapmalısın. Giriş yapınca plan otomatik kaydedilir.", SavePlan)) return;
        AppServices.Plans.Add(AppServices.Auth.CurrentUser!.Id, _current, _lastRequest);
        Ui.Info(FindForm(), "Plan kaydedildi. \"Gezi Planlarım\" ekranından ulaşabilirsin.");
    }
}
