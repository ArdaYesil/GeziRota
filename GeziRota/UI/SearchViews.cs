using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>
/// Bilet arama. Üstte Uçak / Otobüs / Tren düğmeleri: tıklanan türde arama yapılır.
/// Uçakta "Tek yön" ya da "Gidiş - dönüş" seçilebilir; gidiş-dönüşte iki tarih girilir ve
/// sonuçlar "Gidiş" ve "Dönüş" başlıkları altında listelenir.
/// </summary>
public class TicketSearchView : XtraUserControl
{
    private static readonly (string type, string label)[] Modes = [("Uçak", "✈   Uçak"), ("Otobüs", "🚌   Otobüs"), ("Tren", "🚆   Tren")];

    private readonly LookUpEdit _from = CityLookUp();
    private readonly LookUpEdit _to = CityLookUp();
    private readonly DateEdit _date = new() { Width = Theme.Px(135) };
    private readonly DateEdit _returnDate = new() { Width = Theme.Px(135) };
    private readonly SpinEdit _people = new() { Width = Theme.Px(70) };
    private readonly SimpleButton _search;
    private readonly Dictionary<string, SimpleButton> _modeButtons = new();
    private readonly SimpleButton _oneWay;
    private readonly SimpleButton _roundTrip;
    private readonly FlowLayoutPanel _tripKind = new() { AutoSize = true, WrapContents = false, BackColor = Theme.Background, Margin = Padding.Empty };
    private readonly LabelControl _dateCaption;
    private readonly GridControl _grid;
    private readonly GridView _view;
    private readonly DevExpress.XtraGrid.Columns.GridColumn _dirCol;
    private string _mode = "Uçak";
    private bool _isRoundTrip;
    private bool _searched;
    private string _emptyText = "Güzergâhı ve tarihi seçip \"Ara\"ya bas.";
    private readonly Action<string?> _setNotice;

    // Gidiş-dönüş: önce iki yön seçilir, sonra ikisi birlikte satın alınır
    private bool _pairing;
    private Trip? _outbound, _inbound;
    private readonly PanelControl _pairBar = new() { Dock = DockStyle.Top, Height = Theme.Px(62), BorderStyle = BorderStyles.NoBorder, Padding = Theme.Px(24, 0, 24, 10), Visible = false };
    private readonly LabelControl _pairText = new() { Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None, AllowHtmlString = true, Padding = Theme.Px(12, 0, 12, 0) };
    private readonly SimpleButton _pairBuy;
    private readonly EditorButton _rowButton;

    public TicketSearchView()
    {
        Dock = DockStyle.Fill;
        Theme.Back(this, Theme.Background);
        _from.EditValue = AppServices.Cities.All.First(c => c.Name == "İstanbul").Id;
        _to.EditValue = AppServices.Cities.All.First(c => c.Name == "Antalya").Id;
        _date.DateTime = DateTime.Today.AddDays(7);
        _date.Properties.MinValue = DateTime.Today;
        _returnDate.DateTime = DateTime.Today.AddDays(11);
        _returnDate.Properties.MinValue = DateTime.Today;
        // Gidiş tarihi dönüşü geçerse dönüş, gidişten 3 gün sonraya kayar
        _date.EditValueChanged += (_, _) => { if (_returnDate.DateTime.Date < _date.DateTime.Date) _returnDate.DateTime = _date.DateTime.AddDays(3); };
        _people.Properties.MinValue = 1; _people.Properties.MaxValue = 9; _people.Properties.IsFloatValue = false; _people.Value = 1;

        var swap = Ui.Button("⇄", (_, _) => (_from.EditValue, _to.EditValue) = (_to.EditValue, _from.EditValue));
        swap.Width = Theme.Px(44);
        _search = Ui.Button("🔍  Ara", (_, _) => Search(), true);
        _search.Width = Theme.Px(110);

        var bar = SearchBar(("Nereden", _from), ("", swap), ("Nereye", _to), ("Tarih", _date), ("Dönüş", _returnDate), ("Yolcu", _people), ("", _search));
        _dateCaption = _date.Parent!.Controls.OfType<LabelControl>().First();

        // ---- Tür düğmeleri (üstte) ve uçak için tek yön / gidiş-dönüş
        var modeBar = new PanelControl { Dock = DockStyle.Top, Height = Theme.Px(62), BorderStyle = BorderStyles.NoBorder, Padding = Theme.Px(24, 0, 24, 10) };
        Theme.Back(modeBar, Theme.Background);
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Theme.Background };
        foreach (var (type, label) in Modes)
        {
            var b = new SimpleButton { Text = label, Size = new Size(Theme.Px(150), Theme.Px(46)), Margin = Theme.Px(0, 0, 10, 0), Cursor = Cursors.Hand };
            b.Appearance.Font = Theme.Font(11.5f, FontStyle.Bold);
            b.Appearance.Options.UseFont = true;
            b.Click += (_, _) => SetMode(type);
            _modeButtons[type] = b;
            flow.Controls.Add(b);
        }
        var sep = new Panel { Width = Theme.Px(24), Height = 1, BackColor = Theme.Background, Margin = Padding.Empty };
        flow.Controls.Add(sep);
        _oneWay = KindButton("Tek yön", false);
        _roundTrip = KindButton("Gidiş - dönüş", true);
        _tripKind.Padding = Theme.Px(0, 5, 0, 0);
        _tripKind.Controls.AddRange([_oneWay, _roundTrip]);
        flow.Controls.Add(_tripKind);
        modeBar.Controls.Add(flow);

        (_grid, _view) = Ui.CreateGrid();
        _dirCol = Ui.Col(_view, nameof(Trip.Direction), "Yön", 260);
        _dirCol.Visible = false;
        _dirCol.SortOrder = DevExpress.Data.ColumnSortOrder.Descending;   // "Gidiş" grubu "Dönüş"ün üstünde
        _view.GroupFormat = "{1}";                                         // grup satırında yalnızca başlık
        _view.OptionsView.ShowGroupedColumns = false;
        _view.GroupRowHeight = Theme.Px(40);
        _view.Appearance.GroupRow.Font = Theme.Font(11f, FontStyle.Bold);
        _view.Appearance.GroupRow.ForeColor = Theme.PrimaryDark;
        _view.Appearance.GroupRow.BackColor = Theme.PrimaryLight;
        _view.Appearance.GroupRow.Options.UseFont = _view.Appearance.GroupRow.Options.UseForeColor = _view.Appearance.GroupRow.Options.UseBackColor = true;
        Ui.Col(_view, nameof(Trip.Company), "Firma", 170).AppearanceCell.FontStyleDelta = FontStyle.Bold;
        Ui.Col(_view, nameof(Trip.Code), "Sefer", 80);
        Ui.Col(_view, nameof(Trip.FromCity), "Nereden", 110);
        Ui.Col(_view, nameof(Trip.ToCity), "Nereye", 110);
        // Her grubun içinde seferler kalkış saatine göre sıralı
        Ui.Col(_view, nameof(Trip.DepartTime), "Kalkış", 120, "dd.MM HH:mm").SortOrder = DevExpress.Data.ColumnSortOrder.Ascending;
        Ui.Col(_view, nameof(Trip.ArriveTime), "Varış", 120, "dd.MM HH:mm");
        Ui.Col(_view, nameof(Trip.Duration), "Süre", 100);
        Ui.Col(_view, nameof(Trip.FreeSeats), "Boş koltuk", 80);
        Ui.Col(_view, nameof(Trip.Price), "Kişi başı", 90, Ui.Money).AppearanceCell.FontStyleDelta = FontStyle.Bold;
        Ui.SourceCol(_view);
        // Dar pencerede fiyat, saat ve kaynak kesilmesin; daralan sütun firma adı olsun
        foreach (var (field, min) in new[] { (nameof(Trip.Code), 62), (nameof(Trip.FromCity), 68), (nameof(Trip.ToCity), 64),
                     (nameof(Trip.DepartTime), 82), (nameof(Trip.ArriveTime), 82), (nameof(Trip.Duration), 76),
                     (nameof(Trip.FreeSeats), 42), (nameof(Trip.Price), 74), (nameof(Trip.Source), 84) })
            _view.Columns[field].MinWidth = Theme.Px(min);
        Ui.AddActionColumn<Trip>(_grid, _view, "Satın Al", t =>
        {
            if (_pairing) Pick(t);
            else CheckoutView.Buy(FindForm(), new CartItem { Trip = t, People = (int)_people.Value });
        });
        _rowButton = ((DevExpress.XtraEditors.Repository.RepositoryItemButtonEdit)_view.Columns["_action_Satın Al"].ColumnEdit).Buttons[0];
        // Seçilen gidiş ve dönüş satırı turkuaz görünür
        _view.RowStyle += (_, e) =>
        {
            if (e.RowHandle < 0 || _view.GetRow(e.RowHandle) is not Trip t || (t != _outbound && t != _inbound)) return;
            e.Appearance.BackColor = Theme.PrimaryLight;
            e.Appearance.ForeColor = Theme.PrimaryDark;
            e.HighPriority = true;
        };
        _pairBuy = Ui.AccentButton("Birlikte Satın Al", (_, _) => BuyPair());
        _pairBuy.Dock = DockStyle.Right;
        _pairBuy.Width = Theme.Px(190);
        Theme.Back(_pairBar, Theme.Background);
        _pairText.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        _pairText.Appearance.BackColor = Theme.PrimaryLight;
        _pairText.Appearance.Options.UseBackColor = true;
        _pairBar.Controls.Add(_pairText);
        _pairBar.Controls.Add(_pairBuy);
        _people.EditValueChanged += (_, _) => RenderPair();
        Ui.EmptyText(_view, () => _emptyText);

        var (noticeHost, setNotice) = Ui.NoticeBar();
        _setNotice = setNotice;
        _setNotice(Ui.FlightNotice(null));

        Controls.Add(Ui.Card(_grid));
        Controls.Add(_pairBar);
        Controls.Add(noticeHost);
        Controls.Add(bar);
        Controls.Add(modeBar);
        Controls.Add(Ui.Header("🎫 Bilet Ara", "Önce ulaşım türünü seç: uçak, otobüs ya da tren. Uçakta tek yön ya da gidiş-dönüş arayabilirsin."));
        SetMode("Uçak");
        CheckoutView.Purchased += (_, _) => { if (!IsDisposed && _grid.DataSource != null) Search(); };
    }

    private SimpleButton KindButton(string text, bool roundTrip)
    {
        var b = new SimpleButton { Text = text, Size = new Size(Theme.Px(roundTrip ? 140 : 100), Theme.Px(36)), Margin = Theme.Px(0, 0, 6, 0), Cursor = Cursors.Hand };
        b.Click += (_, _) => { _isRoundTrip = roundTrip; UpdateModeUi(); if (_searched) Search(); };
        return b;
    }

    /// <summary>Seçili düğme dolu turkuaz, diğerleri beyaz.</summary>
    private static void PaintButton(SimpleButton b, bool selected, Color fill, Color text)
    {
        b.Appearance.BackColor = selected ? fill : Theme.Surface;
        b.Appearance.ForeColor = selected ? text : Theme.Text;
        b.Appearance.FontStyleDelta = selected ? FontStyle.Bold : FontStyle.Regular;
        b.Appearance.Options.UseBackColor = b.Appearance.Options.UseForeColor = true;
        b.AppearanceHovered.BackColor = selected ? fill : Theme.PrimaryLight;
        b.AppearanceHovered.ForeColor = selected ? text : Theme.PrimaryDark;
        b.AppearanceHovered.Options.UseBackColor = b.AppearanceHovered.Options.UseForeColor = true;
    }

    private void SetMode(string type)
    {
        _mode = type;
        if (type != "Uçak") _isRoundTrip = false;
        UpdateModeUi();
        _grid.DataSource = null;
        SetPairing(false);
        _emptyText = $"{type} seferi aramak için güzergâhı ve tarihi seçip \"Ara\"ya bas.";
        if (_searched) Search();   // daha önce arandıysa yeni türde hemen ara
    }

    /// <summary>Düğme renkleri, tarih alanları ve arama düğmesinin yazısı seçime göre güncellenir.</summary>
    private void UpdateModeUi()
    {
        foreach (var (type, b) in _modeButtons) PaintButton(b, type == _mode, Theme.Primary, Color.White);
        var flight = _mode == "Uçak";
        _tripKind.Visible = flight;
        PaintButton(_oneWay, !_isRoundTrip, Theme.PrimaryLight, Theme.PrimaryDark);
        PaintButton(_roundTrip, _isRoundTrip, Theme.PrimaryLight, Theme.PrimaryDark);
        _returnDate.Parent!.Visible = flight && _isRoundTrip;
        _dateCaption.Text = flight && _isRoundTrip ? "Gidiş" : "Tarih";
        _search.ToolTip = _mode switch { "Uçak" => "Uçuş ara", "Otobüs" => "Otobüs seferi ara", _ => "Tren seferi ara" };
        _setNotice(flight ? Ui.FlightNotice(null) : null);   // uçuş verisi notu yalnızca uçakta
    }

    private void Search()
    {
        var from = AppServices.Cities.GetById(Convert.ToInt32(_from.EditValue ?? 0));
        var to = AppServices.Cities.GetById(Convert.ToInt32(_to.EditValue ?? 0));
        if (from == null || to == null || from.Id == to.Id) { Ui.Warn(FindForm(), "Farklı iki şehir seç."); return; }
        var roundTrip = _mode == "Uçak" && _isRoundTrip;
        if (roundTrip && _returnDate.DateTime.Date < _date.DateTime.Date) { Ui.Warn(FindForm(), "Dönüş tarihi gidiş tarihinden önce olamaz."); return; }

        _searched = true;
        _emptyText = NoTripText(from, to);
        Cursor = Cursors.WaitCursor;
        try
        {
            var list = AppServices.Trips.Search(from.Id, to.Id, _date.DateTime, _mode);
            var notice = AppServices.Trips.LastNotice;
            var icon = _mode switch { "Uçak" => "✈", "Otobüs" => "🚌", _ => "🚆" };
            list.ForEach(t => t.Direction = $"{icon}  Gidiş  ·  {from.Name} → {to.Name}  ·  {_date.DateTime:dd MMMM yyyy dddd}");
            if (roundTrip)
            {
                var back = AppServices.Trips.Search(to.Id, from.Id, _returnDate.DateTime, _mode);
                notice ??= AppServices.Trips.LastNotice;
                back.ForEach(t => t.Direction = $"{icon}  Dönüş  ·  {to.Name} → {from.Name}  ·  {_returnDate.DateTime:dd MMMM yyyy dddd}");
                list.AddRange(back);
            }
            // Gidiş-dönüşte sonuçlar iki başlık altında gruplanır
            _dirCol.GroupIndex = roundTrip ? 0 : -1;
            _grid.DataSource = list;
            if (roundTrip) _view.ExpandAllGroups();
            SetPairing(roundTrip && list.Any(IsReturn) && !list.All(IsReturn));
            _setNotice(_mode switch { "Uçak" => Ui.FlightNotice(notice), "Otobüs" => Ui.BusNotice(notice, list), _ => null });
        }
        finally { Cursor = Cursors.Default; }
    }

    // ---------- Gidiş-dönüş seçimi

    private static bool IsReturn(Trip t) => t.Direction.Contains("Dönüş");

    /// <summary>İki yönde de uçuş varsa satırlardaki düğme "Seç" olur; yoksa her uçuş tek başına alınır.</summary>
    private void SetPairing(bool on)
    {
        _pairing = on;
        _outbound = _inbound = null;
        _rowButton.Caption = on ? "Seç" : "Satın Al";
        _pairBar.Visible = on;
        RenderPair();
        _view.LayoutChanged();
    }

    /// <summary>Uçuşu kendi yönü için seçer; seçili uçuşa yeniden basılırsa seçim kalkar.</summary>
    private void Pick(Trip t)
    {
        if (IsReturn(t)) _inbound = _inbound == t ? null : t;
        else _outbound = _outbound == t ? null : t;
        RenderPair();
        _view.LayoutChanged();
    }

    /// <summary>Dönüş, gidiş uçağı varmadan kalkıyorsa ikisi birlikte alınamaz.</summary>
    private bool PairFits => _outbound != null && _inbound != null && _inbound.DepartTime > _outbound.ArriveTime;

    private void RenderPair()
    {
        static string Short(Trip t) => $"{t.Company} {t.Code}, {t.DepartTime:dd MMM HH:mm}";
        _pairText.Text = (_outbound, _inbound) switch
        {
            (null, null) => "Önce gidiş, sonra dönüş uçuşunu <b>Seç</b>; ikisini birlikte satın al.",
            ({ } o, null) => $"<b>Gidiş:</b> {Short(o)}   ·   Şimdi dönüş uçuşunu seç.",
            (null, { } i) => $"<b>Dönüş:</b> {Short(i)}   ·   Şimdi gidiş uçuşunu seç.",
            ({ } o, { } i) when !PairFits => $"⚠  Dönüş uçuşu, gidiş uçuşu {o.ArriveTime:dd MMM HH:mm} saatinde varmadan kalkıyor. Daha geç bir dönüş seç.",
            ({ } o, { } i) => $"<b>Gidiş:</b> {Short(o)}   ·   <b>Dönüş:</b> {Short(i)}   ·   <b>Toplam {(o.Price + i.Price) * _people.Value:#,##0} ₺</b> ({_people.Value:0} yolcu)"
        };
        _pairBuy.Enabled = PairFits;
    }

    private void BuyPair()
    {
        if (!PairFits) return;
        CartItem Item(Trip t) => new() { Trip = t, People = (int)_people.Value };
        CheckoutView.Buy(FindForm(), Item(_outbound!), Item(_inbound!));
    }

    /// <summary>Sefer çıkmadığında nedenini türe göre açıklar.</summary>
    private string NoTripText(City from, City to) => (_date.DateTime.Date == DateTime.Today ? "Kalkmış seferler listelenmez. " : "") + _mode switch
    {
        "Uçak" => $"{from.Name} → {to.Name} için bu tarihte uçuş bulunamadı.\nUçak, havalimanı olan ve aralarında 250 km'den fazla mesafe bulunan şehirler arasında var.",
        "Otobüs" => $"{from.Name} → {to.Name} için otobüs seferi yok.\nOtobüs yalnızca yurt içinde, 1.600 km'den kısa güzergâhlarda var. Yurt dışı için uçağı dene.",
        _ => $"{from.Name} → {to.Name} için tren seferi yok.\nTren istasyonu olan şehirler: " +
             string.Join(", ", AppServices.Cities.All.Where(c => c.HasTrain).Select(c => c.Name)) + "."
    };

    internal static LookUpEdit CityLookUp()
    {
        var l = new LookUpEdit { Width = Theme.Px(165) };
        l.Properties.DataSource = AppServices.Cities.All;
        l.Properties.DisplayMember = nameof(City.Display);
        l.Properties.ValueMember = nameof(City.Id);
        l.Properties.Columns.Add(new LookUpColumnInfo(nameof(City.Display), "Şehir"));
        l.Properties.Columns.Add(new LookUpColumnInfo(nameof(City.Region), "Bölge"));
        l.Properties.NullText = "";
        l.Properties.SearchMode = SearchMode.AutoFilter;
        return l;
    }

    /// <summary>Başlığın altındaki beyaz arama kartı: etiketli alanlar yan yana dizilir.</summary>
    internal static Control SearchBar(params (string caption, Control editor)[] items)
    {
        var outer = new PanelControl { Dock = DockStyle.Top, Height = Theme.Px(104), BorderStyle = BorderStyles.NoBorder, Padding = Theme.Px(24, 0, 24, 16) };
        Theme.Back(outer, Theme.Background);
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = Theme.Px(12, 8, 12, 4), WrapContents = false, BackColor = Theme.Surface };
        panel.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Border);
            e.Graphics.DrawRectangle(pen, 0, 0, panel.Width - 1, panel.Height - 1);
        };
        foreach (var (caption, editor) in items)
        {
            // Her alan: üstte gri etiket, altında düzenleyici
            var cell = new Panel { Width = editor.Width, Height = Theme.Px(72), Margin = Theme.Px(4, 0, 6, 0), BackColor = Theme.Surface };
            var label = new LabelControl { Text = caption == "" ? " " : caption, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = Theme.Px(24) };
            label.Appearance.ForeColor = Theme.Muted;
            label.Appearance.Options.UseForeColor = true;
            editor.Dock = DockStyle.Top;
            if (editor is SimpleButton b) b.Height = Theme.Px(34);
            cell.Controls.Add(editor);
            cell.Controls.Add(label);
            panel.Controls.Add(cell);
        }
        outer.Controls.Add(panel);
        return outer;
    }
}

/// <summary>Elle otel arama ekranı.</summary>
public class HotelSearchView : XtraUserControl
{
    private readonly LookUpEdit _city = TicketSearchView.CityLookUp();
    private readonly DateEdit _in = new() { Width = Theme.Px(130) };
    private readonly DateEdit _out = new() { Width = Theme.Px(130) };
    private readonly SpinEdit _people = new() { Width = Theme.Px(70) };
    private readonly GridControl _grid;
    private readonly GridView _view;
    private readonly Action<string?> _setNotice;

    public HotelSearchView()
    {
        Dock = DockStyle.Fill;
        Theme.Back(this, Theme.Background);
        _city.EditValue = AppServices.Cities.All.First(c => c.Name == "Kapadokya").Id;
        _in.DateTime = DateTime.Today.AddDays(7);
        _out.DateTime = DateTime.Today.AddDays(10);
        _in.Properties.MinValue = DateTime.Today;
        _in.EditValueChanged += (_, _) => { if (_out.DateTime <= _in.DateTime) _out.DateTime = _in.DateTime.AddDays(1); };
        _people.Properties.MinValue = 1; _people.Properties.MaxValue = 9; _people.Properties.IsFloatValue = false; _people.Value = 2;
        var search = Ui.Button("🔍  Otel Ara", (_, _) => Search(), true);
        search.Width = Theme.Px(140);

        var bar = TicketSearchView.SearchBar(("Şehir", _city), ("Giriş", _in), ("Çıkış", _out), ("Kişi", _people), ("", search));

        (_grid, _view) = Ui.CreateGrid();
        Ui.Col(_view, nameof(Hotel.CityName), "Şehir", 100);
        Ui.Col(_view, nameof(Hotel.Name), "Otel", 230).AppearanceCell.FontStyleDelta = FontStyle.Bold;
        Ui.Col(_view, nameof(Hotel.StarText), "Yıldız", 100).AppearanceCell.ForeColor = Color.FromArgb(214, 150, 0);
        Ui.RatingCol(_view, 55);
        Ui.Col(_view, nameof(Hotel.Features), "Özellik / adres", 210);
        Ui.Col(_view, nameof(Hotel.PricePerNight), "Tahmini gecelik", 140, Ui.Money);
        Ui.Col(_view, nameof(Hotel.Nights), "Gece", 50).MinWidth = Theme.Px(52);
        Ui.Col(_view, nameof(Hotel.FreeRooms), "Boş oda", 75).MinWidth = Theme.Px(75);
        Ui.Col(_view, nameof(Hotel.TotalPrice), "Toplam", 100, Ui.Money).AppearanceCell.FontStyleDelta = FontStyle.Bold;
        _view.Columns[nameof(Hotel.TotalPrice)].MinWidth = Theme.Px(90);   // tutar dar ekranda da kesilmesin
        Ui.AddActionColumn<Hotel>(_grid, _view, "Rezerve Et", h =>
            CheckoutView.Buy(FindForm(), new CartItem { Hotel = h, CheckIn = _in.DateTime.Date, CheckOut = _out.DateTime.Date, People = (int)_people.Value }));
        Ui.AddActionColumn<Hotel>(_grid, _view, "Haritada Gör", h =>
        {
            if (h is { Lat: { } lat, Lon: { } lon }) Ui.OpenMap(lat, lon);
            else Ui.Info(FindForm(), "Bu örnek otelin konumu yok.");
        }, Theme.Primary);
        Ui.EmptyText(_view, () => _grid.DataSource == null
            ? "Şehri ve tarihleri seçip \"Otel Ara\"ya bas."
            : "Bu tarihlerde yeterli boş odası olan otel kalmadı. Başka bir tarih ya da şehir dene.");
        CheckoutView.Purchased += (_, _) => { if (!IsDisposed && _grid.DataSource != null) Search(); };

        (var notice, _setNotice) = Ui.NoticeBar();
        _setNotice(null);
        Controls.Add(Ui.Card(_grid));
        Controls.Add(notice);
        Controls.Add(bar);
        Controls.Add(Ui.Header("🏨 Otel Ara", "Yıldız, özellik ve fiyata göre otelleri karşılaştır."));
    }

    private void Search()
    {
        if (_city.EditValue == null) { Ui.Warn(FindForm(), "Şehir seç."); return; }
        if (_out.DateTime.Date <= _in.DateTime.Date) { Ui.Warn(FindForm(), "Çıkış tarihi girişten sonra olmalı."); return; }
        var hotels = AppServices.Hotels.Search(Convert.ToInt32(_city.EditValue), _in.DateTime, _out.DateTime, (int)_people.Value);
        _grid.DataSource = hotels;
        _setNotice("ℹ     " + Ui.HotelNotice(hotels));
    }
}
