using System.Text;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraLayout;
using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>
/// Ödeme sayfası (ana pencerenin içinde). Solda sipariş özeti, sağda kart bilgileri.
/// Adımlar: 1 Sepet → 2 Ödeme → 3 Onay. Ödeme demo'dur: kart doğrulanır ama gerçek ödeme alınmaz,
/// kart bilgisi hiçbir yere kaydedilmez.
/// </summary>
public class CheckoutView : XtraUserControl
{
    /// <summary>Bir satın alma tamamlanınca (ekranlar koltuk / rezervasyon bilgisini yenilesin diye).</summary>
    public static event EventHandler? Purchased;

    /// <summary>
    /// Satın alma akışını başlatır: giriş yoksa önce giriş sayfası, giriş yapılınca ödeme sayfası açılır.
    /// </summary>
    public static void Buy(IWin32Window? owner, params CartItem[] items)
    {
        if (items.Length == 0) return;
        if (!LoginView.EnsureLoggedIn(owner,
                "Satın alma için giriş yapmalısın. Hesabın yoksa \"Kayıt Ol\" sekmesinden hemen oluşturabilirsin; giriş yapınca ödeme sayfası açılır.",
                () => Buy(owner, items)))
            return;
        var main = owner as MainForm ?? (owner as Control)?.FindForm() as MainForm ?? Application.OpenForms.OfType<MainForm>().FirstOrDefault();
        main?.ShowCheckout(items.ToList());
    }

    private List<CartItem> _items = new();
    private decimal Total => _items.Sum(i => i.Total);
    private bool _byCard = true;

    private readonly HtmlContentControl _steps = new() { Dock = DockStyle.Top };
    private readonly HtmlContentControl _summary = new() { Dock = DockStyle.Fill };
    private readonly HtmlContentControl _cardPreview = new() { Dock = DockStyle.Top };
    private readonly HtmlContentControl _transferInfo = new() { Dock = DockStyle.Top, Visible = false };
    private readonly HtmlContentControl _done = new() { Dock = DockStyle.Fill };

    private readonly TextEdit _holder = new();
    private readonly TextEdit _number = new();
    private readonly TextEdit _expiry = new();
    private readonly TextEdit _cvv = new();
    private readonly ComboBoxEdit _installments = new();
    private readonly CheckEdit _accept = new() { Text = "Satış koşullarını okudum ve onaylıyorum (demo: gerçek ödeme alınmaz)" };
    private readonly SimpleButton _pay;
    private readonly SimpleButton _btnCard;
    private readonly SimpleButton _btnTransfer;
    private readonly FormFeedback _feedback = new();
    private readonly LayoutControl _cardForm = new() { Dock = DockStyle.Fill };
    private readonly PanelControl _formPage = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder };
    private readonly PanelControl _donePage = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder };

    /// <summary>"Geri dön" ve onaydaki düğmeler için (MainForm bağlar).</summary>
    public event Action<string>? NavigateRequested;

    public CheckoutView()
    {
        Dock = DockStyle.Fill;
        Theme.Back(this, Theme.Background);

        _steps.Height = Theme.Px(58);
        _steps.BackColor = Theme.Background;
        _steps.HtmlTemplate.Styles = StepsCss;
        foreach (var h in new[] { _summary, _cardPreview, _transferInfo, _done }) h.BackColor = Theme.Surface;
        _summary.HtmlTemplate.Styles = SummaryCss;
        _cardPreview.HtmlTemplate.Styles = CardCss;
        _cardPreview.Height = Theme.Px(150);
        _transferInfo.HtmlTemplate.Styles = SummaryCss;
        _transferInfo.Height = Theme.Px(210);
        _done.HtmlTemplate.Styles = DoneCss;
        _done.BackColor = Theme.Background;

        // ---- Kart alanları
        _holder.Properties.NullValuePrompt = "Kart üzerindeki ad soyad";
        _holder.Properties.CharacterCasing = CharacterCasing.Upper;
        _number.Properties.NullValuePrompt = "0000 0000 0000 0000";
        _number.Properties.MaxLength = 23;
        _expiry.Properties.Mask.MaskType = DevExpress.XtraEditors.Mask.MaskType.Simple;
        _expiry.Properties.Mask.EditMask = @"00\/00";   // "/" tarih ayırıcısı sayılmasın
        _expiry.Properties.Mask.UseMaskAsDisplayFormat = true;
        _expiry.Properties.NullValuePrompt = "AA/YY";
        _cvv.Properties.UseSystemPasswordChar = true;
        _cvv.Properties.MaxLength = 4;
        _cvv.Properties.NullValuePrompt = "•••";
        _installments.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;

        // Kart numarası yazılırken dörtlü gruplara ayrılır, önizleme güncellenir
        var formatting = false;
        _number.EditValueChanged += (_, _) =>
        {
            if (formatting) return;
            formatting = true;
            var digits = CardValidator.Digits(_number.Text);
            digits = digits[..Math.Min(digits.Length, CardValidator.LengthOf(CardValidator.BrandOf(digits)))];
            var formatted = CardValidator.Format(digits);
            if (formatted != _number.Text) { _number.Text = formatted; _number.SelectionStart = formatted.Length; }
            formatting = false;
            UpdatePreview();
        };
        _holder.EditValueChanged += (_, _) => UpdatePreview();
        _expiry.EditValueChanged += (_, _) => UpdatePreview();
        _cvv.KeyPress += (_, e) => { if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar)) e.Handled = true; };
        _feedback.Watch(_holder, _number, _expiry, _cvv);
        _accept.CheckedChanged += (_, _) => { if (_accept.Checked) _feedback.Clear(); };

        _pay = Ui.AccentButton("🔒  Öde", async (_, _) => await PayAsync());
        _pay.Appearance.Font = new Font(Theme.FontName, 11.5f, FontStyle.Bold);
        _pay.Appearance.Options.UseFont = true;

        _cardForm.Root.GroupBordersVisible = false;
        _feedback.Attach(_cardForm);
        // Satır 1: isim | kart numarası   Satır 2: son kullanma | CVV | taksit
        var holderItem = _cardForm.Root.AddItem("Kart üzerindeki isim", _holder);
        holderItem.TextLocation = DevExpress.Utils.Locations.Top;
        var numberItem = new LayoutControlItem(_cardForm, _number) { Text = "Kart numarası", TextLocation = DevExpress.Utils.Locations.Top };
        numberItem.Move(holderItem, DevExpress.XtraLayout.Utils.InsertType.Right);
        var expItem = _cardForm.Root.AddItem("Son kullanma", _expiry);
        expItem.TextLocation = DevExpress.Utils.Locations.Top;
        var cvvItem = new LayoutControlItem(_cardForm, _cvv) { Text = "CVV", TextLocation = DevExpress.Utils.Locations.Top };
        cvvItem.Move(expItem, DevExpress.XtraLayout.Utils.InsertType.Right);
        var instItem = new LayoutControlItem(_cardForm, _installments) { Text = "Taksit", TextLocation = DevExpress.Utils.Locations.Top };
        instItem.Move(cvvItem, DevExpress.XtraLayout.Utils.InsertType.Right);
        _cardForm.Root.AddItem("", _accept).TextVisible = false;
        var payItem = _cardForm.Root.AddItem("", _pay);
        payItem.TextVisible = false;
        payItem.SizeConstraintsType = SizeConstraintsType.Custom;
        payItem.MinSize = new Size(100, 48);
        payItem.MaxSize = new Size(0, 48);
        var note = new LabelControl { Text = "🔒 Kart bilgilerin kaydedilmez. Bu bir demo ödemedir, karttan para çekilmez.", AutoSizeMode = LabelAutoSizeMode.None, Height = Theme.Px(52), Dock = DockStyle.Bottom, Padding = Theme.Px(12, 6, 12, 6) };
        note.Appearance.ForeColor = Theme.Muted;
        note.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        note.Appearance.Options.UseForeColor = true;
        _cardForm.Root.AddItem(new EmptySpaceItem());

        // ---- Ödeme yöntemi seçimi
        _btnCard = MethodButton("💳  Kredi / Banka Kartı", true);
        _btnTransfer = MethodButton("🏦  Havale / EFT", false);
        var methods = new FlowLayoutPanel { Dock = DockStyle.Top, Height = Theme.Px(50), BackColor = Theme.Surface, WrapContents = false, Padding = Theme.Px(10, 6, 10, 0) };
        methods.Controls.AddRange([_btnCard, _btnTransfer]);

        var payTitle = Title("Ödeme bilgileri");
        var payBody = new PanelControl { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder, Padding = Theme.Px(10, 0, 10, 10) };
        Theme.Back(payBody, Theme.Surface);
        payBody.Controls.Add(_cardForm);
        payBody.Controls.Add(_transferInfo);
        payBody.Controls.Add(_cardPreview);
        payBody.Controls.Add(methods);
        payBody.Controls.Add(payTitle);
        var payCard = Ui.Card(payBody, Theme.Px(12, 0, 24, 20));
        payCard.Dock = DockStyle.Right;
        payCard.Width = Theme.Px(560);

        var sumBody = new PanelControl { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder, Padding = Theme.Px(10, 0, 10, 10) };
        Theme.Back(sumBody, Theme.Surface);
        var back = Ui.Button("← Alışverişe geri dön", (_, _) => NavigateRequested?.Invoke("back"));
        back.Dock = DockStyle.Bottom;
        sumBody.Controls.Add(_summary);
        sumBody.Controls.Add(note);
        sumBody.Controls.Add(back);
        sumBody.Controls.Add(Title("Sipariş özeti"));
        var sumCard = Ui.Card(sumBody, Theme.Px(24, 0, 12, 20));

        Theme.Back(_formPage, Theme.Background);
        _formPage.Controls.Add(sumCard);
        _formPage.Controls.Add(payCard);

        // ---- Onay sayfası
        Theme.Back(_donePage, Theme.Background);
        var doneButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = Theme.Px(70), BackColor = Theme.Background, Padding = Theme.Px(24, 8, 24, 16) };
        doneButtons.Controls.Add(Sized(Ui.Button("🎫  Seferlerim", (_, _) => NavigateRequested?.Invoke("mytrips"), true), 170));
        doneButtons.Controls.Add(Sized(Ui.Button("🧳  Rezervasyonlarım", (_, _) => NavigateRequested?.Invoke("bookings")), 200));
        doneButtons.Controls.Add(Sized(Ui.Button("← Alışverişe devam", (_, _) => NavigateRequested?.Invoke("back")), 190));
        var doneHost = new PanelControl { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder, Padding = Theme.Px(24, 0, 24, 0) };
        Theme.Back(doneHost, Theme.Background);
        doneHost.Controls.Add(_done);
        _donePage.Controls.Add(doneHost);
        _donePage.Controls.Add(doneButtons);

        // İkisi de dolu alanı kaplar; önce eklenen (ödeme formu) öndedir
        Controls.Add(_formPage);
        Controls.Add(_donePage);
        _formPage.BringToFront();
        Controls.Add(_steps);
        Controls.Add(Ui.Header("🛒 Ödeme", "Siparişini kontrol et, ödeme bilgilerini gir ve satın almayı tamamla."));
        SetMethod(true);
    }

    /// <summary>Ödeme formu ile onay sayfasından yalnızca biri görünür.</summary>
    private void ShowPage(Control page)
    {
        foreach (var p in new Control[] { _formPage, _donePage }) p.Visible = p == page;
        page.BringToFront();
    }

    private static SimpleButton Sized(SimpleButton b, int w) { b.Width = Theme.Px(w); b.Height = Theme.Px(40); return b; }

    private static Control Title(string text)
    {
        var l = new LabelControl { Text = text, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = Theme.Px(44), Padding = Theme.Px(12, 12, 0, 0) };
        l.Appearance.Font = new Font(Theme.FontName, 13f, FontStyle.Bold);
        l.Appearance.ForeColor = Theme.Text;
        l.Appearance.BackColor = Theme.Surface;
        l.Appearance.Options.UseFont = l.Appearance.Options.UseForeColor = l.Appearance.Options.UseBackColor = true;
        return l;
    }

    private SimpleButton MethodButton(string text, bool card)
    {
        var b = new SimpleButton { Text = text, Size = new Size(Theme.Px(card ? 210 : 170), Theme.Px(38)), Margin = Theme.Px(0, 0, 8, 0), Cursor = Cursors.Hand };
        b.Click += (_, _) => SetMethod(card);
        return b;
    }

    private void SetMethod(bool card)
    {
        _byCard = card;
        foreach (var (b, selected) in new[] { (_btnCard, card), (_btnTransfer, !card) })
        {
            b.Appearance.BackColor = selected ? Theme.PrimaryLight : Theme.Surface;
            b.Appearance.ForeColor = selected ? Theme.PrimaryDark : Theme.Text;
            b.Appearance.FontStyleDelta = selected ? FontStyle.Bold : FontStyle.Regular;
            b.Appearance.Options.UseBackColor = b.Appearance.Options.UseForeColor = true;
        }
        _cardPreview.Visible = card;
        _transferInfo.Visible = !card;
        foreach (var item in _cardForm.Root.Items.OfType<LayoutControlItem>())
            if (item.Control is TextEdit or ComboBoxEdit && item.Control != _accept)
                item.Visibility = card ? DevExpress.XtraLayout.Utils.LayoutVisibility.Always : DevExpress.XtraLayout.Utils.LayoutVisibility.Never;
        _feedback.Clear();
        UpdatePayText();
    }

    private void UpdatePayText()
    {
        _pay.Text = _byCard ? $"🔒  {Total:#,##0} ₺ Öde" : $"✔  Havale bildirimini gönder ({Total:#,##0} ₺)";
    }

    // ---------- Sayfayı hazırlama

    /// <summary>Sepetteki ürünlerle sayfayı sıfırdan hazırlar.</summary>
    public void Start(List<CartItem> items)
    {
        _items = items;
        ShowPage(_formPage);
        _holder.Text = AppServices.Auth.CurrentUser?.FullName.ToUpperInvariant() ?? "";
        _number.Text = _expiry.Text = _cvv.Text = "";
        _accept.Checked = false;
        _pay.Enabled = true;
        _feedback.Clear();

        _installments.Properties.Items.Clear();
        _installments.Properties.Items.Add($"Tek çekim — {Total:#,##0} ₺");
        foreach (var n in new[] { 2, 3, 6 })
            _installments.Properties.Items.Add($"{n} taksit — aylık {Total / n:#,##0.00} ₺");
        _installments.SelectedIndex = 0;

        RenderSteps(2);
        RenderSummary();
        RenderTransfer();
        SetMethod(true);
        UpdatePreview();
        BeginInvoke(() => _number.Focus());
    }

    private static string H(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    private void RenderSteps(int current)
    {
        string Step(int n, string text) =>
            $"<div class='step {(n < current ? "done" : n == current ? "now" : "")}'>" +
            $"<div class='dot'>{(n < current ? "✔" : n.ToString())}</div><div class='lbl'>{text}</div></div>";
        _steps.HtmlTemplate.Template =
            $"<div class='row'>{Step(1, "Sepet")}<div class='line'></div>{Step(2, "Ödeme")}<div class='line'></div>{Step(3, "Onay")}</div>";
    }

    private void RenderSummary()
    {
        var user = AppServices.Auth.CurrentUser!;
        var sb = new StringBuilder("<div class='list'>");
        foreach (var i in _items)
        {
            var icon = i.Trip?.Icon ?? "🏨";
            var badge = i.Trip != null ? $"<div class='badge'>{i.Leg}</div>" : "<div class='badge hotel'>Konaklama</div>";
            var name = i.Trip != null ? $"{H(i.Trip.Company)} {H(i.Trip.Code)}" : $"{H(i.Hotel!.Name)} {i.Hotel.StarText}";
            var detail = i.Trip != null
                ? $"{H(i.Trip.FromCity)} → {H(i.Trip.ToCity)} · {i.Trip.DepartTime:dd MMMM ddd, HH:mm} · {i.People} yolcu"
                : $"{H(i.Hotel!.CityName)} · {i.CheckIn:dd.MM} – {i.CheckOut:dd.MM.yyyy} · {(i.CheckOut - i.CheckIn).Days} gece · {i.RoomCount} oda";
            var unit = i.Trip != null ? $"{i.Trip.Price:#,##0} ₺ × {i.People}" : $"{i.Hotel!.PricePerNight:#,##0} ₺ / gece";
            sb.Append($"<div class='item'><div class='icon'>{icon}</div><div class='main'>{badge}<div class='name'>{name}</div><div class='detail'>{detail}</div></div>")
              .Append($"<div class='price'><div class='amount'>{i.Total:#,##0} ₺</div><div class='unit'>{unit}</div></div></div>");
        }
        sb.Append("</div>")
          .Append($"<div class='totals'><div class='trow'><div>Ara toplam</div><div>{Total:#,##0} ₺</div></div>")
          .Append("<div class='trow muted'><div>Hizmet bedeli</div><div>0 ₺</div></div>")
          .Append($"<div class='trow big'><div>Toplam</div><div>{Total:#,##0} ₺</div></div></div>")
          .Append($"<div class='who'>👤 <b>{H(user.FullName)}</b> · {H(user.Email)}<br>Biletler ve rezervasyon kodu bu hesaba kaydedilir.</div>");
        _summary.HtmlTemplate.Template = sb.ToString();
    }

    private void RenderTransfer() =>
        _transferInfo.HtmlTemplate.Template =
            "<div class='transfer'><div class='name'>🏦 Havale / EFT ile ödeme (demo)</div>" +
            "<div class='detail'>Gerçek bir uygulamada burada şirketin banka hesabı yazar. Bu proje bir demo olduğu için " +
            "havale bildirimi gönderdiğinde rezervasyon hemen onaylanır; para transferi yapılmaz.</div>" +
            $"<div class='trow big'><div>Ödenecek tutar</div><div>{Total:#,##0} ₺</div></div>" +
            "<div class='detail'>Açıklamaya rezervasyon kodunu yazman istenir (onay sonrası gösterilir).</div></div>";

    /// <summary>Yazdıkça güncellenen kart önizlemesi.</summary>
    private void UpdatePreview()
    {
        var digits = CardValidator.Digits(_number.Text);
        var brand = CardValidator.BrandOf(digits);
        var len = CardValidator.LengthOf(brand);
        var shown = CardValidator.Format(digits.PadRight(len, '•'));
        var brandText = brand == CardBrand.Unknown ? "" : brand == CardBrand.Amex ? "AMERICAN EXPRESS" : brand.ToString().ToUpperInvariant();
        var exp = _expiry.Text.Contains('_') || _expiry.Text.Trim() is "" or "/" ? "AA/YY" : _expiry.Text;
        var holder = _holder.Text.Trim() == "" ? "AD SOYAD" : _holder.Text.Trim();
        _cardPreview.HtmlTemplate.Template =
            $"<div class='card {brand.ToString().ToLowerInvariant()}'>" +
            $"<div class='top'><div class='chip'></div><div class='brand'>{H(brandText)}</div></div>" +
            $"<div class='num'>{H(shown)}</div>" +
            $"<div class='bottom'><div><div class='cap'>KART SAHİBİ</div><div class='val'>{H(holder)}</div></div>" +
            $"<div><div class='cap'>SON KUL.</div><div class='val'>{H(exp)}</div></div></div></div>";
    }

    // ---------- Ödeme

    private async Task PayAsync()
    {
        _feedback.Clear();
        PaymentResult? payment = null;
        if (_byCard)
        {
            payment = AppServices.Payments.Pay(new CardInfo(_holder.Text, _number.Text, _expiry.Text, _cvv.Text), Total);
            if (!payment.Success)
            {
                BaseEdit? field = payment.Field switch
                {
                    PaymentField.Holder => _holder, PaymentField.Number => _number,
                    PaymentField.Expiry => _expiry, PaymentField.Cvv => _cvv, _ => null
                };
                _feedback.Error("Ödeme bilgilerini kontrol et", payment.Error!, field);
                return;
            }
        }
        if (!_accept.Checked)
        {
            _feedback.Error("Onay gerekli", "Devam etmek için satış koşullarını onayladığını işaretle.");
            return;
        }

        // Ödeme işleniyormuş gibi kısa bir bekleme (demo)
        _pay.Enabled = false;
        _pay.Text = "⏳  Ödeme işleniyor…";
        await Task.Delay(900);
        try
        {
            var code = AppServices.Bookings.Create(AppServices.Auth.CurrentUser!.Id, _items);
            ShowDone(code, payment?.MaskedCard, payment?.Reference);
            Purchased?.Invoke(this, EventArgs.Empty);
        }
        catch (InvalidOperationException ex)
        {
            _feedback.Error("Satın alma tamamlanamadı", ex.Message);
            _pay.Enabled = true;
            UpdatePayText();
        }
    }

    private void ShowDone(string code, string? maskedCard, string? reference)
    {
        RenderSteps(4);
        var paidWith = maskedCard != null
            ? $"{H(maskedCard)} · {H(_installments.Text.Split('—')[0].Trim())}"
            : "Havale / EFT (demo)";
        var sb = new StringBuilder("<div class='box'><div class='check'>✔</div>")
            .Append("<div class='title'>Satın alma tamamlandı!</div>")
            .Append("<div class='sub'>Biletlerin ve rezervasyonların hesabına kaydedildi.</div>")
            .Append($"<div class='code'><div class='cap'>REZERVASYON KODUN</div><div class='val'>{H(code)}</div></div>")
            .Append("<div class='rows'>")
            .Append($"<div class='r'><div>Ödenen tutar</div><div><b>{Total:#,##0} ₺</b></div></div>")
            .Append($"<div class='r'><div>Ödeme</div><div>{paidWith}</div></div>");
        if (reference != null) sb.Append($"<div class='r'><div>Ödeme referansı</div><div>{H(reference)}</div></div>");
        foreach (var i in _items) sb.Append($"<div class='r'><div>{H(i.Title)}</div><div>{i.Total:#,##0} ₺</div></div>");
        sb.Append("</div><div class='sub'>Bu bir demo ödemedir; karttan para çekilmedi.</div></div>");
        _done.HtmlTemplate.Template = sb.ToString();
        ShowPage(_donePage);
        // Kart bilgisi ekranda da kalmasın
        _number.Text = _cvv.Text = _expiry.Text = "";
    }

    // ---------- Görünüm (HTML + CSS)

    private static string StepsCss => $$"""
        .row { display: flex; flex-direction: row; align-items: center; padding: 0 24px; }
        .step { display: flex; flex-direction: row; align-items: center; }
        .dot { width: 30px; height: 30px; border-radius: 15px; display: flex; align-items: center; justify-content: center;
               font-weight: bold; background-color: #E4E9ED; color: {{Theme.Hex(Theme.Muted)}}; }
        .lbl { margin-left: 8px; font-weight: bold; color: {{Theme.Hex(Theme.Muted)}}; }
        .now .dot { background-color: {{Theme.Hex(Theme.Primary)}}; color: white; }
        .now .lbl { color: {{Theme.Hex(Theme.Text)}}; }
        .done .dot { background-color: {{Theme.Hex(Theme.Success)}}; color: white; }
        .done .lbl { color: {{Theme.Hex(Theme.Success)}}; }
        .line { width: 60px; height: 2px; margin: 0 12px; background-color: #D5DDE3; }
        """;

    private static string SummaryCss => $$"""
        .list { padding: 4px 12px; }
        .item { display: flex; flex-direction: row; align-items: center; padding: 12px 0; border-bottom: 1px solid {{Theme.Hex(Theme.Border)}}; }
        .icon { font-size: 20pt; width: 48px; }
        .main { flex-grow: 1; }
        .badge { padding: 1px 8px; border-radius: 8px; font-size: 8.5pt; font-weight: bold; width: 60px;
                 background-color: {{Theme.Hex(Theme.PrimaryLight)}}; color: {{Theme.Hex(Theme.Primary)}}; }
        .badge.hotel { width: 80px; background-color: #FFF1E8; color: {{Theme.Hex(Theme.Accent)}}; }
        .name { margin-top: 3px; font-size: 12pt; font-weight: bold; color: {{Theme.Hex(Theme.Text)}}; }
        .detail { margin-top: 2px; color: {{Theme.Hex(Theme.Muted)}}; }
        .price { display: flex; flex-direction: column; align-items: flex-end; margin-left: 12px; }
        .amount { font-size: 12pt; font-weight: bold; white-space: nowrap; color: {{Theme.Hex(Theme.Text)}}; }
        .unit { white-space: nowrap; font-size: 9pt; color: {{Theme.Hex(Theme.Muted)}}; }
        .totals { margin: 8px 12px 0 12px; padding: 10px 14px; border-radius: 10px; background-color: #F7F9FA; }
        .trow { display: flex; flex-direction: row; justify-content: space-between; padding: 3px 0; color: {{Theme.Hex(Theme.Text)}}; }
        .trow.muted { color: {{Theme.Hex(Theme.Muted)}}; }
        .trow.big { margin-top: 4px; font-size: 15pt; font-weight: bold; color: {{Theme.Hex(Theme.PrimaryDark)}}; }
        .who { margin: 12px; color: {{Theme.Hex(Theme.Muted)}}; }
        .transfer { margin: 4px 2px 8px 2px; padding: 12px 14px; border-radius: 10px; background-color: #F7F9FA; }
        """;

    private static string CardCss => $$"""
        .card { margin: 4px 12px 8px 12px; padding: 12px 20px; height: 112px; border-radius: 14px;
                background-color: {{Theme.Hex(Theme.PrimaryDark)}}; color: white; display: flex; flex-direction: column; }
        .card.visa { background-color: #1A3C8F; }
        .card.mastercard { background-color: #2B2B2B; }
        .card.troy { background-color: #0B6E6E; }
        .card.amex { background-color: #2E6FA8; }
        .top { display: flex; flex-direction: row; justify-content: space-between; align-items: center; }
        .chip { width: 34px; height: 24px; border-radius: 5px; background-color: #E3C16F; }
        .brand { font-size: 12pt; font-weight: bold; }
        .num { margin-top: 12px; font-size: 16pt; font-weight: bold; }
        .bottom { display: flex; flex-direction: row; justify-content: space-between; margin-top: 10px; }
        .cap { font-size: 7.5pt; color: #BFD9DE; }
        .val { font-size: 11pt; font-weight: bold; }
        """;

    private static string DoneCss => $$"""
        .box { margin: 10px 0; padding: 26px 30px; border-radius: 14px; background-color: white; border: 1px solid {{Theme.Hex(Theme.Border)}};
               display: flex; flex-direction: column; align-items: center; }
        .check { width: 72px; height: 72px; border-radius: 36px; background-color: {{Theme.Hex(Theme.Success)}}; color: white;
                 font-size: 28pt; display: flex; align-items: center; justify-content: center; }
        .title { margin-top: 14px; font-size: 20pt; font-weight: bold; color: {{Theme.Hex(Theme.Text)}}; }
        .sub { margin-top: 6px; color: {{Theme.Hex(Theme.Muted)}}; }
        .code { margin-top: 16px; padding: 10px 28px; border-radius: 10px; background-color: {{Theme.Hex(Theme.PrimaryLight)}};
                display: flex; flex-direction: column; align-items: center; }
        .code .cap { font-size: 8.5pt; font-weight: bold; color: {{Theme.Hex(Theme.Primary)}}; }
        .code .val { font-size: 20pt; font-weight: bold; color: {{Theme.Hex(Theme.PrimaryDark)}}; }
        .rows { margin-top: 16px; width: 520px; }
        .r { display: flex; flex-direction: row; justify-content: space-between; padding: 6px 0; border-bottom: 1px solid {{Theme.Hex(Theme.Border)}}; color: {{Theme.Hex(Theme.Text)}}; }
        """;
}
