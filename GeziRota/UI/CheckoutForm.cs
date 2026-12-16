using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>Sepet özeti ve (demo) ödeme onayı. Giriş zorunludur.</summary>
public class CheckoutForm : XtraForm
{
    private readonly List<CartItem> _items;
    private readonly RadioGroup _payment = new() { Dock = DockStyle.Top, Height = 70 };
    private readonly CheckEdit _accept = new() { Dock = DockStyle.Top, Text = "Bilgilerin doğru olduğunu onaylıyorum." };

    public static event EventHandler? Purchased;

    /// <summary>Satın alma akışı: giriş kontrolü → özet → onay → rezervasyon.</summary>
    public static void Buy(IWin32Window? owner, params CartItem[] items)
    {
        if (items.Length == 0) return;
        if (!LoginView.EnsureLoggedIn(owner, "Satın alma işlemi için giriş yapmalısın. Hesabın yoksa \"Kayıt Ol\" sekmesinden hemen oluşturabilirsin. Giriş yapınca satın almaya kaldığın yerden devam edersin.", () => Buy(owner, items)))
            return;
        using var f = new CheckoutForm(items.ToList());
        f.ShowDialog(owner);
    }

    private CheckoutForm(List<CartItem> items)
    {
        _items = items;
        Text = "Satın Al – Ödeme";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ClientSize = new Size(620, 470);
        Padding = new Padding(12);

        var (grid, view) = Ui.CreateGrid();
        grid.DataSource = items;
        Ui.Col(view, nameof(CartItem.Title), "Ürün", 220);
        Ui.Col(view, nameof(CartItem.Detail), "Ayrıntı", 280);
        Ui.Col(view, nameof(CartItem.Total), "Tutar", 90, Ui.Money);
        view.OptionsView.RowAutoHeight = true;
        view.Columns[nameof(CartItem.Detail)].ColumnEdit = new DevExpress.XtraEditors.Repository.RepositoryItemMemoEdit { WordWrap = true };

        var total = new LabelControl
        {
            Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.Vertical, Padding = new Padding(0, 8, 0, 8),
            Text = $"Toplam: {items.Sum(i => i.Total):#,##0} ₺"
        };
        total.Appearance.FontSizeDelta = 5;
        total.Appearance.FontStyleDelta = FontStyle.Bold;

        var user = new LabelControl
        {
            Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.Vertical, Padding = new Padding(0, 0, 0, 6),
            Text = $"Yolcu / misafir: {AppServices.Auth.CurrentUser!.FullName}  ({AppServices.Auth.CurrentUser.Email})"
        };

        _payment.Properties.Items.AddRange([
            new RadioGroupItem("kart", "Kredi / banka kartı (demo – gerçek ödeme alınmaz)"),
            new RadioGroupItem("havale", "Havale / EFT (demo)")
        ]);
        _payment.EditValue = "kart";

        var buttons = new PanelControl { Dock = DockStyle.Bottom, Height = 48, BorderStyle = BorderStyles.NoBorder };
        var ok = Ui.Button("Ödemeyi Onayla", (_, _) => Confirm(), true);
        ok.SetBounds(ClientSize.Width - 24 - 330, 8, 170, 36);
        ok.Anchor = AnchorStyles.Right | AnchorStyles.Top;
        var cancel = Ui.Button("Vazgeç", (_, _) => Close());
        cancel.SetBounds(ClientSize.Width - 24 - 150, 8, 150, 36);
        cancel.Anchor = AnchorStyles.Right | AnchorStyles.Top;
        buttons.Controls.AddRange([ok, cancel]);

        var gridPanel = new PanelControl { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder };
        gridPanel.Controls.Add(grid);

        Controls.Add(gridPanel);
        Controls.Add(_accept);
        Controls.Add(_payment);
        Controls.Add(user);
        Controls.Add(total);
        Controls.Add(buttons);
        Controls.Add(Ui.Header("Sipariş özeti"));
        gridPanel.BringToFront();
    }

    private void Confirm()
    {
        if (!_accept.Checked) { Ui.Warn(this, "Devam etmek için onay kutusunu işaretle."); return; }
        try
        {
            var code = AppServices.Bookings.Create(AppServices.Auth.CurrentUser!.Id, _items);
            Ui.Info(this,
                $"Satın alma tamamlandı! 🎉\n\nRezervasyon kodun: {code}\nToplam: {_items.Sum(i => i.Total):#,##0} ₺\n\n" +
                "Ayrıntıları \"Rezervasyonlarım\" ekranında görebilirsin.", "Satın alındı");
            Purchased?.Invoke(this, EventArgs.Empty);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (InvalidOperationException ex)
        {
            Ui.Warn(this, ex.Message);
        }
    }
}
