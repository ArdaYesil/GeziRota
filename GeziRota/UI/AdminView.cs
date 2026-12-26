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
/// Admin paneli: seferleri yönetme (fiyat güncelleme, iptal), tüm rezervasyonlar ve kullanıcı yetkileri.
/// Menüde yalnızca admin yetkisi olanlara görünür; ayrıca her işlem AdminService'te yetki kontrolünden geçer.
/// </summary>
public class AdminView : AccountViewBase
{
    private readonly HtmlContentControl _stats = new() { Dock = DockStyle.Top };
    private readonly XtraTabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly LabelControl _denied = new() { Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None };

    // Seferler sekmesi
    private readonly LookUpEdit _from = CityFilter();
    private readonly LookUpEdit _to = CityFilter();
    private readonly DateEdit _day = new() { Width = Theme.Px(130) };
    private readonly ComboBoxEdit _type = new() { Width = Theme.Px(105) };
    private readonly GridControl _tripGrid;
    private readonly GridView _tripView;

    private readonly GridControl _bookingGrid;
    private readonly GridView _bookingView;
    private readonly GridControl _userGrid;
    private readonly GridView _userView;
    private readonly LabelControl _userInfo = new() { AllowHtmlString = true, AutoSizeMode = LabelAutoSizeMode.Vertical };
    private readonly TextEdit _tempPassword = new();
    private readonly FormFeedback _userFeedback = new();
    private readonly SimpleButton _resetButton;

    public AdminView() : base("🛡 Admin Paneli", "Seferleri, rezervasyonları ve kullanıcı yetkilerini yönet. Bu sayfayı yalnızca adminler görür.")
    {
        _stats.Height = Theme.Px(112);
        _stats.BackColor = Theme.Background;
        _stats.HtmlTemplate.Styles = Theme.Css(Css);

        _denied.Text = "🔒 Bu sayfa için admin yetkisi gerekir.";
        _denied.Appearance.Font = Theme.Font(12f, FontStyle.Bold);
        _denied.Appearance.Options.UseFont = true;
        _denied.Visible = false;

        // ---- Seferler
        _day.Properties.NullValuePrompt = "Tüm günler";
        _day.Properties.ShowClear = true;
        _day.EditValue = null;
        _type.Properties.Items.AddRange(new[] { "Tümü", "Uçak", "Otobüs", "Tren" });
        _type.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        _type.SelectedIndex = 0;
        var search = Ui.Button("🔍  Seferleri Getir", (_, _) => LoadTrips(), true);
        search.Width = Theme.Px(170);
        var clear = Ui.Button("Temizle", (_, _) => { _from.EditValue = _to.EditValue = _day.EditValue = null; _type.SelectedIndex = 0; LoadTrips(); });
        clear.Width = Theme.Px(100);
        var bar = TicketSearchView.SearchBar(("Nereden", _from), ("Nereye", _to), ("Tarih", _day), ("Tür", _type), ("", search), ("", clear));
        bar.Padding = Theme.Px(0, 10, 0, 10);

        (_tripGrid, _tripView) = Ui.CreateGrid();
        Ui.Col(_tripView, nameof(Trip.Status), "Durum", 70);
        Ui.Col(_tripView, nameof(Trip.Type), "Tür", 70);
        Ui.Col(_tripView, nameof(Trip.Company), "Firma", 140).AppearanceCell.FontStyleDelta = FontStyle.Bold;
        Ui.Col(_tripView, nameof(Trip.Code), "Sefer", 80);
        Ui.Col(_tripView, nameof(Trip.FromCity), "Nereden", 100);
        Ui.Col(_tripView, nameof(Trip.ToCity), "Nereye", 100);
        Ui.Col(_tripView, nameof(Trip.DepartTime), "Kalkış", 130, "dd.MM.yyyy HH:mm");
        Ui.Col(_tripView, nameof(Trip.Price), "Kişi başı", 90, Ui.Money).AppearanceCell.FontStyleDelta = FontStyle.Bold;
        Ui.Col(_tripView, nameof(Trip.Occupancy), "Dolu / Koltuk", 95);
        Ui.SourceCol(_tripView);
        Ui.AddActionColumn<Trip>(_tripGrid, _tripView, "Fiyat", EditPrice, Theme.Primary);
        Ui.AddActionColumn<Trip>(_tripGrid, _tripView, "İptal Et", CancelTrip, Theme.Danger);
        _tripView.OptionsView.ColumnAutoWidth = false;   // sütunlar sıkışmasın, gerekirse yatay kaydırılsın
        Ui.EmptyText(_tripView, "Seçilen filtrelere uyan sefer yok.\nNereden, nereye ve tarih seçip \"Seferleri Getir\"e basarsan o günün seferleri hazırlanır.");
        StyleCancelledRows(_tripView, r => (r as Trip)?.IsCancelled == true, nameof(Trip.Status));

        var tripsPage = new XtraTabPage { Text = "🚌 Seferler" };
        var tripsHost = Host();
        tripsHost.Controls.Add(Ui.Card(_tripGrid, Padding.Empty));
        tripsHost.Controls.Add(Ui.ExportBar(_tripGrid, "Seferler"));
        tripsHost.Controls.Add(bar);
        tripsPage.Controls.Add(tripsHost);

        // ---- Rezervasyonlar
        (_bookingGrid, _bookingView) = Ui.CreateGrid();
        Ui.Col(_bookingView, nameof(Booking.Pnr), "PNR", 75).AppearanceCell.FontStyleDelta = FontStyle.Bold;
        Ui.Col(_bookingView, nameof(Booking.UserName), "Kullanıcı", 130);
        Ui.Col(_bookingView, nameof(Booking.UserEmail), "E-posta", 170);
        Ui.Col(_bookingView, nameof(Booking.Kind), "Tür", 55);
        Ui.Col(_bookingView, nameof(Booking.Title), "Rezervasyon", 210);
        Ui.Col(_bookingView, nameof(Booking.Detail), "Ayrıntı", 210);
        Ui.Col(_bookingView, nameof(Booking.StartDate), "Başlangıç", 120, "dd.MM.yyyy HH:mm");
        Ui.Col(_bookingView, nameof(Booking.People), "Kişi", 45);
        Ui.Col(_bookingView, nameof(Booking.TotalPrice), "Tutar", 90, Ui.Money);
        Ui.Col(_bookingView, nameof(Booking.Status), "Durum", 65);
        Ui.AddActionColumn<Booking>(_bookingGrid, _bookingView, "İptal Et", CancelBooking, Theme.Danger);
        _bookingView.OptionsView.ColumnAutoWidth = false;
        Ui.EmptyText(_bookingView, "Henüz hiç rezervasyon yok.");
        StyleCancelledRows(_bookingView, r => (r as Booking)?.IsCancelled == true, nameof(Booking.Status));

        var bookingsPage = new XtraTabPage { Text = "🧳 Rezervasyonlar" };
        var bookingsHost = Host();
        bookingsHost.Controls.Add(Ui.Card(_bookingGrid, Padding.Empty));
        bookingsHost.Controls.Add(Ui.ExportBar(_bookingGrid, "TumRezervasyonlar"));
        bookingsPage.Controls.Add(bookingsHost);

        // ---- Kullanıcılar
        (_userGrid, _userView) = Ui.CreateGrid();
        Ui.Col(_userView, nameof(User.FullName), "Ad Soyad", 160).AppearanceCell.FontStyleDelta = FontStyle.Bold;
        Ui.Col(_userView, nameof(User.Email), "E-posta", 220);
        Ui.Col(_userView, nameof(User.Role), "Yetki", 70);
        Ui.Col(_userView, nameof(User.CreatedAt), "Kayıt tarihi", 110, "dd.MM.yyyy");
        Ui.Col(_userView, nameof(User.BookingCount), "Aktif rezervasyon", 110);
        Ui.Col(_userView, nameof(User.TotalSpent), "Harcama", 100, Ui.Money);
        Ui.AddActionColumn<User>(_userGrid, _userView, "Yetki", ToggleAdmin, Theme.Primary);
        _userView.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName == nameof(User.Role) && _userView.GetRow(e.RowHandle) is User { IsAdmin: true })
            {
                e.Appearance.ForeColor = Theme.Accent;
                e.Appearance.FontStyleDelta = FontStyle.Bold;
            }
        };

        _userView.OptionsFind.AlwaysVisible = true;
        _userView.OptionsFind.FindNullPrompt = "Ad ya da e-posta ara";
        _userView.OptionsFind.ShowCloseButton = false;
        _userView.OptionsFind.ShowFindButton = false;   // yazdıkça arar
        _userView.OptionsFind.FindMode = FindMode.Always;
        _userView.FocusedRowObjectChanged += (_, _) => ShowUser();
        _resetButton = Ui.Button("🔑  Geçici Şifre Oluştur", (_, _) => ResetPassword(), true);

        var usersPage = new XtraTabPage { Text = "👥 Kullanıcılar" };
        var usersHost = Host();
        usersHost.Controls.Add(Ui.Card(_userGrid, Padding.Empty));
        usersHost.Controls.Add(UserCard());
        usersPage.Controls.Add(usersHost);

        _tabs.TabPages.AddRange([tripsPage, bookingsPage, usersPage]);
        Content.Controls.Add(_tabs);
        Content.Controls.Add(_denied);
        Content.Controls.Add(_stats);
    }

    /// <summary>Kullanıcılar sekmesinin sağındaki kart: seçilen kullanıcının bilgileri ve şifre sıfırlama.</summary>
    private Control UserCard()
    {
        _tempPassword.Properties.ReadOnly = true;
        _tempPassword.Properties.NullValuePrompt = "Oluşturulunca burada görünür";

        var lc = new LayoutControl { Dock = DockStyle.Fill };
        lc.Root.GroupBordersVisible = false;
        lc.Root.AddItem("", _userInfo).TextVisible = false;
        lc.Root.AddItem("Geçici şifre", _tempPassword).TextLocation = DevExpress.Utils.Locations.Top;
        _userFeedback.Attach(lc);
        var item = lc.Root.AddItem("", _resetButton);
        item.TextVisible = false;
        item.SizeConstraintsType = SizeConstraintsType.Custom;
        item.MinSize = Theme.Scaled(100, 40);
        item.MaxSize = Theme.Scaled(0, 40);
        lc.Root.AddItem(new EmptySpaceItem());

        var card = Ui.Card(lc, Theme.Px(12, 0, 0, 0));
        card.Dock = DockStyle.Right;
        card.Width = Theme.Px(340);
        return card;
    }

    private static LookUpEdit CityFilter()
    {
        var l = TicketSearchView.CityLookUp();
        l.Properties.NullText = "Tümü";
        l.Properties.AllowNullInput = DevExpress.Utils.DefaultBoolean.True;   // boş = tüm şehirler ("Filtreyi Temizle")
        l.EditValue = null;
        return l;
    }

    private static PanelControl Host()
    {
        var p = new PanelControl { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder, Padding = Theme.Px(12, 4, 12, 12) };
        Theme.Back(p, Theme.Background);
        return p;
    }

    /// <summary>İptal edilmiş satırlar gri, durum hücresi kırmızı / yeşil.</summary>
    private static void StyleCancelledRows(GridView view, Func<object?, bool> isCancelled, string statusField)
    {
        view.RowStyle += (_, e) =>
        {
            if (e.RowHandle >= 0 && isCancelled(view.GetRow(e.RowHandle))) e.Appearance.ForeColor = Theme.Muted;
        };
        view.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName != statusField || e.RowHandle < 0) return;
            e.Appearance.ForeColor = isCancelled(view.GetRow(e.RowHandle)) ? Theme.Danger : Theme.Success;
            e.Appearance.FontStyleDelta = FontStyle.Bold;
        };
    }

    // ---------- Veri

    protected override void LoadData(int userId)
    {
        var admin = AppServices.Admin.IsAdmin;
        _denied.Visible = !admin;
        _tabs.Visible = _stats.Visible = admin;
        if (!admin) return;
        LoadTrips();
        LoadBookings();
        LoadUsers();
        LoadStats();
    }

    private void Run(Action action)
    {
        try { action(); }
        catch (UnauthorizedAccessException ex) { Ui.Warn(FindForm(), ex.Message); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { Ui.Warn(FindForm(), ex.Message); }
    }

    private void LoadStats() => Run(() =>
    {
        var s = AppServices.Admin.GetStats();
        string Stat(string v, string l, string cls = "") => $"<div class='stat {cls}'><div class='num'>{v}</div><div class='lbl'>{l}</div></div>";
        _stats.HtmlTemplate.Template = new StringBuilder("<div class='row'>")
            .Append(Stat(s.Users.ToString(), "Kullanıcı"))
            .Append(Stat(s.ActiveBookings.ToString(), "Aktif rezervasyon"))
            .Append(Stat(s.UpcomingTickets.ToString(), "Yaklaşan bilet"))
            .Append(Stat($"{s.Revenue:#,##0} ₺", "Toplam satış", "money"))
            .Append(Stat(s.CancelledTrips.ToString(), "İptal edilen sefer", "warn"))
            .Append("</div>").ToString();
    });

    private void LoadTrips() => Run(() =>
    {
        int? Id(LookUpEdit l) => l.EditValue is null or DBNull ? null : Convert.ToInt32(l.EditValue);
        DateTime? day = _day.EditValue is DateTime d ? d.Date : null;
        Cursor = Cursors.WaitCursor;
        try { _tripGrid.DataSource = AppServices.Admin.SearchTrips(Id(_from), Id(_to), day, _type.Text); }
        finally { Cursor = Cursors.Default; }
    });

    private void LoadBookings() => Run(() => _bookingGrid.DataSource = AppServices.Admin.GetAllBookings());

    private void LoadUsers() => Run(() =>
    {
        var selected = (_userView.GetFocusedRow() as User)?.Id;
        _userGrid.DataSource = AppServices.Admin.GetUsers();
        // Liste yenilenince seçili kullanıcı değişmesin
        for (var i = 0; selected != null && i < _userView.RowCount; i++)
            if (_userView.GetRow(i) is User u && u.Id == selected) { _userView.FocusedRowHandle = i; break; }
        ShowUser();
    });

    private void ShowUser()
    {
        _tempPassword.Text = "";
        _userFeedback.Clear();
        var u = _userView.GetFocusedRow() as User;
        _resetButton.Enabled = u != null && u.Id != AppServices.Auth.CurrentUser?.Id;
        if (u == null) { _userInfo.Text = "Bilgilerini görmek için bir kullanıcı seç."; return; }

        static string H(string s) => s.Replace("<", "&lt;").Replace(">", "&gt;");
        string Line(string label, string value) => $"<br><br><color={Theme.Hex(Theme.Muted)}>{label}</color><br>{value}";
        _userInfo.Text = $"<size=13><b>{H(u.FullName)}</b></size>" +
            Line("E-posta", H(u.Email)) +
            Line("Yetki", u.Role) +
            Line("Kayıt tarihi", $"{u.CreatedAt:dd.MM.yyyy HH:mm}") +
            Line("Aktif rezervasyon", $"{u.BookingCount} adet · {u.TotalSpent:#,##0} ₺") +
            Line("Şifre", "Gizli. Şifreler okunabilir biçimde saklanmaz; kullanıcı şifresini unutursa geçici şifre oluştur.");
    }

    private void RefreshAll()
    {
        LoadTrips();
        LoadBookings();
        LoadUsers();
        LoadStats();
    }

    // ---------- İşlemler

    private void EditPrice(Trip t)
    {
        if (t.IsCancelled) { Ui.Warn(FindForm(), "İptal edilmiş seferin fiyatı değiştirilemez."); return; }
        var spin = new SpinEdit();
        spin.Properties.MinValue = 1;
        spin.Properties.MaxValue = AdminService.MaxPrice;
        spin.Properties.IsFloatValue = false;
        spin.Properties.Increment = 50;
        spin.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Custom;
        spin.Properties.DisplayFormat.FormatString = Ui.Money;
        var args = new XtraInputBoxArgs
        {
            Owner = FindForm(), Caption = "Fiyat Güncelle", Editor = spin, DefaultResponse = t.Price,
            Prompt = $"{t.Company} {t.Code} · {t.FromCity} → {t.ToCity} · {t.DepartTime:dd.MM.yyyy HH:mm}\n" +
                     $"Şu anki kişi başı fiyat: {t.Price:#,##0} ₺\n\nYeni fiyat (önceden alınmış biletlerin tutarı değişmez):"
        };
        if (XtraInputBox.Show(args) is not { } result) return;
        var price = Convert.ToDecimal(result);
        if (price == t.Price) return;
        Run(() =>
        {
            AppServices.Admin.UpdatePrice(t.Id, price);
            Ui.Info(FindForm(), $"{t.Code} seferinin fiyatı {t.Price:#,##0} ₺ → {price:#,##0} ₺ olarak güncellendi.");
            LoadTrips();
        });
    }

    private void CancelTrip(Trip t)
    {
        if (t.IsCancelled) { Ui.Info(FindForm(), "Bu sefer zaten iptal edilmiş."); return; }
        var msg = $"{t.Company} {t.Code} · {t.FromCity} → {t.ToCity} · {t.DepartTime:dd.MM.yyyy HH:mm} seferi iptal edilsin mi?\n\n" +
                  (t.SoldSeats > 0 ? $"Bu seferde {t.SoldSeats} koltuk satılmış; bu biletlerin hepsi iptal edilir." + (AppServices.Mail.IsConfigured ? " Doğrulanmış yolculara e-postayla haber verilir.\n" : "\n") : "Bu seferde satılmış bilet yok.\n") +
                  "İptal edilen sefer artık aramalarda görünmez. Bu işlem geri alınamaz.";
        if (XtraMessageBox.Show(FindForm(), msg, "Seferi İptal Et", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        Run(() =>
        {
            var tickets = AppServices.Admin.CancelTrip(t.Id);
            RefreshAll();
            NotifyCancelled(t, tickets);
        });
    }

    /// <summary>Yolculara haber verir ve sonucu gösterir. E-posta gönderilemese de iptal geçerlidir.</summary>
    private async void NotifyCancelled(Trip t, List<Booking> tickets)
    {
        var text = $"{t.Code} seferi iptal edildi." + (tickets.Count > 0 ? $" {tickets.Count} bilet de iptal edildi." : "");
        if (tickets.Count > 0)
        {
            Cursor = Cursors.AppStarting;
            try
            {
                var (sent, failed, skipped) = await AppServices.Admin.NotifyCancelledAsync(tickets);
                text += $"\n\n{sent} yolcuya e-postayla haber verildi.";
                if (failed > 0) text += $"\n{failed} yolcuya e-posta gönderilemedi.";
                if (skipped > 0) text += $"\n{skipped} yolcuya e-posta gönderilmedi (" +
                                         (AppServices.Mail.IsConfigured ? "adresi doğrulanmamış ya da örnek hesap)." : "e-posta gönderimi kapalı).");
            }
            catch (UnauthorizedAccessException) { return; }   // bu arada çıkış yapıldı
            finally { if (!IsDisposed) Cursor = Cursors.Default; }
        }
        if (!IsDisposed) Ui.Info(FindForm(), text);
    }

    private void CancelBooking(Booking b)
    {
        if (b.IsCancelled) return;
        if (XtraMessageBox.Show(FindForm(), $"{b.UserName} adlı kullanıcının {b.Pnr} kodlu rezervasyonu iptal edilsin mi?\n{b.Title}",
                "Rezervasyonu İptal Et", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        Run(() =>
        {
            AppServices.Admin.CancelBooking(b.Id);
            RefreshAll();
        });
    }

    private void ResetPassword()
    {
        if (_userView.GetFocusedRow() is not User u) return;
        if (XtraMessageBox.Show(FindForm(), $"{u.FullName} ({u.Email}) için geçici şifre oluşturulsun mu?\nEski şifresi artık çalışmaz.",
                "Şifre Sıfırla", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        Run(() =>
        {
            _tempPassword.Text = AppServices.Admin.ResetPassword(u.Id);
            _userFeedback.Success("Geçici şifre hazır", "Kullanıcıya ilet; girişten sonra Hesabım sayfasından değiştirsin. Başka satıra geçince bir daha gösterilmez.");
        });
    }

    private void ToggleAdmin(User u)
    {
        var give = !u.IsAdmin;
        var msg = give
            ? $"{u.FullName} ({u.Email}) kullanıcısına admin yetkisi verilsin mi?\nAdmin paneline erişebilir, sefer fiyatı değiştirip sefer iptal edebilir."
            : $"{u.FullName} ({u.Email}) kullanıcısının admin yetkisi kaldırılsın mı?";
        if (XtraMessageBox.Show(FindForm(), msg, "Yetki", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        Run(() =>
        {
            AppServices.Admin.SetAdmin(u.Id, give);
            LoadUsers();
        });
    }

    private static string Css => $$"""
        .row { display: flex; flex-direction: row; }
        .stat { flex-grow: 1; flex-basis: 0; min-width: 0; margin-right: 12px; padding: 14px 16px; border-radius: 10px;
                background-color: white; border: 1px solid {{Theme.Hex(Theme.Border)}}; }
        .num { font-size: 17pt; font-weight: bold; white-space: nowrap; color: {{Theme.Hex(Theme.Primary)}}; }
        .money .num { color: {{Theme.Hex(Theme.Success)}}; }
        .warn .num { color: {{Theme.Hex(Theme.Danger)}}; }
        .lbl { margin-top: 2px; color: {{Theme.Hex(Theme.Muted)}}; }
        """;
}
