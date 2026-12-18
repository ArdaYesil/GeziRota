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

    protected AccountViewBase(string title, string subtitle)
    {
        Dock = DockStyle.Fill;
        Theme.Back(this, Theme.Background);
        Theme.Back(_loginPanel, Theme.Background);
        Theme.Back(Content, Theme.Background);
        Content.Padding = Theme.Px(24, 0, 24, 20);

        // Giriş yapılmamışsa: ortada beyaz bir bilgi kartı
        var card = new PanelControl { BorderStyle = BorderStyles.NoBorder, Size = new Size(Theme.Px(440), Theme.Px(190)) };
        Theme.Back(card, Theme.Surface);
        card.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Border);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };
        var icon = new LabelControl { Text = "🔒", AutoSizeMode = LabelAutoSizeMode.None, Bounds = new Rectangle(Theme.Px(28), Theme.Px(22), Theme.Px(380), Theme.Px(40)) };
        icon.Appearance.Font = new Font(Theme.FontName, 20f);
        icon.Appearance.Options.UseFont = true;
        var msg = new LabelControl
        {
            Text = "Bu ekranı görmek için giriş yapmalısın.", AutoSizeMode = LabelAutoSizeMode.None,
            Bounds = new Rectangle(Theme.Px(28), Theme.Px(68), Theme.Px(390), Theme.Px(28))
        };
        msg.Appearance.Font = new Font(Theme.FontName, 12f, FontStyle.Bold);
        msg.Appearance.ForeColor = Theme.Text;
        msg.Appearance.Options.UseFont = msg.Appearance.Options.UseForeColor = true;
        var btn = Ui.Button("Giriş Yap / Kayıt Ol", (_, _) => LoginView.EnsureLoggedIn(FindForm(), "Rezervasyonlarını ve gezi planlarını görmek için giriş yap."), true);
        btn.Bounds = new Rectangle(Theme.Px(28), Theme.Px(116), Theme.Px(220), Theme.Px(40));
        card.Controls.AddRange([icon, msg, btn]);
        card.Location = new Point(Theme.Px(24), 0);
        _loginPanel.Controls.Add(card);

        Controls.Add(Content);
        Controls.Add(_loginPanel);
        Controls.Add(Ui.Header(title, subtitle));

        AppServices.Auth.SessionChanged += OnSession;
        CheckoutView.Purchased += OnSession;
        Disposed += (_, _) => { AppServices.Auth.SessionChanged -= OnSession; CheckoutView.Purchased -= OnSession; };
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

    public BookingsView() : base("🧳 Rezervasyonlarım", "Aldığın biletler ve otel rezervasyonların. Gelecek tarihli olanları iptal edebilirsin.")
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
        Ui.AddActionColumn<Booking>(_grid, _view, "İptal Et", Cancel, Theme.Danger);
        _view.RowStyle += (_, e) =>
        {
            if (e.RowHandle >= 0 && _view.GetRow(e.RowHandle) is Booking b && b.Status == "İptal")
                e.Appearance.ForeColor = Theme.Muted;
        };
        // Durum sütunu: etkin rezervasyon yeşil, iptal edilen kırmızı
        _view.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName != nameof(Booking.Status) || _view.GetRow(e.RowHandle) is not Booking b) return;
            e.Appearance.ForeColor = b.Status == "İptal" ? Theme.Danger : Theme.Success;
            e.Appearance.FontStyleDelta = FontStyle.Bold;
        };
        Ui.EmptyText(_view, "Henüz rezervasyonun yok. \"Keşfet\" ya da \"Bilet Ara\" ekranından bilet alabilirsin.");
        Content.Controls.Add(Ui.Card(_grid, Padding.Empty));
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

    public PlansView() : base("🗺 Gezi Planlarım", "Kaydettiğin gezi planları. Bir plana tıkla, günlük programı sağda görünsün.")
    {
        (_grid, _view) = Ui.CreateGrid();
        Ui.Col(_view, nameof(TravelPlan.CityName), "Yer", 100).AppearanceCell.FontStyleDelta = FontStyle.Bold;
        Ui.Col(_view, nameof(TravelPlan.Title), "Plan", 260);
        Ui.Col(_view, nameof(TravelPlan.StartDate), "Gidiş", 90, "dd.MM.yyyy");
        Ui.Col(_view, nameof(TravelPlan.EndDate), "Dönüş", 90, "dd.MM.yyyy");
        Ui.AddActionColumn<TravelPlan>(_grid, _view, "Düzenle", Edit, Theme.Primary);
        Ui.AddActionColumn<TravelPlan>(_grid, _view, "Sil", Delete, Theme.Danger);
        Ui.EmptyText(_view, "Henüz kayıtlı planın yok.\n\"Keşfet\" ekranında bir öneri alıp \"Planı Kaydet\"e basabilirsin.");
        _view.FocusedRowChanged += (_, _) =>
            _memo.Text = (_view.GetFocusedRow() as TravelPlan)?.PlanText.Replace("\n", Environment.NewLine) ?? "";
        _memo.Properties.ReadOnly = true;
        _memo.Properties.BorderStyle = BorderStyles.NoBorder;
        _memo.Properties.AppearanceReadOnly.BackColor = Theme.Surface;
        _memo.Font = new Font(Theme.FontName, 10.5f);

        // Solda plan listesi, sağda seçilen planın günlük programı (iki ayrı kart)
        var memoCard = Ui.Card(_memo, Theme.Px(16, 0, 0, 0), Theme.Px(12, 10, 8, 8));
        memoCard.Dock = DockStyle.Right;
        memoCard.Width = Theme.Px(400);
        Content.Controls.Add(Ui.Card(_grid, Padding.Empty));
        Content.Controls.Add(memoCard);
        Content.Controls.Add(Ui.ExportBar(_grid, "GeziPlanlarim"));
    }

    protected override void LoadData(int userId)
    {
        var plans = AppServices.Plans.GetByUser(userId);
        _grid.DataSource = plans;
        _memo.Text = plans.FirstOrDefault()?.PlanText.Replace("\n", Environment.NewLine) ??
                     "";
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
