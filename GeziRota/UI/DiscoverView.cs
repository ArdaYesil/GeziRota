using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;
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

    private readonly LabelControl _warning = new();
    private readonly GridControl _recGrid;
    private readonly GridView _recView;
    private readonly XtraTabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly LabelControl _packageLabel = new();
    private readonly MemoEdit _planMemo = new() { Dock = DockStyle.Fill };
    private readonly GridControl _tripGrid;
    private readonly GridView _tripView;
    private readonly GridControl _hotelGrid;
    private readonly GridView _hotelView;
    private readonly XtraTabPage _tabPackage = new() { Text = "🎁 Paket önerisi" };
    private readonly XtraTabPage _tabPlan = new() { Text = "🗺 Gezi planı" };
    private readonly XtraTabPage _tabTrips = new() { Text = "🎫 Ulaşım biletleri" };
    private readonly XtraTabPage _tabHotels = new() { Text = "🏨 Konaklama" };

    private TripRequest? _lastRequest;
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

        // ---- Sol: istek formu
        _origin.Properties.DataSource = TravelRepository.Cities.Where(c => c.IsDomestic).ToList();
        _origin.Properties.DisplayMember = nameof(City.Name);
        _origin.Properties.ValueMember = nameof(City.Id);
        _origin.Properties.Columns.Add(new LookUpColumnInfo(nameof(City.Name), "Şehir"));
        _origin.Properties.Columns.Add(new LookUpColumnInfo(nameof(City.Region), "Bölge"));
        _origin.Properties.NullText = "";
        _origin.EditValue = TravelRepository.Cities.First(c => c.Name == "İstanbul").Id;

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
        _note.Height = 80;

        _btnAi = Ui.Button("✨  Yapay Zekâ ile Öner", async (_, _) => await RunAsync(false), true);
        _btnRandom = Ui.Button("🎲  Rastgele Bir Yer Öner", async (_, _) => await RunAsync(true));

        var form = new LayoutControl { Dock = DockStyle.Fill };
        form.Root.GroupBordersVisible = false;
        AddItem(form, "Nereden yola çıkıyorsun?", _origin);
        AddItem(form, "Gidiş tarihi", _start);
        AddItem(form, "Dönüş tarihi", _end);
        AddItem(form, "Kişi sayısı", _people);
        AddItem(form, "Toplam bütçe (ulaşım + otel)", _budget);
        AddItem(form, "Neleri seversin?", _interests);
        AddItem(form, "", _domestic).TextVisible = false;
        var noteItem = AddItem(form, "Aklındaki tatili anlat (isteğe bağlı)", _note);
        noteItem.SizeConstraintsType = SizeConstraintsType.Custom;
        noteItem.MinSize = new Size(100, 100);
        noteItem.MaxSize = new Size(0, 100);
        AddButton(form, _btnAi);
        AddButton(form, _btnRandom);
        _progressItem = AddItem(form, "", _progress);
        _progressItem.TextVisible = false;
        _progressItem.Visibility = DevExpress.XtraLayout.Utils.LayoutVisibility.Never;
        form.Root.AddItem(new EmptySpaceItem());

        // ---- Sağ: öneriler + ayrıntılar
        _warning.Dock = DockStyle.Top;
        _warning.AutoSizeMode = LabelAutoSizeMode.Vertical;
        _warning.Padding = new Padding(10, 6, 10, 6);
        _warning.Appearance.BackColor = Color.FromArgb(255, 244, 206);
        _warning.Appearance.ForeColor = Color.FromArgb(120, 80, 0);
        _warning.Appearance.Options.UseBackColor = true;
        _warning.Visible = false;

        (_recGrid, _recView) = Ui.CreateGrid();
        Ui.Col(_recView, nameof(Recommendation.CityText), "Yer", 130).AppearanceCell.FontStyleDelta = FontStyle.Bold;
        Ui.Col(_recView, nameof(Recommendation.Title), "Öneri", 220);
        var reasonCol = Ui.Col(_recView, nameof(Recommendation.Reason), "Neden sana uygun?", 480);
        reasonCol.ColumnEdit = new RepositoryItemMemoEdit { WordWrap = true };
        Ui.Col(_recView, nameof(Recommendation.Source), "Kaynak", 90);
        _recView.OptionsView.RowAutoHeight = true;
        _recView.FocusedRowChanged += (_, _) => ShowDetail(_recView.GetFocusedRow() as Recommendation);
        _recGrid.DataSource = new List<Recommendation>();

        // Paket sekmesi
        _packageLabel.AllowHtmlString = true;
        _packageLabel.AutoSizeMode = LabelAutoSizeMode.Vertical;
        _packageLabel.Dock = DockStyle.Top;
        _packageLabel.Padding = new Padding(14);
        _packageLabel.Appearance.FontSizeDelta = 1;
        _packageLabel.Text = "Soldan tercihlerini seçip <b>Yapay Zekâ ile Öner</b> ya da <b>Rastgele Bir Yer Öner</b>'e bas.";
        var pkgButtons = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 50, Padding = new Padding(10, 4, 10, 4) };
        pkgButtons.Controls.Add(SizeBtn(Ui.Button("🛒  Paketi Satın Al", (_, _) => BuyPackage(), true), 190));
        pkgButtons.Controls.Add(SizeBtn(Ui.Button("💾  Planı Kaydet", (_, _) => SavePlan()), 150));
        pkgButtons.Controls.Add(SizeBtn(Ui.Button("Diğer biletler", (_, _) => _tabs.SelectedTabPage = _tabTrips), 130));
        pkgButtons.Controls.Add(SizeBtn(Ui.Button("Diğer oteller", (_, _) => _tabs.SelectedTabPage = _tabHotels), 130));
        var pkgScroll = new XtraScrollableControl { Dock = DockStyle.Fill };
        pkgScroll.Controls.Add(pkgButtons);
        pkgScroll.Controls.Add(_packageLabel);
        _tabPackage.Controls.Add(pkgScroll);

        _planMemo.Properties.ReadOnly = true;
        _planMemo.Properties.ScrollBars = ScrollBars.Vertical;
        _planMemo.Font = new Font("Segoe UI", 10.5f);
        _tabPlan.Controls.Add(_planMemo);

        (_tripGrid, _tripView) = Ui.CreateGrid();
        Ui.Col(_tripView, nameof(Trip.Direction), "Yön", 60);
        Ui.Col(_tripView, nameof(Trip.Icon), "", 30);
        Ui.Col(_tripView, nameof(Trip.Type), "Tür", 65);
        Ui.Col(_tripView, nameof(Trip.Company), "Firma", 130);
        Ui.Col(_tripView, nameof(Trip.Code), "Sefer", 70);
        Ui.Col(_tripView, nameof(Trip.FromCity), "Nereden", 95);
        Ui.Col(_tripView, nameof(Trip.ToCity), "Nereye", 95);
        Ui.Col(_tripView, nameof(Trip.DepartTime), "Kalkış", 115, "dd.MM.yyyy HH:mm");
        Ui.Col(_tripView, nameof(Trip.ArriveTime), "Varış", 115, "dd.MM HH:mm");
        Ui.Col(_tripView, nameof(Trip.Duration), "Süre", 80);
        Ui.Col(_tripView, nameof(Trip.FreeSeats), "Boş koltuk", 75);
        Ui.Col(_tripView, nameof(Trip.Price), "Kişi başı", 85, Ui.Money);
        Ui.AddActionColumn<Trip>(_tripGrid, _tripView, "Satın Al", t =>
            CheckoutForm.Buy(FindForm(), new CartItem { Trip = t, People = _lastRequest?.People ?? 1 }));
        _tabTrips.Controls.Add(_tripGrid);

        (_hotelGrid, _hotelView) = Ui.CreateGrid();
        Ui.Col(_hotelView, nameof(Hotel.Name), "Otel", 220).AppearanceCell.FontStyleDelta = FontStyle.Bold;
        Ui.Col(_hotelView, nameof(Hotel.StarText), "Yıldız", 75);
        Ui.Col(_hotelView, nameof(Hotel.Rating), "Puan", 50, "0.0");
        Ui.Col(_hotelView, nameof(Hotel.Features), "Özellikler", 280);
        Ui.Col(_hotelView, nameof(Hotel.PricePerNight), "Gecelik", 85, Ui.Money);
        Ui.Col(_hotelView, nameof(Hotel.Nights), "Gece", 45);
        Ui.Col(_hotelView, nameof(Hotel.TotalPrice), "Toplam", 95, Ui.Money);
        Ui.AddActionColumn<Hotel>(_hotelGrid, _hotelView, "Rezerve Et", h =>
        {
            if (_lastRequest == null) return;
            CheckoutForm.Buy(FindForm(), new CartItem { Hotel = h, CheckIn = _lastRequest.Start, CheckOut = _lastRequest.End, People = _lastRequest.People });
        });
        _tabHotels.Controls.Add(_hotelGrid);

        _tabs.TabPages.AddRange([_tabPackage, _tabPlan, _tabTrips, _tabHotels]);

        var rightSplit = new SplitContainerControl { Dock = DockStyle.Fill, Horizontal = false };
        rightSplit.Panel1.Controls.Add(_recGrid);
        rightSplit.Panel2.Controls.Add(_tabs);
        rightSplit.SplitterPosition = 230;

        var right = new PanelControl { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder };
        right.Controls.Add(rightSplit);
        right.Controls.Add(_warning);

        var main = new SplitContainerControl { Dock = DockStyle.Fill };
        main.Panel1.Controls.Add(form);
        main.Panel1.Controls.Add(Ui.Header("✨ Nereye gitsem?"));
        main.Panel2.Controls.Add(right);
        main.FixedPanel = SplitFixedPanel.Panel1;
        main.SplitterPosition = 340;
        Controls.Add(main);

        CheckoutForm.Purchased += (_, _) => { if (_current != null && !IsDisposed) ShowDetail(_current); };
    }

    private static LayoutControlItem AddItem(LayoutControl lc, string caption, Control c)
    {
        var item = lc.Root.AddItem(caption, c);
        item.TextLocation = DevExpress.Utils.Locations.Top;
        return item;
    }

    private static void AddButton(LayoutControl lc, SimpleButton b)
    {
        var item = lc.Root.AddItem("", b);
        item.TextVisible = false;
        item.SizeConstraintsType = SizeConstraintsType.Custom;
        item.MinSize = new Size(100, 42);
        item.MaxSize = new Size(0, 42);
    }

    private static SimpleButton SizeBtn(SimpleButton b, int width)
    {
        b.Width = width;
        b.Height = 36;
        return b;
    }

    private TripRequest? BuildRequest(bool surprise)
    {
        var origin = TravelRepository.CityById(Convert.ToInt32(_origin.EditValue ?? 0));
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
            var (list, warning) = await AiService.RecommendAsync(req, _cts.Token);
            _lastRequest = req;
            _warning.Text = warning ?? "";
            _warning.Visible = warning != null;
            _recGrid.DataSource = list;
            _recView.FocusedRowHandle = 0;
            ShowDetail(list.FirstOrDefault());
        }
        catch (OperationCanceledException) { }
        finally { SetBusy(false); }
    }

    private void SetBusy(bool busy)
    {
        _btnAi.Enabled = _btnRandom.Enabled = !busy;
        if (_progressItem != null)
            _progressItem.Visibility = busy ? DevExpress.XtraLayout.Utils.LayoutVisibility.Always : DevExpress.XtraLayout.Utils.LayoutVisibility.Never;
        _btnAi.Text = busy ? "Yapay zekâ düşünüyor…" : "✨  Yapay Zekâ ile Öner";
    }

    private void ShowDetail(Recommendation? rec)
    {
        _current = rec;
        if (rec?.City == null || _lastRequest == null)
        {
            _tripGrid.DataSource = null;
            _hotelGrid.DataSource = null;
            _planMemo.Text = "";
            return;
        }
        var req = _lastRequest;
        var city = rec.City;

        var outTrips = TravelRepository.SearchTrips(req.Origin.Id, city.Id, req.Start);
        var backTrips = TravelRepository.SearchTrips(city.Id, req.Origin.Id, req.End);
        backTrips.ForEach(t => t.Direction = "Dönüş");
        var hotels = TravelRepository.SearchHotels(city.Id, req.Start, req.End, req.People);

        _tripGrid.DataSource = outTrips.Concat(backTrips).ToList();
        _hotelGrid.DataSource = hotels;
        _planMemo.Text = rec.PlanText().Replace("\n", Environment.NewLine);

        _package = TravelRepository.SuggestPackage(req, city, outTrips, backTrips, hotels);
        var (o, b, h) = _package;
        var rooms = Math.Max(1, (req.People + 1) / 2);

        var sb = new System.Text.StringBuilder();
        sb.Append($"<size=+4><b>{city.Display}</b></size>   <color=gray>{city.Region} • en iyi sezon: {city.BestSeason}</color><br>");
        sb.Append($"<i>{Esc(rec.Title)}</i><br><br>");
        if (o == null)
        {
            sb.Append($"<color=red>{req.Start:dd.MM.yyyy} tarihinde {req.Origin.Name} → {city.Name} için doğrudan sefer bulunamadı.</color><br>" +
                      "Başka bir tarih ya da öneri deneyebilirsin.<br><br>");
        }
        else
        {
            sb.Append("<b>Bu bileti alırsan:</b><br>");
            sb.Append($"   {o.Icon} <b>Gidiş:</b> {o.Company} {o.Code} • {o.FromCity} {o.DepartTime:HH:mm} → {o.ToCity} {o.ArriveTime:HH:mm} ({o.Duration}) • {o.DepartTime:dd MMMM ddd}  —  <b>{o.Price * req.People:#,##0} ₺</b><br>");
            if (b != null)
                sb.Append($"   {b.Icon} <b>Dönüş:</b> {b.Company} {b.Code} • {b.FromCity} {b.DepartTime:HH:mm} → {b.ToCity} {b.ArriveTime:HH:mm} ({b.Duration}) • {b.DepartTime:dd MMMM ddd}  —  <b>{b.Price * req.People:#,##0} ₺</b><br>");
            else
                sb.Append("   <color=red>Dönüş tarihinde uygun sefer yok.</color><br>");
            sb.Append("<br>");
        }
        if (h != null)
        {
            sb.Append("<b>Burada kalırsın:</b><br>");
            sb.Append($"   🏨 <b>{Esc(h.Name)}</b> {h.StarText}  (puan {h.Rating:0.0})<br>");
            sb.Append($"   {Esc(h.Features)}<br>");
            sb.Append($"   {req.Start:dd.MM} – {req.End:dd.MM.yyyy}, {h.Nights} gece, {rooms} oda  —  <b>{h.TotalPrice:#,##0} ₺</b><br><br>");
        }
        var total = (o?.Price ?? 0) * req.People + (b?.Price ?? 0) * req.People + (h?.TotalPrice ?? 0);
        sb.Append($"<size=+3><b>Paket toplamı: {total:#,##0} ₺</b></size>  <color=gray>({req.People} kişi)</color>");
        if (req.Budget > 0)
            sb.Append(total <= req.Budget
                ? $"   <color=green>✔ Bütçene uygun ({req.Budget - total:#,##0} ₺ artıyor)</color>"
                : $"   <color=red>✖ Bütçeni {total - req.Budget:#,##0} ₺ aşıyor</color>");
        if (rec.EstimatedDailyCost > 0)
            sb.Append($"<br><color=gray>Yeme-içme ve gezi için kişi başı günlük ~{rec.EstimatedDailyCost:#,##0} ₺ ayırmanı öneririm.</color>");
        sb.Append("<br><br><b>Neden burası?</b><br>").Append(Esc(rec.Reason));
        if (rec.Highlights.Count > 0)
            sb.Append("<br><br><b>Mutlaka gör:</b> ").Append(Esc(string.Join(" • ", rec.Highlights)));

        _packageLabel.Text = sb.ToString();
        _tabs.SelectedTabPage = _tabPackage;
    }

    private static string Esc(string s) => s.Replace("<", "&lt;").Replace(">", "&gt;");

    private void BuyPackage()
    {
        if (_current == null || _lastRequest == null) { Ui.Info(FindForm(), "Önce bir öneri al."); return; }
        var (o, b, h) = _package;
        var items = new List<CartItem>();
        if (o != null) items.Add(new CartItem { Trip = o, People = _lastRequest.People });
        if (b != null) items.Add(new CartItem { Trip = b, People = _lastRequest.People });
        if (h != null) items.Add(new CartItem { Hotel = h, CheckIn = _lastRequest.Start, CheckOut = _lastRequest.End, People = _lastRequest.People });
        if (items.Count == 0) { Ui.Warn(FindForm(), "Bu öneri için satın alınabilir bilet ya da otel yok."); return; }
        CheckoutForm.Buy(FindForm(), items.ToArray());
    }

    private void SavePlan()
    {
        if (_current == null || _lastRequest == null) { Ui.Info(FindForm(), "Önce bir öneri al."); return; }
        if (!LoginForm.EnsureLoggedIn(FindForm(), "Planını kaydetmek için giriş yapmalısın.")) return;
        TravelRepository.SavePlan(AuthService.CurrentUser!.Id, _current, _lastRequest);
        Ui.Info(FindForm(), "Plan kaydedildi. \"Gezi Planlarım\" ekranından ulaşabilirsin.");
    }
}
