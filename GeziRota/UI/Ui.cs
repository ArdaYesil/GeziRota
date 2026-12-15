using System.Diagnostics;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;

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
        view.RowHeight = 30;
        view.OptionsDetail.EnableMasterViewMode = false;
        return (grid, view);
    }

    public static GridColumn Col(GridView view, string field, string caption, int width = 0, string? format = null)
    {
        var col = view.Columns.AddVisible(field, caption);
        if (width > 0) col.Width = width;
        if (format != null)
        {
            col.DisplayFormat.FormatType = FormatType.Custom;
            col.DisplayFormat.FormatString = format;
        }
        return col;
    }

    public static string Money => "#,##0 ₺";

    /// <summary>Satıra bir "Satın Al" düğmesi ekler; tıklanınca o satırın nesnesi verilir.</summary>
    public static void AddActionColumn<T>(GridControl grid, GridView view, string caption, Action<T> onClick) where T : class
    {
        var repo = new RepositoryItemButtonEdit { TextEditStyle = TextEditStyles.HideTextEditor };
        repo.Buttons.Clear();
        repo.Buttons.Add(new EditorButton(ButtonPredefines.Glyph) { Caption = caption, Kind = ButtonPredefines.Glyph, Width = 90 });
        repo.Buttons[0].Appearance.FontStyleDelta = FontStyle.Bold;
        grid.RepositoryItems.Add(repo);

        var col = view.Columns.AddVisible("_action_" + caption, " ");
        col.UnboundDataType = typeof(string);
        col.ColumnEdit = repo;
        col.ShowButtonMode = DevExpress.XtraGrid.Views.Base.ShowButtonModeEnum.ShowAlways;
        col.OptionsColumn.FixedWidth = true;
        col.Width = 100;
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
            if (pdf)
            {
                view.OptionsPrint.AutoWidth = true;
                grid.ExportToPdf(dlg.FileName);
            }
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
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(8, 6, 8, 0), WrapContents = false };
        var excel = Button("📊  Excel'e Aktar", (_, _) => ExportGrid(grid, grid.FindForm(), baseName, false));
        var pdf = Button("📄  PDF'e Aktar", (_, _) => ExportGrid(grid, grid.FindForm(), baseName, true));
        foreach (var b in extra.Concat([excel, pdf]))
        {
            b.Width = 150;
            bar.Controls.Add(b);
        }
        return bar;
    }

    public static void Info(IWin32Window? owner, string text, string caption = "GeziRota") =>
        XtraMessageBox.Show(owner, text, caption, MessageBoxButtons.OK, MessageBoxIcon.Information);

    public static void Warn(IWin32Window? owner, string text, string caption = "GeziRota") =>
        XtraMessageBox.Show(owner, text, caption, MessageBoxButtons.OK, MessageBoxIcon.Warning);

    public static SimpleButton Button(string text, EventHandler onClick, bool primary = false)
    {
        var b = new SimpleButton { Text = text, Height = 34 };
        b.Click += onClick;
        if (primary)
        {
            b.Appearance.FontStyleDelta = FontStyle.Bold;
            b.Appearance.BackColor = Color.FromArgb(0, 120, 212);
            b.Appearance.ForeColor = Color.White;
            b.Appearance.Options.UseBackColor = true;
            b.Appearance.Options.UseForeColor = true;
        }
        return b;
    }

    public static LabelControl Header(string text)
    {
        var l = new LabelControl
        {
            Text = text, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.Vertical,
            Padding = new Padding(12, 10, 12, 6)
        };
        l.Appearance.FontSizeDelta = 6;
        l.Appearance.FontStyleDelta = FontStyle.Bold;
        return l;
    }
}
