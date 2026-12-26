using System.Drawing.Drawing2D;
using GeziRota.Models;

namespace GeziRota.UI;

/// <summary>
/// Koltuk planını çizer: aracın önü soldadır, sıralar soldan sağa gider. Fareyle ya da
/// ok tuşları + boşluk ile koltuk seçilir. Kuralları bilmez; seçimi SeatPickerView yönetir.
/// </summary>
public sealed class SeatPlanControl : Control
{
    private static readonly Color FreeBack = Color.White, FreeBorder = Color.FromArgb(120, 184, 194);
    private static readonly Color TakenBack = Color.FromArgb(213, 219, 225), TakenText = Color.FromArgb(120, 130, 140);

    private SeatMap? _map;
    private int _wagon = 1;
    private ICollection<string> _selected = [];
    private (int Row, int Col)? _hover;
    private (int Row, int Col) _cursor = (1, 0);
    private readonly ToolTip _tip = new();

    /// <summary>Boş ya da seçili bir koltuğa basıldı.</summary>
    public event Action<string>? SeatClicked;

    public SeatPlanControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        BackColor = Theme.Surface;
        AccessibleName = "Koltuk planı";
    }

    public void Display(SeatMap map, int wagon, ICollection<string> selected)
    {
        if (_map != map || _wagon != wagon) { _cursor = ((wagon - 1) * map.RowsPerWagon + 1, 0); _hover = null; }
        (_map, _wagon, _selected) = (map, wagon, selected);
        Invalidate();
    }

    private int FirstRow => (_wagon - 1) * _map!.RowsPerWagon + 1;
    private int RowCount => Math.Min(_map!.RowsPerWagon, _map.Rows - FirstRow + 1);

    // ---------- Ölçüler: koltuk boyu alana göre hesaplanır, plan ortalanır

    private const float Aisle = 0.8f;

    private (float W, float H, float Left, float Top) Measure()
    {
        float front = Theme.Px(80), ends = front + Theme.Px(20);
        float w = Math.Min((Width - ends - Theme.Px(8)) / RowCount, Theme.Px(58));
        float maxH = (Height - Theme.Px(40)) / (_map!.PerRow + Aisle);
        w = Math.Max(10, Math.Min(w, maxH));
        float h = Math.Max(10, Math.Min(maxH, Compact(w) ? w * 1.35f : w));   // çok sıralı uçakta koltuklar biraz uzar
        return (w, h, (Width - w * RowCount - ends) / 2 + front, (Height - h * (_map.PerRow + Aisle)) / 2);
    }

    /// <summary>Koltuk darsa içine yalnızca harf, koridora sıra numarası yazılır.</summary>
    private static bool Compact(float width) => width < Theme.Px(36);

    private RectangleF SeatRect(int row, int col)
    {
        var (w, h, left, top) = Measure();
        // A harfi altta: araca önden arkaya bakıldığında sol taraf
        int fromTop = _map!.PerRow - 1 - col;
        float y = top + fromTop * h + (col < _map.AisleAfter ? h * Aisle : 0);
        var r = new RectangleF(left + (row - FirstRow) * w, y, w, h);
        r.Inflate(-w * 0.07f, -w * 0.07f);
        return r;
    }

    private (int Row, int Col)? Hit(Point p)
    {
        if (_map == null) return null;
        for (int row = FirstRow; row < FirstRow + RowCount; row++)
            for (int col = 0; col < _map.PerRow; col++)
                if (_map.Exists(row, col) && SeatRect(row, col).Contains(p)) return (row, col);
        return null;
    }

    // ---------- Çizim

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (_map == null || Width < 50 || Height < 50) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var (w, h, left, top) = Measure();
        float planHeight = h * (_map.PerRow + Aisle);

        // Gövde
        var body = new RectangleF(left - Theme.Px(80), top - Theme.Px(14), w * RowCount + Theme.Px(100), planHeight + Theme.Px(28));
        float nose = _map.TripType == "Uçak" ? body.Height : Theme.Px(_map.TripType == "Tren" ? 20 : 44);
        using (var path = Body(body, nose, Theme.Px(20)))
        using (var fill = new SolidBrush(Color.FromArgb(247, 249, 250)))
        using (var pen = new Pen(Color.FromArgb(200, 210, 218), Theme.Px(2)))
        {
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }
        using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
        using var small = Theme.Font(8.5f, FontStyle.Bold);
        using var muted = new SolidBrush(Theme.Muted);
        g.DrawString("ÖN", small, muted, new RectangleF(body.X + Theme.Px(8), body.Y, Theme.Px(56), body.Height), center);

        bool compact = Compact(w);
        float size = Math.Clamp(w * (compact ? 0.42f : 0.3f) * 72f / Theme.Dpi, 6f, 10.5f * Theme.Zoom);
        using var font = new Font(Theme.FontName, size, FontStyle.Bold);
        if (compact)
            for (int row = FirstRow; row < FirstRow + RowCount; row++)
                g.DrawString(row.ToString(), font, muted, new RectangleF(left + (row - FirstRow) * w - w / 2,
                    top + (_map.PerRow - _map.AisleAfter) * h, w * 2, h * Aisle), center);
        for (int row = FirstRow; row < FirstRow + RowCount; row++)
            for (int col = 0; col < _map.PerRow; col++)
                if (_map.Exists(row, col)) DrawSeat(g, row, col, font, center, compact);
    }

    private void DrawSeat(Graphics g, int row, int col, Font font, StringFormat center, bool compact)
    {
        var name = SeatMap.Name(row, col);
        var r = SeatRect(row, col);
        bool selected = _selected.Contains(name), taken = !selected && _map!.IsTaken(name), hover = _hover == (row, col) && !taken;
        var back = selected ? Theme.Accent : taken ? TakenBack : hover ? Theme.PrimaryLight : FreeBack;
        var border = selected ? Theme.Accent : taken ? TakenBack : hover ? Theme.Primary : FreeBorder;
        using var path = Rounded(r, r.Width * 0.22f);
        using var fill = new SolidBrush(back);
        using var pen = new Pen(border, Math.Max(1f, r.Width * 0.04f));
        using var text = new SolidBrush(selected ? Color.White : taken ? TakenText : Theme.PrimaryDark);
        g.FillPath(fill, path);
        g.DrawPath(pen, path);
        g.DrawString(compact ? name[^1..] : name, font, text, r, center);
        if (Focused && ShowFocusCues && _cursor == (row, col))
        {
            var f = r; f.Inflate(2, 2);
            using var focus = new Pen(Theme.Text, 2) { DashStyle = DashStyle.Dot };
            using var fp = Rounded(f, f.Width * 0.22f);
            g.DrawPath(focus, fp);
        }
    }

    private static GraphicsPath Rounded(RectangleF r, float radius) => Body(r, radius * 2, radius);

    /// <summary>Köşeleri yuvarlak gövde; sol (ön) taraf ayrı çapla yuvarlanır.</summary>
    private static GraphicsPath Body(RectangleF r, float frontDiameter, float radius)
    {
        float f = Math.Min(frontDiameter, r.Height), d = Math.Min(radius * 2, r.Height);
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, f, f, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - f, f, f, 90, 90);
        p.CloseFigure();
        return p;
    }

    // ---------- Fare ve klavye

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var hit = Hit(e.Location);
        if (hit == _hover) return;
        _hover = hit;
        var name = hit is { } h ? SeatMap.Name(h.Row, h.Col) : null;
        bool taken = name != null && !_selected.Contains(name) && _map!.IsTaken(name);
        Cursor = name != null && !taken ? Cursors.Hand : Cursors.Default;
        _tip.SetToolTip(this, name == null ? null : $"{name} · {(taken ? "Dolu" : _selected.Contains(name) ? "Seçtin" : "Boş")}{Place(hit!.Value.Col)}");
        Invalidate();
    }

    private string Place(int col) =>
        col == 0 || col == _map!.PerRow - 1 ? " · Cam kenarı" : col == _map.AisleAfter - 1 || col == _map.AisleAfter ? " · Koridor" : " · Orta";

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = null; Invalidate(); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button != MouseButtons.Left || Hit(e.Location) is not { } h) return;
        _cursor = h;
        Press(h);
    }

    private void Press((int Row, int Col) seat)
    {
        var name = SeatMap.Name(seat.Row, seat.Col);
        if (_map!.Exists(seat.Row, seat.Col) && (_selected.Contains(name) || !_map.IsTaken(name))) SeatClicked?.Invoke(name);
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_map == null) return;
        if (e.KeyCode is Keys.Space or Keys.Enter) { Press(_cursor); e.Handled = true; return; }
        var next = e.KeyCode switch
        {
            Keys.Left => (_cursor.Row - 1, _cursor.Col), Keys.Right => (_cursor.Row + 1, _cursor.Col),
            Keys.Up => (_cursor.Row, _cursor.Col + 1), Keys.Down => (_cursor.Row, _cursor.Col - 1), _ => _cursor
        };
        if (next.Item1 >= FirstRow && next.Item1 < FirstRow + RowCount && _map.Exists(next.Item1, next.Item2)) _cursor = next;
        Invalidate();
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tip.Dispose();
        base.Dispose(disposing);
    }
}
