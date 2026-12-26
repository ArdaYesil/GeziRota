using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>
/// Satın almanın koltuk adımı. Sepetteki her sefer için (gidiş, dönüş) yolcu sayısı kadar koltuk seçtirir;
/// hepsi tamamlanınca <see cref="Completed"/> tetiklenir.
/// </summary>
public sealed class SeatPickerView : XtraUserControl
{
    public event EventHandler? Completed;
    public event EventHandler? BackRequested;

    private List<CartItem> _items = [];
    private readonly Dictionary<CartItem, SeatMap> _maps = [];
    private int _index;
    private int _wagon = 1;
    private CartItem Item => _items[_index];
    private SeatMap Map => _maps[Item];

    private readonly FlowLayoutPanel _tabs = Row(48);
    private readonly FlowLayoutPanel _wagons = Row(44);
    private readonly LabelControl _title = Text(13f, FontStyle.Bold, Theme.Text, 36);
    private readonly LabelControl _detail = Text(10f, FontStyle.Regular, Theme.Muted, 26);
    private readonly LabelControl _chosen = Text(11.5f, FontStyle.Bold, Theme.Text, 34);
    private readonly SeatPlanControl _plan = new() { Dock = DockStyle.Fill };
    private readonly SimpleButton _clear;
    private readonly SimpleButton _next;

    public SeatPickerView()
    {
        Theme.Back(this, Theme.Background);
        _tabs.BackColor = Theme.Background;
        _tabs.Padding = Theme.Px(24, 0, 24, 0);
        _plan.SeatClicked += Toggle;

        var body = new PanelControl { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder, Padding = Theme.Px(16, 8, 16, 8) };
        Theme.Back(body, Theme.Surface);
        body.Controls.Add(_plan);
        body.Controls.Add(Legend());
        _chosen.Dock = DockStyle.Bottom;
        _chosen.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
        body.Controls.Add(_chosen);
        body.Controls.Add(_wagons);
        body.Controls.Add(_detail);
        body.Controls.Add(_title);

        _next = Ui.AccentButton("", (_, _) => Next());
        _clear = Ui.Button("Temizle", (_, _) => { Item.Seats.Clear(); Render(); });
        var auto = Ui.Button("✨     Benim yerime seç", (_, _) => { Item.Seats = Map.Suggest(Item.People); if (Item.Seats.Count > 0) _wagon = Map.WagonOf(Item.Seats[0]); Render(); });
        var back = Ui.Button("← Alışverişe geri dön", (_, _) => BackRequested?.Invoke(this, EventArgs.Empty));
        var bar = new PanelControl { Dock = DockStyle.Bottom, BorderStyle = BorderStyles.NoBorder, Height = Theme.Px(64), Padding = Theme.Px(24, 0, 24, 20) };
        Theme.Back(bar, Theme.Background);
        foreach (var (b, width) in new[] { (_clear, 100), (auto, 190), (_next, 250) })
        {
            bar.Controls.Add(new Panel { Dock = DockStyle.Right, Width = Theme.Px(10), BackColor = Theme.Background });
            b.Dock = DockStyle.Right;
            b.Width = Theme.Px(width);
            bar.Controls.Add(b);
        }
        back.Dock = DockStyle.Left;
        back.Width = Theme.Px(190);
        bar.Controls.Add(back);

        Controls.Add(Ui.Card(body, Theme.Px(24, 0, 24, 14)));
        Controls.Add(bar);
        Controls.Add(_tabs);
    }

    private static FlowLayoutPanel Row(int height) =>
        new() { Dock = DockStyle.Top, Height = Theme.Px(height), BackColor = Theme.Surface, WrapContents = false };

    private static LabelControl Text(float size, FontStyle style, Color color, int height)
    {
        var l = new LabelControl { Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = Theme.Px(height), Padding = Theme.Px(4, 0, 0, 0) };
        l.Appearance.Font = Theme.Font(size, style);
        l.Appearance.ForeColor = color;
        l.Appearance.BackColor = Theme.Surface;
        l.Appearance.Options.UseFont = l.Appearance.Options.UseForeColor = l.Appearance.Options.UseBackColor = true;
        return l;
    }

    private static Control Legend()
    {
        var c = new HtmlContentControl { Dock = DockStyle.Bottom, Height = Theme.Px(32), BackColor = Theme.Surface };
        c.HtmlTemplate.Styles = Theme.Css($$"""
            .row { display: flex; flex-direction: row; justify-content: center; align-items: center; }
            .box { width: 16px; height: 16px; border-radius: 4px; margin-left: 24px; margin-right: 8px; }
            .free { background-color: white; border: 1px solid #78B8C2; }
            .mine { background-color: {{Theme.Hex(Theme.Accent)}}; border: 1px solid {{Theme.Hex(Theme.Accent)}}; }
            .full { background-color: #D5DBE1; border: 1px solid #D5DBE1; }
            .t { color: {{Theme.Hex(Theme.Muted)}}; }
            """);
        c.HtmlTemplate.Template = "<div class='row'><div class='box free'></div><div class='t'>Boş</div>" +
            "<div class='box mine'></div><div class='t'>Seçtiğin</div><div class='box full'></div><div class='t'>Dolu</div></div>";
        return c;
    }

    // ---------- Akış

    /// <summary>Yeni bir satın alma için seçimleri sıfırlar.</summary>
    public void Start(List<CartItem> tripItems)
    {
        _items = tripItems;
        _maps.Clear();
        _index = 0;
        foreach (var i in _items) i.Seats = [];
    }

    /// <summary>Dolu koltukları yeniden okur; bu arada satılan bir koltuk seçiliyse seçimden düşer.</summary>
    public void Reload()
    {
        foreach (var i in _items)
        {
            var map = new SeatMap(i.Trip!.Type, i.Trip.TotalSeats, AppServices.Bookings.TakenSeats(i.Trip.Id));
            i.Seats.RemoveAll(map.IsTaken);
            _maps[i] = map;
        }
        var missing = _items.FindIndex(i => i.Seats.Count < i.People);
        Open(missing < 0 ? _index : missing);
    }

    private void Open(int index)
    {
        _index = index;
        _wagon = Item.Seats.Count > 0 ? Map.WagonOf(Item.Seats[0]) : 1;
        Render();
    }

    private void Toggle(string seat)
    {
        if (!Item.Seats.Remove(seat))
        {
            // Yolcu sayısı kadar koltuk doluysa ilk seçilen bırakılır
            if (Item.Seats.Count == Item.People) Item.Seats.RemoveAt(0);
            Item.Seats.Add(seat);
        }
        Render();
    }

    private void Next()
    {
        var missing = _items.FindIndex(i => i.Seats.Count < i.People);
        if (missing >= 0) Open(missing);
        else Completed?.Invoke(this, EventArgs.Empty);
    }

    // ---------- Görünüm

    private void Render()
    {
        var trip = Item.Trip!;
        _title.Text = $"{trip.Icon}{(trip.Type == "Uçak" ? "     " : " ")}{trip.FromCity} → {trip.ToCity}";
        _detail.Text = $"{trip.Company} {trip.Code} · {trip.DepartTime:dd MMMM dddd, HH:mm} · {Item.People} yolcu · {Map.FreeCount} boş koltuk";

        Fill(_tabs, _items.Count, i => $"{(_items[i].Seats.Count == _items[i].People ? "✔     " : "")}{_items[i].Leg}: {_items[i].Trip!.FromCity} → {_items[i].Trip!.ToCity}", 230, _index, Open);
        Fill(_wagons, Map.WagonCount, i => $"{i + 1}. vagon", 74, _wagon - 1, i => { _wagon = i + 1; Render(); });

        _plan.Display(Map, _wagon, Item.Seats);

        int left = Item.People - Item.Seats.Count;
        _chosen.Text = Item.Seats.Count == 0 ? $"Plandan {Item.People} koltuk seç" :
            "💺 Seçtiğin: " + (Map.WagonCount == 1 ? string.Join(", ", Item.Seats)
                : string.Join(" · ", Item.Seats.GroupBy(Map.WagonOf).OrderBy(g => g.Key).Select(g => $"{g.Key}. vagon {string.Join(", ", g)}")));
        _clear.Enabled = Item.Seats.Count > 0;
        _next.Enabled = left == 0;
        // Seçim bitene kadar düğme gri durur
        _next.Appearance.BackColor = _next.Enabled ? Theme.Accent : Theme.Border;
        _next.Appearance.ForeColor = _next.Enabled ? Color.White : Theme.Text;
        bool more = _items.Any(i => i.Seats.Count < i.People);
        _next.Text = left > 0 ? $"{left} koltuk {(Item.Seats.Count == 0 ? "" : "daha ")}seç"
            : more ? $"{_items.First(i => i.Seats.Count < i.People).Leg} koltuğuna geç  →" : "Ödemeye geç  →";
    }

    /// <summary>Sekme düğmelerini gösterir; tek seçenek varsa satırı gizler.</summary>
    private static void Fill(FlowLayoutPanel row, int count, Func<int, string> text, int width, int selected, Action<int> onClick)
    {
        row.Visible = count > 1;
        if (count <= 1) return;
        row.SuspendLayout();
        // Düğmeler yeniden kullanılır: basılan düğme kendi olayı içinde silinmez, ekran titremez
        while (row.Controls.Count < count)
        {
            int i = row.Controls.Count;
            var b = new SimpleButton { Height = Theme.Px(36), Margin = Theme.Px(0, 4, 4, 4), Cursor = Cursors.Hand };
            b.Click += (_, _) => ((Action<int>)row.Tag!)(i);
            row.Controls.Add(b);
        }
        row.Tag = onClick;
        for (int i = 0; i < row.Controls.Count; i++)
        {
            var b = (SimpleButton)row.Controls[i];
            b.Visible = i < count;
            if (i >= count) continue;
            b.Text = text(i);
            b.Width = Theme.Px(width);
            b.Appearance.BackColor = i == selected ? Theme.Primary : Theme.Surface;
            b.Appearance.ForeColor = i == selected ? Color.White : Theme.Text;
            b.Appearance.FontStyleDelta = i == selected ? FontStyle.Bold : FontStyle.Regular;
            b.Appearance.Options.UseBackColor = b.Appearance.Options.UseForeColor = true;
        }
        row.ResumeLayout();
    }
}
