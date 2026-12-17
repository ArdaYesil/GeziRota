using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>Elle bilet arama ekranı.</summary>
public class TicketSearchView : XtraUserControl
{
    private readonly LookUpEdit _from = CityLookUp();
    private readonly LookUpEdit _to = CityLookUp();
    private readonly DateEdit _date = new() { Width = Theme.Px(130) };
    private readonly SpinEdit _people = new() { Width = Theme.Px(70) };
    private readonly ComboBoxEdit _type = new() { Width = Theme.Px(105) };
    private readonly GridControl _grid;
    private readonly GridView _view;
    private string _emptyText = "Güzergâhı ve tarihi seçip \"Sefer Ara\"ya bas.";
    private readonly Action<string?> _setNotice;

    public TicketSearchView()
    {
        Dock = DockStyle.Fill;
        Theme.Back(this, Theme.Background);
        _from.EditValue = AppServices.Cities.All.First(c => c.Name == "İstanbul").Id;
        _to.EditValue = AppServices.Cities.All.First(c => c.Name == "Antalya").Id;
        _date.DateTime = DateTime.Today.AddDays(7);
        _date.Properties.MinValue = DateTime.Today;
        _people.Properties.MinValue = 1; _people.Properties.MaxValue = 9; _people.Properties.IsFloatValue = false; _people.Value = 1;
        _type.Properties.Items.AddRange(new[] { "Tümü", "Uçak", "Otobüs", "Tren" });
        _type.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        _type.SelectedIndex = 0;

        var swap = Ui.Button("⇄", (_, _) => (_from.EditValue, _to.EditValue) = (_to.EditValue, _from.EditValue));
        swap.Width = Theme.Px(44);
        var search = Ui.Button("🔍  Sefer Ara", (_, _) => Search(), true);
        search.Width = Theme.Px(140);

        var bar = SearchBar(("Nereden", _from), ("", swap), ("Nereye", _to), ("Tarih", _date), ("Yolcu", _people), ("Tür", _type), ("", search));

        (_grid, _view) = Ui.CreateGrid();
        Ui.Col(_view, nameof(Trip.Type), "Tür", 85);
        Ui.Col(_view, nameof(Trip.Company), "Firma", 150).AppearanceCell.FontStyleDelta = FontStyle.Bold;
        Ui.Col(_view, nameof(Trip.Code), "Sefer", 80);
        Ui.Col(_view, nameof(Trip.FromCity), "Nereden", 110);
        Ui.Col(_view, nameof(Trip.ToCity), "Nereye", 110);
        Ui.Col(_view, nameof(Trip.DepartTime), "Kalkış", 140, "dd.MM.yyyy HH:mm");
        Ui.Col(_view, nameof(Trip.ArriveTime), "Varış", 120, "dd.MM HH:mm");
        Ui.Col(_view, nameof(Trip.Duration), "Süre", 100);
        Ui.Col(_view, nameof(Trip.FreeSeats), "Boş koltuk", 80);
        Ui.Col(_view, nameof(Trip.Price), "Kişi başı", 90, Ui.Money).AppearanceCell.FontStyleDelta = FontStyle.Bold;
        Ui.SourceCol(_view);
        Ui.AddActionColumn<Trip>(_grid, _view, "Satın Al", t =>
            CheckoutForm.Buy(FindForm(), new CartItem { Trip = t, People = (int)_people.Value }));
        Ui.EmptyText(_view, () => _emptyText);

        var (noticeHost, setNotice) = Ui.NoticeBar();
        _setNotice = setNotice;
        _setNotice(Ui.FlightNotice(null));

        Controls.Add(Ui.Card(_grid));
        Controls.Add(noticeHost);
        Controls.Add(bar);
        Controls.Add(Ui.Header("🎫 Bilet Ara", "Uçak, otobüs ve tren seferlerini karşılaştır, en uygununu seç."));
        CheckoutForm.Purchased += (_, _) => { if (!IsDisposed && _grid.DataSource != null) Search(); };
    }

    private void Search()
    {
        var from = Convert.ToInt32(_from.EditValue ?? 0);
        var to = Convert.ToInt32(_to.EditValue ?? 0);
        if (from == 0 || to == 0 || from == to) { Ui.Warn(FindForm(), "Farklı iki şehir seç."); return; }
        _emptyText = "Bu güzergâh ve tarih için sefer bulunamadı.\n(Yurt dışı şehirlere yalnızca uçak var; yakın şehirler arasında uçak yok.)";
        Cursor = Cursors.WaitCursor;
        try { _grid.DataSource = AppServices.Trips.Search(from, to, _date.DateTime, _type.Text); }
        finally { Cursor = Cursors.Default; }
        _setNotice(Ui.FlightNotice(AppServices.Trips.LastNotice));
    }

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
        Ui.Col(_view, nameof(Hotel.StarText), "Yıldız", 75).AppearanceCell.ForeColor = Color.FromArgb(214, 150, 0);
        Ui.Col(_view, nameof(Hotel.Rating), "Puan", 55, "0.0");
        Ui.Col(_view, nameof(Hotel.Features), "Özellikler", 300);
        Ui.Col(_view, nameof(Hotel.PricePerNight), "Gecelik", 90, Ui.Money);
        Ui.Col(_view, nameof(Hotel.Nights), "Gece", 50);
        Ui.Col(_view, nameof(Hotel.TotalPrice), "Toplam", 100, Ui.Money).AppearanceCell.FontStyleDelta = FontStyle.Bold;
        Ui.AddActionColumn<Hotel>(_grid, _view, "Rezerve Et", h =>
            CheckoutForm.Buy(FindForm(), new CartItem { Hotel = h, CheckIn = _in.DateTime.Date, CheckOut = _out.DateTime.Date, People = (int)_people.Value }));
        Ui.EmptyText(_view, "Şehri ve tarihleri seçip \"Otel Ara\"ya bas.");

        Controls.Add(Ui.Card(_grid));
        Controls.Add(bar);
        Controls.Add(Ui.Header("🏨 Otel Ara", "Yıldız, puan ve fiyata göre otelleri karşılaştır."));
    }

    private void Search()
    {
        if (_city.EditValue == null) { Ui.Warn(FindForm(), "Şehir seç."); return; }
        if (_out.DateTime.Date <= _in.DateTime.Date) { Ui.Warn(FindForm(), "Çıkış tarihi girişten sonra olmalı."); return; }
        _grid.DataSource = AppServices.Hotels.Search(Convert.ToInt32(_city.EditValue), _in.DateTime, _out.DateTime, (int)_people.Value);
    }
}
