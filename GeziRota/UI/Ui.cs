using System.Diagnostics;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;
using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>Ekranlarda tekrar eden DevExpress kurulumları.</summary>
public static class Ui
{
    public static (GridControl grid, GridView view) CreateGrid()
    {
        var grid = new GridControl { Dock = DockStyle.Fill };
        var view = new GridView(grid);
        grid.MainView = view;
        grid.ViewCollection.Add(view);
        view.OptionsBehavior.Editable = false;
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsView.ShowIndicator = false;
        view.OptionsView.EnableAppearanceEvenRow = true;
        view.OptionsSelection.EnableAppearanceFocusedCell = false;
        view.OptionsFind.AlwaysVisible = false;
        view.OptionsDetail.EnableMasterViewMode = false;

        // Ferah, çizgisi az tablo görünümü
        view.RowHeight = Theme.Px(38);
        view.ColumnPanelRowHeight = Theme.Px(36);
        view.OptionsView.ShowVerticalLines = DefaultBoolean.False;
        // Uzun metin tek satırda kalsın, sığmazsa "…" ile kısaltılsın (iki satıra bölünüp kaybolmasın)
        view.Appearance.Row.TextOptions.WordWrap = WordWrap.NoWrap;
        view.Appearance.Row.TextOptions.Trimming = Trimming.EllipsisCharacter;
        view.Appearance.Row.Options.UseTextOptions = true;
        view.Appearance.HeaderPanel.FontStyleDelta = FontStyle.Bold;
        view.Appearance.HeaderPanel.ForeColor = Theme.Muted;
        view.Appearance.HeaderPanel.Options.UseForeColor = true;
        view.Appearance.EvenRow.BackColor = Color.FromArgb(249, 251, 252);
        view.Appearance.EvenRow.Options.UseBackColor = true;
        foreach (var a in new[] { view.Appearance.FocusedRow, view.Appearance.SelectedRow, view.Appearance.HideSelectionRow })
        {
            a.BackColor = Theme.PrimaryLight;
            a.ForeColor = Theme.Text;
            a.Options.UseBackColor = a.Options.UseForeColor = true;
        }
        return (grid, view);
    }

    /// <summary>Tablo boşken ortasında gri bir açıklama gösterir.</summary>
    public static void EmptyText(GridView view, string text) => EmptyText(view, () => text);

    public static void EmptyText(GridView view, Func<string> getText)
    {
        view.CustomDrawEmptyForeground += (_, e) =>
        {
            if (view.RowCount > 0) return;
            var text = getText();
            using var font = Theme.Font(11f);
            using var brush = new SolidBrush(Theme.Muted);
            var r = new Rectangle(e.Bounds.X + Theme.Px(16), e.Bounds.Y + Theme.Px(32), e.Bounds.Width - Theme.Px(32), Theme.Px(64));
            e.Graphics.DrawString(text, font, brush, r, new StringFormat { Alignment = StringAlignment.Center });
            e.Handled = true;
        };
    }

    public static GridColumn Col(GridView view, string field, string caption, int width = 0, string? format = null)
    {
        var col = view.Columns.AddVisible(field, caption);
        if (width > 0) col.Width = Theme.Px(width);   // ekran ölçeğine göre
        if (format != null)
        {
            col.DisplayFormat.FormatType = FormatType.Custom;
            col.DisplayFormat.FormatString = format;
        }
        return col;
    }

    public static string Money => "#,##0 ₺";

    /// <summary>Seferin verisinin nereden geldiğini gösteren sütun: gerçek veri yeşil, örnek veri gri.</summary>
    public static void SourceCol(GridView view)
    {
        var col = Col(view, nameof(Trip.Source), "Kaynak", 115);
        view.RowCellStyle += (_, e) =>
        {
            if (e.Column != col || view.GetRow(e.RowHandle) is not Trip t) return;
            e.Appearance.ForeColor = t.IsReal ? Theme.Success : Theme.Muted;
            if (t.IsReal) e.Appearance.FontStyleDelta = FontStyle.Bold;
        };
    }

    /// <summary>Listelenen otellerin kaynağı: gerçek (OpenStreetMap) ya da örnek.</summary>
    public static string HotelNotice(List<Hotel> hotels) => hotels.Any(h => h.IsReal)
        ? "Otel adları ve konumları gerçektir; fiyatlar ve boş odalar tahminidir. © OpenStreetMap katkıcıları (ODbL)"
        : "Bu şehirde örnek oteller gösteriliyor; adlar, fiyatlar ve boş odalar gerçek değildir.";

    /// <summary>Puan sütunu; gerçek otellerin puanı bilinmediği için listede puanlı otel yoksa gizlenir.</summary>
    public static void RatingCol(GridView view, int width)
    {
        var col = Col(view, nameof(Hotel.Rating), "Puan", width, "0.0");
        var index = col.VisibleIndex;
        view.DataSourceChanged += (_, _) =>
            col.VisibleIndex = view.GridControl.DataSource is List<Hotel> hotels && hotels.All(h => h.Rating <= 0) ? -1 : index;
    }

    /// <summary>Konumu tarayıcıda OpenStreetMap üzerinde açar.</summary>
    public static void OpenMap(double lat, double lon) => OpenWeb(FormattableString.Invariant(
        $"https://www.openstreetmap.org/?mlat={lat}&mlon={lon}#map=17/{lat}/{lon}"));

    /// <summary>Adresi varsayılan tarayıcıda açar (yalnızca https).</summary>
    public static void OpenWeb(string url)
    {
        if (!url.StartsWith("https://")) return;
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
    }

    /// <summary>Uçuş verisinin durumu: gerçek veri alınamadıysa nedeni, anahtar yoksa bilgi notu; sorun yoksa null.</summary>
    public static string? FlightNotice(string? lastNotice) =>
        lastNotice ?? (AppServices.Flights.IsConfigured ? null
            : "ℹ     Uçuş fiyatları örnek veridir." + KeyHint("Ignav"));

    /// <summary>Otobüs verisinin durumu. Güncel liste tarihe özel olmadığı için bu her zaman belirtilir.</summary>
    public static string BusNotice(string? lastNotice, List<Trip> trips) =>
        lastNotice ?? (trips.Any(t => t.IsReal)
            ? "ℹ     Güncel otobüs seferleri (CollectAPI). Seçtiğin günün saat ve fiyatı farklı olabilir."
            : AppServices.Buses.IsConfigured ? "ℹ     Bu güzergâhın güncel seferleri bulunamadı, örnek seferler gösteriliyor."
            : "ℹ     Otobüs seferleri örnek veridir." + KeyHint("CollectAPI"));

    /// <summary>Anahtarı yalnızca admin girebildiği için yol gösterme de yalnızca ona görünür.</summary>
    private static string KeyHint(string service) =>
        AppServices.Admin.IsAdmin ? $" Gerçek veri için API Anahtarları sayfasına {service} anahtarı gir." : "";

    /// <summary>Başlık altına konan ince bilgi şeridi (boşken gizlenir).</summary>
    public static (Control host, Action<string?> set) NoticeBar()
    {
        var host = new PanelControl { Dock = DockStyle.Top, Height = Theme.Px(48), BorderStyle = BorderStyles.NoBorder, Padding = Theme.Px(24, 0, 24, 10) };
        Theme.Back(host, Theme.Background);
        var label = new LabelControl { Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None, Padding = Theme.Px(12, 0, 12, 0) };
        label.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        label.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        label.Appearance.Options.UseBackColor = label.Appearance.Options.UseForeColor = true;
        host.Controls.Add(label);
        return (host, text =>
        {
            host.Visible = text != null;
            if (text == null) return;
            var warn = !text.StartsWith("ℹ");
            label.Text = text;
            label.ToolTip = text;
            label.Appearance.BackColor = warn ? Theme.WarningBack : Theme.PrimaryLight;
            label.Appearance.ForeColor = warn ? Theme.WarningText : Theme.PrimaryDark;
        });
    }

    /// <summary>Satıra bir "Satın Al" düğmesi ekler; tıklanınca o satırın nesnesi verilir.</summary>
    public static void AddActionColumn<T>(GridControl grid, GridView view, string caption, Action<T> onClick, Color? color = null) where T : class
    {
        var repo = new RepositoryItemButtonEdit { TextEditStyle = TextEditStyles.HideTextEditor };
        repo.Buttons.Clear();
        repo.Buttons.Add(new EditorButton(ButtonPredefines.Glyph) { Caption = caption, Kind = ButtonPredefines.Glyph, Width = Theme.Px(100) });
        repo.Buttons[0].Appearance.FontStyleDelta = FontStyle.Bold;
        repo.Buttons[0].Appearance.ForeColor = color ?? Theme.Accent;
        repo.Buttons[0].Appearance.Options.UseForeColor = true;
        grid.RepositoryItems.Add(repo);

        var col = view.Columns.AddVisible("_action_" + caption, " ");
        col.UnboundDataType = typeof(string);
        col.ColumnEdit = repo;
        col.ShowButtonMode = DevExpress.XtraGrid.Views.Base.ShowButtonModeEnum.ShowAlways;
        col.OptionsColumn.FixedWidth = true;
        col.Fixed = FixedStyle.Right;   // tablo yatay kayınca da düğme sağda görünür kalsın
        col.Width = Theme.Px(110);
        col.OptionsColumn.AllowEdit = true;
        col.OptionsColumn.AllowSort = DefaultBoolean.False;
        col.OptionsFilter.AllowFilter = false;

        view.OptionsBehavior.Editable = true;
        foreach (GridColumn c in view.Columns)
            if (c != col) c.OptionsColumn.AllowEdit = false;

        repo.ButtonClick += (_, _) =>
        {
            if (view.GetFocusedRow() is T item) onClick(item);
        };
    }

    /// <summary>PDF raporu: yatay A4, küçük yazı ve başlık; böylece sütunlar kesilmeden sığar.</summary>
    public static void ExportPdf(GridControl grid, GridView view, string path, string title)
    {
        view.OptionsPrint.AutoWidth = true;
        view.OptionsPrint.UsePrintStyles = true;
        var small = new Font(Theme.FontName, 7.5f);
        view.AppearancePrint.Row.Font = small;
        view.AppearancePrint.Row.Options.UseFont = true;
        view.AppearancePrint.HeaderPanel.Font = new Font(Theme.FontName, 7.5f, FontStyle.Bold);
        view.AppearancePrint.HeaderPanel.Options.UseFont = true;
        using var system = new DevExpress.XtraPrinting.PrintingSystem();
        using var link = new DevExpress.XtraPrinting.PrintableComponentLink(system)
        {
            Component = grid, Landscape = true, PaperKind = DevExpress.Drawing.Printing.DXPaperKind.A4,
            Margins = new System.Drawing.Printing.Margins(40, 40, 60, 40)
        };
        link.CreateReportHeaderArea += (_, e) =>
        {
            e.Graph.Font = new Font(Theme.FontName, 13f, FontStyle.Bold);
            e.Graph.DrawString($"BiletRota – {title}", Theme.PrimaryDark, new RectangleF(0, 0, 700, 28), DevExpress.XtraPrinting.BorderSide.None);
            e.Graph.Font = small;
            e.Graph.DrawString($"Oluşturulma: {DateTime.Now:dd.MM.yyyy HH:mm}", Theme.Muted, new RectangleF(0, 28, 700, 22), DevExpress.XtraPrinting.BorderSide.None);
        };
        link.CreateDocument();
        system.ExportToPdf(path);
    }

    /// <summary>Tablodaki görünür satırları Excel (.xlsx) ya da PDF dosyasına aktarır.</summary>
    public static void ExportGrid(GridControl grid, IWin32Window? owner, string baseName, bool pdf)
    {
        if (grid.MainView is not GridView view || view.RowCount == 0) { Warn(owner, "Aktarılacak kayıt yok."); return; }

        using var dlg = new SaveFileDialog
        {
            Filter = pdf ? "PDF dosyası (*.pdf)|*.pdf" : "Excel dosyası (*.xlsx)|*.xlsx",
            FileName = $"{baseName}_{DateTime.Now:yyyy-MM-dd}",
            Title = pdf ? "PDF olarak kaydet" : "Excel olarak kaydet"
        };
        if (dlg.ShowDialog(owner) != DialogResult.OK) return;

        // Satır düğmeleri (İptal Et, Sil...) dosyada boş sütun olarak çıkmasın
        var actions = view.Columns.Where(c => c.FieldName.StartsWith("_action_") && c.Visible).ToList();
        actions.ForEach(c => c.Visible = false);
        try
        {
            if (pdf) ExportPdf(grid, view, dlg.FileName, baseName);
            else grid.ExportToXlsx(dlg.FileName);

            if (XtraMessageBox.Show(owner, $"Dosya kaydedildi:\n{dlg.FileName}\n\nŞimdi açılsın mı?", "Dışa Aktar",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                Process.Start(new ProcessStartInfo(dlg.FileName) { UseShellExecute = true });
        }
        catch (IOException ex) { Warn(owner, "Dosya yazılamadı (başka bir programda açık olabilir): " + ex.Message); }
        catch (Exception ex) { Warn(owner, "Dışa aktarılamadı: " + ex.Message); }
        finally { actions.ForEach(c => c.Visible = true); }
    }

    /// <summary>Tablonun üstüne "Excel'e Aktar" ve "PDF'e Aktar" düğmeleri olan bir şerit.</summary>
    public static Control ExportBar(GridControl grid, string baseName, params SimpleButton[] extra)
    {
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = Theme.Px(50), Padding = Theme.Px(0, 4, 0, 6), WrapContents = false, BackColor = Theme.Background };
        var excel = Button("📊  Excel'e Aktar", (_, _) => ExportGrid(grid, grid.FindForm(), baseName, false));
        var pdf = Button("📄  PDF'e Aktar", (_, _) => ExportGrid(grid, grid.FindForm(), baseName, true));
        foreach (var b in extra.Concat([excel, pdf]))
        {
            b.Width = Theme.Px(150);
            bar.Controls.Add(b);
        }
        return bar;
    }

    public static void Info(IWin32Window? owner, string text, string caption = "BiletRota") =>
        XtraMessageBox.Show(owner, text, caption, MessageBoxButtons.OK, MessageBoxIcon.Information);

    public static void Warn(IWin32Window? owner, string text, string caption = "BiletRota") =>
        XtraMessageBox.Show(owner, text, caption, MessageBoxButtons.OK, MessageBoxIcon.Warning);

    /// <summary>Düğme oluşturur. primary: turkuaz ana düğme; diğerleri temanın sade düğmesi.</summary>
    public static SimpleButton Button(string text, EventHandler onClick, bool primary = false)
    {
        var b = new SimpleButton { Text = text, Height = Theme.Px(36), Cursor = Cursors.Hand };
        b.Click += onClick;
        if (primary) Fill(b, Theme.Primary);
        return b;
    }

    /// <summary>Satın al / rezerve et gibi asıl eylem düğmesi (mercan rengi).</summary>
    public static SimpleButton AccentButton(string text, EventHandler onClick)
    {
        var b = Button(text, onClick);
        Fill(b, Theme.Accent);
        return b;
    }

    private static void Fill(SimpleButton b, Color color)
    {
        b.Appearance.FontStyleDelta = FontStyle.Bold;
        b.Appearance.BackColor = color;
        b.Appearance.ForeColor = Color.White;
        b.Appearance.Options.UseBackColor = true;
        b.Appearance.Options.UseForeColor = true;
        b.AppearanceHovered.BackColor = ControlPaint.Dark(color, 0.05f);
        b.AppearanceHovered.ForeColor = Color.White;
        b.AppearanceHovered.Options.UseBackColor = b.AppearanceHovered.Options.UseForeColor = true;
    }

    /// <summary>Ekranın üstündeki büyük başlık ve isteğe bağlı gri alt yazı.</summary>
    public static Control Header(string text, string? subtitle = null)
    {
        var panel = new PanelControl
        {
            Dock = DockStyle.Top, BorderStyle = BorderStyles.NoBorder,
            Height = Theme.Px(subtitle == null ? 58 : 78), Padding = Theme.Px(24, 14, 24, 6)
        };
        Theme.Back(panel, Theme.Background);

        if (subtitle != null)
        {
            var sub = new LabelControl { Text = subtitle, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = Theme.Px(22) };
            sub.Appearance.ForeColor = Theme.Muted;
            sub.Appearance.Options.UseForeColor = true;
            panel.Controls.Add(sub);
        }
        var title = new LabelControl { Text = text, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = Theme.Px(34) };
        title.Appearance.Font = Theme.Font(17f, FontStyle.Bold);
        title.Appearance.ForeColor = Theme.Text;
        title.Appearance.Options.UseFont = title.Appearance.Options.UseForeColor = true;
        panel.Controls.Add(title);
        return panel;
    }

    /// <summary>İçeriği beyaz, ince çerçeveli bir kart içine alır (dışında gri boşluk kalır).</summary>
    public static Control Card(Control content, Padding? outer = null, Padding? inner = null)
    {
        var outerPanel = new PanelControl { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder, Padding = outer ?? Theme.Px(24, 0, 24, 20) };
        Theme.Back(outerPanel, Theme.Background);
        var card = new PanelControl { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder, Padding = inner ?? new Padding(1) };
        Theme.Back(card, Theme.Surface);
        card.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Border);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };
        content.Dock = DockStyle.Fill;
        card.Controls.Add(content);
        outerPanel.Controls.Add(card);
        return outerPanel;
    }
}
