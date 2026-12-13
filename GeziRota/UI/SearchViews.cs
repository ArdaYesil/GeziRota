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
    private readonly DateEdit _date = new() { Width = 130 };
    private readonly SpinEdit _people = new() { Width = 70 };
    private readonly ComboBoxEdit _type = new() { Width = 110 };
    private readonly GridControl _grid;
    private readonly GridView _view;
    private readonly LabelControl _empty = new() { Dock = DockStyle.Top, Padding = new Padding(12), AutoSizeMode = LabelAutoSizeMode.Vertical };

    public TicketSearchView()
    {
        Dock = DockStyle.Fill;
        _from.EditValue = TravelRepository.Cities.First(c => c.Name == "İstanbul").Id;
        _to.EditValue = TravelRepository.Cities.First(c => c.Name == "Antalya").Id;
        _date.DateTime = DateTime.Today.AddDays(7);
        _date.Properties.MinValue = DateTime.Today;
        _people.Properties.MinValue = 1; _people.Properties.MaxValue = 9; _people.Properties.IsFloatValue = false; _people.Value = 1;
        _type.Properties.Items.AddRange(new[] { "Tümü", "Uçak", "Otobüs", "Tren" });
        _type.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        _type.SelectedIndex = 0;

        var swap = Ui.Button("⇄", (_, _) => (_from.EditValue, _to.EditValue) = (_to.EditValue, _from.EditValue));
        swap.Width = 40;
        var search = Ui.Button("🔍  Sefer Ara", (_, _) => Search(), true);
        search.Width = 140;

        var bar = SearchBar(("Nereden", _from), ("", swap), ("Nereye", _to), ("Tarih", _date), ("Yolcu", _people), ("Tür", _type), ("", search));

        (_grid, _view) = Ui.CreateGrid();
        Ui.Col(_view, nameof(Trip.Icon), "", 30);
        Ui.Col(_view, nameof(Trip.Type), "Tür", 70);
        Ui.Col(_view, nameof(Trip.Company), "Firma", 150);
        Ui.Col(_view, nameof(Trip.Code), "Sefer", 80);
        Ui.Col(_view, nameof(Trip.FromCity), "Nereden", 110);
        Ui.Col(_view, nameof(Trip.ToCity), "Nereye", 110);
        Ui.Col(_view, nameof(Trip.DepartTime), "Kalkış", 120, "dd.MM.yyyy HH:mm");
        Ui.Col(_view, nameof(Trip.ArriveTime), "Varış", 120, "dd.MM HH:mm");
        Ui.Col(_view, nameof(Trip.Duration), "Süre", 90);
        Ui.Col(_view, nameof(Trip.FreeSeats), "Boş koltuk", 80);
        Ui.Col(_view, nameof(Trip.Price), "Kişi başı", 90, Ui.Money);
        Ui.AddActionColumn<Trip>(_grid, _view, "Satın Al", t =>
            CheckoutForm.Buy(FindForm(), new CartItem { Trip = t, People = (int)_people.Value }));

        Controls.Add(_grid);
        Controls.Add(_empty);
        Controls.Add(bar);
        Controls.Add(Ui.Header("🎫 Bilet Ara"));
        _empty.Visible = false;
        CheckoutForm.Purchased += (_, _) => { if (!IsDisposed && _grid.DataSource != null) Search(); };
    }

    private void Search()
    {
        var from = Convert.ToInt32(_from.EditValue ?? 0);
        var to = Convert.ToInt32(_to.EditValue ?? 0);
        if (from == 0 || to == 0 || from == to) { Ui.Warn(FindForm(), "Farklı iki şehir seç."); return; }
        var list = TravelRepository.SearchTrips(from, to, _date.DateTime, _type.Text);
        _grid.DataSource = list;
        _empty.Visible = list.Count == 0;
        _empty.Text = "Bu güzergâh ve tarih için sefer bulunamadı. (Yurt dışı şehirlere yalnızca uçak, yakın şehirler arasında uçak yoktur.)";
    }

    internal static LookUpEdit CityLookUp()
    {
        var l = new LookUpEdit { Width = 170 };
        l.Properties.DataSource = TravelRepository.Cities;
        l.Properties.DisplayMember = nameof(City.Display);
        l.Properties.ValueMember = nameof(City.Id);
        l.Properties.Columns.Add(new LookUpColumnInfo(nameof(City.Display), "Şehir"));
        l.Properties.Columns.Add(new LookUpColumnInfo(nameof(City.Region), "Bölge"));
        l.Properties.NullText = "";
        l.Properties.SearchMode = SearchMode.AutoFilter;
        return l;
    }

    internal static Control SearchBar(params (string caption, Control editor)[] items)
    {
        var panel = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(10, 4, 10, 4), WrapContents = false };
        foreach (var (caption, editor) in items)
        {
            var cell = new TableLayoutPanel { RowCount = 2, ColumnCount = 1, AutoSize = true, Margin = new Padding(4, 0, 4, 0) };
            cell.Controls.Add(new LabelControl { Text = caption == "" ? " " : caption }, 0, 0);
            editor.Margin = new Padding(0, 2, 0, 0);
            if (editor is SimpleButton b) b.Height = 30;
            cell.Controls.Add(editor, 0, 1);
            panel.Controls.Add(cell);
        }
        return panel;
    }
}

/// <summary>Elle otel arama ekranı.</summary>
public class HotelSearchView : XtraUserControl
{
    private readonly LookUpEdit _city = TicketSearchView.CityLookUp();
    private readonly DateEdit _in = new() { Width = 130 };
    private readonly DateEdit _out = new() { Width = 130 };
    private readonly SpinEdit _people = new() { Width = 70 };
    private readonly GridControl _grid;
    private readonly GridView _view;

    public HotelSearchView()
    {
        Dock = DockStyle.Fill;
        _city.EditValue = TravelRepository.Cities.First(c => c.Name == "Kapadokya").Id;
        _in.DateTime = DateTime.Today.AddDays(7);
        _out.DateTime = DateTime.Today.AddDays(10);
        _in.Properties.MinValue = DateTime.Today;
        _in.EditValueChanged += (_, _) => { if (_out.DateTime <= _in.DateTime) _out.DateTime = _in.DateTime.AddDays(1); };
        _people.Properties.MinValue = 1; _people.Properties.MaxValue = 9; _people.Properties.IsFloatValue = false; _people.Value = 2;
        var search = Ui.Button("🔍  Otel Ara", (_, _) => Search(), true);
        search.Width = 140;

        var bar = TicketSearchView.SearchBar(("Şehir", _city), ("Giriş", _in), ("Çıkış", _out), ("Kişi", _people), ("", search));

        (_grid, _view) = Ui.CreateGrid();
        Ui.Col(_view, nameof(Hotel.CityName), "Şehir", 100);
        Ui.Col(_view, nameof(Hotel.Name), "Otel", 230).AppearanceCell.FontStyleDelta = FontStyle.Bold;
        Ui.Col(_view, nameof(Hotel.StarText), "Yıldız", 75);
        Ui.Col(_view, nameof(Hotel.Rating), "Puan", 55, "0.0");
        Ui.Col(_view, nameof(Hotel.Features), "Özellikler", 300);
        Ui.Col(_view, nameof(Hotel.PricePerNight), "Gecelik", 90, Ui.Money);
        Ui.Col(_view, nameof(Hotel.Nights), "Gece", 50);
        Ui.Col(_view, nameof(Hotel.TotalPrice), "Toplam", 100, Ui.Money);
        Ui.AddActionColumn<Hotel>(_grid, _view, "Rezerve Et", h =>
            CheckoutForm.Buy(FindForm(), new CartItem { Hotel = h, CheckIn = _in.DateTime.Date, CheckOut = _out.DateTime.Date, People = (int)_people.Value }));

        Controls.Add(_grid);
        Controls.Add(bar);
        Controls.Add(Ui.Header("🏨 Otel Ara"));
    }

    private void Search()
    {
        if (_city.EditValue == null) { Ui.Warn(FindForm(), "Şehir seç."); return; }
        if (_out.DateTime.Date <= _in.DateTime.Date) { Ui.Warn(FindForm(), "Çıkış tarihi girişten sonra olmalı."); return; }
        _grid.DataSource = TravelRepository.SearchHotels(Convert.ToInt32(_city.EditValue), _in.DateTime, _out.DateTime, (int)_people.Value);
    }
}
