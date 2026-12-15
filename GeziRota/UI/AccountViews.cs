using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>Giriş gerektiren ekranlar için ortak taban: giriş yoksa "Giriş yap" kutusu gösterir.</summary>
public abstract class AccountViewBase : XtraUserControl
{
    private readonly PanelControl _loginPanel = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder };
    protected readonly PanelControl Content = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder };

    protected AccountViewBase(string title)
    {
        Dock = DockStyle.Fill;
        var msg = new LabelControl
        {
            Text = "Bu ekranı görmek için giriş yapmalısın.", AutoSizeMode = LabelAutoSizeMode.None,
            Bounds = new Rectangle(20, 20, 500, 30)
        };
        msg.Appearance.FontSizeDelta = 2;
        var btn = Ui.Button("Giriş Yap / Kayıt Ol", (_, _) => LoginForm.EnsureLoggedIn(FindForm()), true);
        btn.Bounds = new Rectangle(20, 60, 200, 38);
        _loginPanel.Controls.AddRange([msg, btn]);

        Controls.Add(Content);
        Controls.Add(_loginPanel);
        Controls.Add(Ui.Header(title));

        AppServices.Auth.SessionChanged += OnSession;
        CheckoutForm.Purchased += OnSession;
        Disposed += (_, _) => { AppServices.Auth.SessionChanged -= OnSession; CheckoutForm.Purchased -= OnSession; };
        Load += (_, _) => RefreshView();
    }

    private void OnSession(object? s, EventArgs e) => RefreshView();

    public void RefreshView()
    {
        _loginPanel.Visible = !AppServices.Auth.IsLoggedIn;
        Content.Visible = AppServices.Auth.IsLoggedIn;
        if (AppServices.Auth.IsLoggedIn) LoadData(AppServices.Auth.CurrentUser!.Id);
    }

    protected abstract void LoadData(int userId);
}

public class BookingsView : AccountViewBase
{
    private readonly GridControl _grid;
    private readonly GridView _view;

    public BookingsView() : base("🧳 Rezervasyonlarım")
    {
        (_grid, _view) = Ui.CreateGrid();
        Ui.Col(_view, nameof(Booking.Pnr), "PNR", 70).AppearanceCell.FontStyleDelta = FontStyle.Bold;
        Ui.Col(_view, nameof(Booking.Kind), "Tür", 55);
        Ui.Col(_view, nameof(Booking.Title), "Rezervasyon", 230);
        Ui.Col(_view, nameof(Booking.Detail), "Ayrıntı", 260);
        Ui.Col(_view, nameof(Booking.StartDate), "Başlangıç", 115, "dd.MM.yyyy HH:mm");
        Ui.Col(_view, nameof(Booking.EndDate), "Bitiş", 115, "dd.MM.yyyy HH:mm");
        Ui.Col(_view, nameof(Booking.People), "Kişi", 45);
        Ui.Col(_view, nameof(Booking.TotalPrice), "Tutar", 90, Ui.Money);
        Ui.Col(_view, nameof(Booking.Status), "Durum", 65);
        Ui.Col(_view, nameof(Booking.PackageCode), "Paket", 90);
        Ui.AddActionColumn<Booking>(_grid, _view, "İptal Et", Cancel);
        _view.RowStyle += (_, e) =>
        {
            if (e.RowHandle >= 0 && _view.GetRow(e.RowHandle) is Booking b && b.Status == "İptal")
                e.Appearance.ForeColor = Color.Gray;
        };
        Content.Controls.Add(_grid);
        Content.Controls.Add(Ui.ExportBar(_grid, "Rezervasyonlarim"));
    }

    protected override void LoadData(int userId) => _grid.DataSource = AppServices.Bookings.GetByUser(userId);

    private void Cancel(Booking b)
    {
        if (b.Status == "İptal") return;
        if (b.StartDate < DateTime.Now) { Ui.Warn(FindForm(), "Geçmiş tarihli rezervasyon iptal edilemez."); return; }
        if (XtraMessageBox.Show(FindForm(), $"{b.Pnr} kodlu rezervasyon iptal edilsin mi?\n{b.Title}", "İptal",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        AppServices.Bookings.Cancel(AppServices.Auth.CurrentUser!.Id, b.Id);
        LoadData(AppServices.Auth.CurrentUser.Id);
    }
}

public class PlansView : AccountViewBase
{
    private readonly GridControl _grid;
    private readonly GridView _view;
    private readonly MemoEdit _memo = new() { Dock = DockStyle.Fill };

    public PlansView() : base("🗺 Gezi Planlarım")
    {
        (_grid, _view) = Ui.CreateGrid();
        Ui.Col(_view, nameof(TravelPlan.CityName), "Yer", 100).AppearanceCell.FontStyleDelta = FontStyle.Bold;
        Ui.Col(_view, nameof(TravelPlan.Title), "Plan", 260);
        Ui.Col(_view, nameof(TravelPlan.StartDate), "Gidiş", 90, "dd.MM.yyyy");
        Ui.Col(_view, nameof(TravelPlan.EndDate), "Dönüş", 90, "dd.MM.yyyy");
        Ui.AddActionColumn<TravelPlan>(_grid, _view, "Düzenle", Edit);
        Ui.AddActionColumn<TravelPlan>(_grid, _view, "Sil", Delete);
        _view.FocusedRowChanged += (_, _) =>
            _memo.Text = (_view.GetFocusedRow() as TravelPlan)?.PlanText.Replace("\n", Environment.NewLine) ?? "";
        _memo.Properties.ReadOnly = true;
        _memo.Font = new Font("Segoe UI", 10.5f);

        var split = new SplitContainerControl { Dock = DockStyle.Fill };
        split.Panel1.Controls.Add(_grid);
        split.Panel2.Controls.Add(_memo);
        split.SplitterPosition = 740;
        Content.Controls.Add(split);
        Content.Controls.Add(Ui.ExportBar(_grid, "GeziPlanlarim"));
    }

    protected override void LoadData(int userId)
    {
        var plans = AppServices.Plans.GetByUser(userId);
        _grid.DataSource = plans;
        _memo.Text = plans.FirstOrDefault()?.PlanText.Replace("\n", Environment.NewLine) ??
                     "Henüz kayıtlı planın yok. \"Keşfet\" ekranında bir öneri alıp \"Planı Kaydet\"e basabilirsin.";
    }

    private void Edit(TravelPlan p)
    {
        using var f = new PlanEditForm(p);
        if (f.ShowDialog(FindForm()) == DialogResult.OK) LoadData(AppServices.Auth.CurrentUser!.Id);
    }

    private void Delete(TravelPlan p)
    {
        if (XtraMessageBox.Show(FindForm(), $"\"{p.Title}\" planı silinsin mi?", "Sil", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        AppServices.Plans.Delete(AppServices.Auth.CurrentUser!.Id, p.Id);
        LoadData(AppServices.Auth.CurrentUser.Id);
    }
}
