using System.Text;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraLayout;
using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>
/// Ödeme sayfası (ana pencerenin içinde). Solda sipariş özeti, sağda kart bilgileri.
/// Adımlar: 1 Koltuk (bilet yoksa Sepet) → 2 Ödeme → 3 Onay. Ödeme demo'dur: kart doğrulanır ama gerçek ödeme alınmaz,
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
        // Hesap doğrulanmadan satın alınamaz; kod onaylanınca kaldığı yerden devam eder
        if (AppServices.Auth.MustVerify) { main?.ShowVerify(() => Buy(owner, items)); return; }
        main?.ShowCheckout(items.ToList());
    }

    private List<CartItem> _items = new();
    private decimal Total => _items.Sum(i => i.Total);
    private bool _byCard = true;

    // Kart numarasının tamamı yalnızca bellekte durur; ekranda ilk 4 ve son 4 hane görünür
    private string _cardDigits = "";
    private string _expiryText = "";
    private bool _syncing;

    private List<InstallmentPlan> _plans = InstallmentPlan.For(0);
    /// <summary>Seçili taksit; havalede taksit yoktur.</summary>
    private InstallmentPlan Plan => _byCard && _installments.SelectedIndex > 0 ? _plans[_installments.SelectedIndex] : _plans[0];
    private static string Money(decimal v) => v == Math.Truncate(v) ? $"{v:#,##0} ₺" : $"{v:#,##0.00} ₺";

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
    private readonly SeatPickerView _seatPage = new() { Dock = DockStyle.Fill };
    private readonly SimpleButton _formBack;
    private bool HasTrip => _items.Any(i => i.Trip != null);

    /// <summary>"Geri dön" ve onaydaki düğmeler için (MainForm bağlar).</summary>
    public event Action<string>? NavigateRequested;

    public CheckoutView()
    {
        Dock = DockStyle.Fill;
        Theme.Back(this, Theme.Background);

        _steps.Height = Theme.Px(58);
        _steps.BackColor = Theme.Background;
        _steps.HtmlTemplate.Styles = Theme.Css(StepsCss);
        foreach (var h in new[] { _summary, _cardPreview, _transferInfo, _done }) h.BackColor = Theme.Surface;
        _summary.HtmlTemplate.Styles = Theme.Css(SummaryCss);
        _cardPreview.HtmlTemplate.Styles = Theme.Css(CardCss);
        _cardPreview.Height = Theme.Px(152);
        _transferInfo.HtmlTemplate.Styles = Theme.Css(SummaryCss);
        _transferInfo.Height = Theme.Px(210);
        _done.HtmlTemplate.Styles = Theme.Css(DoneCss);
        _done.BackColor = Theme.Background;

        // ---- Kart alanları
        _holder.Properties.NullValuePrompt = "Kart üzerindeki ad soyad";
        _holder.Properties.CharacterCasing = CharacterCasing.Upper;
        _number.Properties.NullValuePrompt = "0000 0000 0000 0000";
        _expiry.Properties.NullValuePrompt = "AA/YY";
        _cvv.Properties.UseSystemPasswordChar = true;
        _cvv.Properties.MaxLength = CardValidator.CvvLength;
        _cvv.Properties.NullValuePrompt = "•••";
        _installments.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;

        // Kart numarası: kullanıcı yalnızca rakam yazar, boşlukları uygulama koyar; fazla hane kabul edilmez.
        // Alandan çıkınca ortadaki haneler gizlenir, düzeltmek için geri dönünce yeniden görünür.
        _number.KeyPress += (_, e) => DigitsOnly(e, _number.SelectionLength == 0 &&
            _cardDigits.Length >= CardValidator.LengthOf(CardValidator.BrandOf(_cardDigits)));
        _number.EditValueChanged += (_, _) => AfterTyping(NumberTyped);
        _number.Enter += (_, _) => { SetText(_number, CardValidator.Format(_cardDigits)); BeginInvoke(() => _number.SelectionStart = _number.Text.Length); };
        _number.Leave += (_, _) => HideNumber();

        // Son kullanma: ay ve yıl yazılan rakamlardan ayrılır, "/" kendiliğinden gelir
        _expiry.KeyPress += (_, e) => DigitsOnly(e, _expiry.SelectionLength == 0 && _expiryText.Length >= 5);
        _expiry.EditValueChanged += (_, _) => AfterTyping(ExpiryTyped);
        _expiry.Leave += (_, _) => CompleteExpiry();

        _holder.EditValueChanged += (_, _) => UpdatePreview();
        _cvv.KeyPress += (_, e) => DigitsOnly(e, false);
        _feedback.Watch(_holder, _cvv);
        _installments.SelectedIndexChanged += (_, _) => { RenderSummary(); UpdatePayText(); };
        _accept.CheckedChanged += (_, _) => { if (_accept.Checked) _feedback.Clear(); };

        _pay = Ui.AccentButton("🔒  Öde", async (_, _) => await PayAsync());
        _pay.Appearance.Font = Theme.Font(11.5f, FontStyle.Bold);
        _pay.Appearance.Options.UseFont = true;

        _cardForm.Root.GroupBordersVisible = false;
        // Satır 1: isim | kart numarası   Satır 2: son kullanma | CVV | taksit
        var holderItem = _cardForm.Root.AddItem("Kart üzerindeki isim", _holder);
        holderItem.TextLocation = DevExpress.Utils.Locations.Top;
        var numberItem = new LayoutControlItem(_cardForm, _number) { Text = "Kart numarası", TextLocation = DevExpress.Utils.Locations.Top };
        numberItem.Move(holderItem, DevExpress.XtraLayout.Utils.InsertType.Right);
        var expItem = _cardForm.Root.AddItem("Son kullanma", _expiry);
        expItem.TextLocation = DevExpress.Utils.Locations.Top;
        var cvvItem = new LayoutControlItem(_cardForm, _cvv) { Text = "CVV", TextLocation = DevExpress.Utils.Locations.Top };
        cvvItem.Move(expItem, DevExpress.XtraLayout.Utils.InsertType.Right);
        // Kısa alanlar dar kalsın, taksit tutarları sığsın
        foreach (var (item, width) in new[] { (holderItem, 160), (expItem, 160), (cvvItem, 80) })
        {
            var h = (int)Math.Round(item.MinSize.Height * 96f / Theme.Dpi);   // atanan değer yeniden ölçeklenir
            item.SizeConstraintsType = SizeConstraintsType.Custom;
            item.MinSize = item.MaxSize = new Size(Theme.Scaled(width, 0).Width, h);
        }
        var instItem = new LayoutControlItem(_cardForm, _installments) { Text = "Taksit", TextLocation = DevExpress.Utils.Locations.Top };
        instItem.Move(cvvItem, DevExpress.XtraLayout.Utils.InsertType.Right);
        _cardForm.Root.AddItem("", _accept).TextVisible = false;
        _feedback.Attach(_cardForm);   // uyarı kutusu Öde düğmesinin hemen üstünde
        var payItem = _cardForm.Root.AddItem("", _pay);
        payItem.TextVisible = false;
        payItem.SizeConstraintsType = SizeConstraintsType.Custom;
        payItem.MinSize = Theme.Scaled(100, 48);
        payItem.MaxSize = Theme.Scaled(0, 48);
        var note = new LabelControl { Text = "🔒 Kart bilgilerin kaydedilmez. Bu bir demo ödemedir, karttan para çekilmez.", AutoSizeMode = LabelAutoSizeMode.None, Height = Theme.Px(52), Dock = DockStyle.Bottom, Padding = Theme.Px(12, 6, 12, 6) };
        note.Appearance.ForeColor = Theme.Muted;
        note.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        note.Appearance.Options.UseForeColor = true;
        _cardForm.Root.AddItem(new EmptySpaceItem());

        // ---- Ödeme yöntemi seçimi
        _btnCard = MethodButton("💳  Kredi / Banka Kartı", true);
        _btnTransfer = MethodButton("🏦  Havale / EFT", false);
        var methods = new FlowLayoutPanel { Dock = DockStyle.Top, Height = Theme.Px(46), BackColor = Theme.Surface, WrapContents = false, Padding = Theme.Px(10, 3, 10, 0) };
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
        payCard.Width = Theme.Px(600);

        var sumBody = new PanelControl { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder, Padding = Theme.Px(10, 0, 10, 10) };
        Theme.Back(sumBody, Theme.Surface);
        _formBack = Ui.Button("← Alışverişe geri dön", (_, _) => { if (HasTrip) ShowSeats(); else NavigateRequested?.Invoke("back"); });
        _formBack.Dock = DockStyle.Bottom;
        sumBody.Controls.Add(_summary);
        sumBody.Controls.Add(note);
        sumBody.Controls.Add(_formBack);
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
        Controls.Add(_seatPage);
        _seatPage.BackRequested += (_, _) => NavigateRequested?.Invoke("back");
        _seatPage.Completed += (_, _) => ShowPayment();
        _formPage.BringToFront();
        Controls.Add(_steps);
        Controls.Add(Ui.Header("🛒 Satın Al", "Koltuğunu seç, siparişini kontrol et ve ödemeyi tamamla."));
        SetMethod(true);
    }

    /// <summary>Koltuk seçimi, ödeme formu ve onay sayfasından yalnızca biri görünür.</summary>
    private void ShowPage(Control page)
    {
        foreach (var p in new Control[] { _seatPage, _formPage, _donePage }) p.Visible = p == page;
        page.BringToFront();
    }

    private static SimpleButton Sized(SimpleButton b, int w) { b.Width = Theme.Px(w); b.Height = Theme.Px(40); return b; }

    private static Control Title(string text)
    {
        var l = new LabelControl { Text = text, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = Theme.Px(38), Padding = Theme.Px(12, 8, 0, 0) };
        l.Appearance.Font = Theme.Font(13f, FontStyle.Bold);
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
        RenderSummary();
        UpdatePayText();
    }

    private void UpdatePayText()
    {
        _pay.Text = _byCard ? $"🔒  {Money(Plan.Total)} Öde" : $"✔  Havale bildirimini gönder ({Money(Plan.Total)})";
    }

    // ---------- Kart alanlarına yazma

    private static void DigitsOnly(KeyPressEventArgs e, bool full)
    {
        if (char.IsControl(e.KeyChar)) return;
        if (full || !char.IsAsciiDigit(e.KeyChar)) e.Handled = true;
    }

    /// <summary>Metni, yazma olaylarını tetiklemeden değiştirir.</summary>
    private void SetText(TextEdit editor, string text, int? caret = null)
    {
        _syncing = true;
        if (editor.Text != text) editor.Text = text;
        if (caret is { } c) editor.Select(c, 0);
        _syncing = false;
    }

    // Editör, değişiklik olayının içinde atanan metni yok sayıyor. Bu yüzden biçimlendirme,
    // tuş işlendikten hemen sonra çalışacak şekilde sıraya konur.
    private void AfterTyping(Action format)
    {
        if (!_syncing && IsHandleCreated) BeginInvoke(format);
    }

    private void NumberTyped()
    {
        var text = _number.Text;
        if (text.Contains('•')) return;   // bu arada alandan çıkılmış, numara gizlenmiş
        int before = text[..Math.Min(_number.SelectionStart, text.Length)].Count(char.IsAsciiDigit);   // imlecin solundaki hane sayısı
        _cardDigits = CardValidator.Limit(text);
        var formatted = CardValidator.Format(_cardDigits);
        // İmleç, boşluklar eklenince de aynı hanenin yanında kalır
        int caret = 0;
        for (int seen = 0; caret < formatted.Length && seen < before; caret++)
            if (formatted[caret] != ' ') seen++;
        SetText(_number, formatted, caret);
        _feedback.Clear();
        UpdatePreview();
    }

    /// <summary>Numara tamamsa alanda yalnızca ilk 4 ve son 4 hane kalır; eksikse kullanıcı görsün diye açık bırakılır.</summary>
    private void HideNumber()
    {
        if (_cardDigits.Length > 0 && _cardDigits.Length == CardValidator.LengthOf(CardValidator.BrandOf(_cardDigits)))
            SetText(_number, CardValidator.MaskMiddle(_cardDigits));
    }

    private void ExpiryTyped()
    {
        var digits = CardValidator.Digits(_expiry.Text);
        // "08/" iken geri silme yalnızca "/" işaretini siler; ay da silinsin ki alan takılı kalmasın
        if (_expiryText != "" && _expiryText == _expiry.Text + "/") digits = digits[0] == '0' ? "" : digits[..1];
        _expiryText = CardValidator.FormatExpiry(digits);
        SetText(_expiry, _expiryText, _expiryText.Length);
        _feedback.Clear();
        UpdatePreview();
    }

    private void CompleteExpiry()
    {
        _expiryText = CardValidator.CompleteExpiry(_expiryText, DateTime.Today);
        SetText(_expiry, _expiryText);
        UpdatePreview();
    }

    private void ClearCard()
    {
        _cardDigits = _expiryText = "";
        SetText(_number, "");
        SetText(_expiry, "");
        _cvv.Text = "";
        UpdatePreview();
    }

    // ---------- Sayfayı hazırlama

    /// <summary>Sepetteki ürünlerle sayfayı sıfırdan hazırlar.</summary>
    public void Start(List<CartItem> items)
    {
        _items = items;
        _holder.Text = AppServices.Auth.CurrentUser?.FullName.ToUpperInvariant() ?? "";
        ClearCard();
        _accept.Checked = false;
        _pay.Enabled = _installments.Enabled = true;
        _feedback.Clear();

        _plans = InstallmentPlan.For(Total);
        _installments.SelectedIndex = -1;
        _installments.Properties.Items.Clear();
        _installments.Properties.Items.AddRange(_plans);
        _installments.SelectedIndex = 0;

        RenderTransfer();
        SetMethod(true);
        _formBack.Text = HasTrip ? "← Koltuk seçimine dön" : "← Alışverişe geri dön";
        _seatPage.Start(_items.Where(i => i.Trip != null).ToList());
        if (HasTrip) ShowSeats(); else ShowPayment();
    }

    private void ShowSeats()
    {
        _feedback.Clear();
        RenderSteps(1);
        _seatPage.Reload();
        ShowPage(_seatPage);
    }

    private void ShowPayment()
    {
        RenderSteps(2);
        RenderSummary();
        ShowPage(_formPage);
        BeginInvoke(() => _number.Focus());
    }

    private static string H(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    private void RenderSteps(int current)
    {
        string Step(int n, string text) =>
            $"<div class='step {(n < current ? "done" : n == current ? "now" : "")}'>" +
            $"<div class='dot'>{(n < current ? "✔" : n.ToString())}</div><div class='lbl'>{text}</div></div>";
        _steps.HtmlTemplate.Template =
            $"<div class='row'>{Step(1, HasTrip ? "Koltuk" : "Sepet")}<div class='line'></div>{Step(2, "Ödeme")}<div class='line'></div>{Step(3, "Onay")}</div>";
    }

    private void RenderSummary()
    {
        if (_items.Count == 0 || AppServices.Auth.CurrentUser is not { } user) return;
        var sb = new StringBuilder("<div class='list'>");
        foreach (var i in _items)
        {
            var icon = i.Trip?.Icon ?? "🏨";
            var badge = i.Trip != null ? $"<div class='badge'>{i.Leg}</div>" : "<div class='badge hotelbadge'>Konaklama</div>";
            var name = i.Trip != null ? $"{H(i.Trip.Company)} {H(i.Trip.Code)}" : $"{H(i.Hotel!.Name)} {i.Hotel.StarText}";
            var detail = i.Trip != null
                ? $"{H(i.Trip.FromCity)} → {H(i.Trip.ToCity)}<br>{i.Trip.DepartTime:dd MMM ddd, HH:mm}<br>Koltuk {string.Join(", ", i.Seats)}"
                : $"{H(i.Hotel!.CityName)} · {i.CheckIn:dd.MM} – {i.CheckOut:dd.MM.yyyy} · {(i.CheckOut - i.CheckIn).Days} gece · {i.RoomCount} oda";
            var unit = i.Trip != null ? $"{i.Trip.Price:#,##0} ₺ × {i.People}" : $"{i.Hotel!.PricePerNight:#,##0} ₺ / gece";
            sb.Append($"<div class='item'><div class='icon'>{icon}</div><div class='main'>{badge}<div class='name'>{name}</div><div class='detail'>{detail}</div></div>")
              .Append($"<div class='price'><div class='amount'>{i.Total:#,##0} ₺</div><div class='unit'>{unit}</div></div></div>");
        }
        sb.Append("</div>")
          .Append($"<div class='totals'><div class='trow'><div>Ara toplam</div><div>{Total:#,##0} ₺</div></div>")
          .Append(Plan.Count > 1
              ? $"<div class='trow'><div>Taksit bedeli (%{Plan.RatePercent:0.#})</div><div>+{Money(Plan.Fee)}</div></div>"
              : "<div class='trow'><div>Hizmet bedeli</div><div>0 ₺</div></div>")
          .Append($"<div class='trow bigrow'><div>Toplam</div><div>{Money(Plan.Total)}</div></div>")
          .Append(Plan.Count > 1 ? $"<div class='trow'><div>Aylık ödeme</div><div>{Plan.Count} × {Money(Plan.Monthly)}</div></div>" : "")
          .Append("</div>")
          .Append($"<div class='who'>👤 <b>{H(user.FullName)}</b> · {H(user.Email)}<br>Biletler ve rezervasyon kodu bu hesaba kaydedilir.</div>");
        _summary.HtmlTemplate.Template = sb.ToString();
    }

    private void RenderTransfer() =>
        _transferInfo.HtmlTemplate.Template =
            "<div class='transfer'><div class='name'>🏦 Havale / EFT ile ödeme (demo)</div>" +
            "<div class='detail'>Gerçek bir uygulamada burada şirketin banka hesabı yazar. Bu proje bir demo olduğu için " +
            "havale bildirimi gönderdiğinde rezervasyon hemen onaylanır; para transferi yapılmaz.</div>" +
            $"<div class='trow bigrow'><div>Ödenecek tutar</div><div>{Total:#,##0} ₺</div></div>" +
            "<div class='detail'>Açıklamaya rezervasyon kodunu yazman istenir (onay sonrası gösterilir).</div></div>";

    /// <summary>Yazdıkça güncellenen kart önizlemesi.</summary>
    private void UpdatePreview()
    {
        var brand = CardValidator.BrandOf(_cardDigits);
        var shown = CardValidator.MaskMiddle(_cardDigits);
        var brandText = brand == CardBrand.Unknown ? "" : brand == CardBrand.Amex ? "AMERICAN EXPRESS" : brand.ToString().ToUpperInvariant();
        var exp = _expiryText == "" ? "AA/YY" : _expiryText;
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
        if (AppServices.Auth.MustVerify)
        {
            _feedback.Error("Hesabınızı doğrulayın", "Satın alma için Hesabım sayfasından e-posta adresini doğrula.");
            return;
        }
        CompleteExpiry();   // Enter ile gelindiyse alandan çıkılmamış olabilir
        var plan = Plan;
        PaymentResult? payment = null;
        if (_byCard)
        {
            payment = AppServices.Payments.Pay(new CardInfo(_holder.Text, _cardDigits, _expiryText, _cvv.Text), plan.Total);
            if (!payment.Success)
            {
                _feedback.Error("Ödeme bilgilerini kontrol et", payment.Error!);
                return;
            }
        }
        if (!_accept.Checked)
        {
            _feedback.Error("Onay gerekli", "Devam etmek için satış koşullarını onayladığını işaretle.");
            return;
        }

        // Ödeme işleniyormuş gibi kısa bir bekleme (demo)
        _pay.Enabled = _installments.Enabled = false;
        _pay.Text = "⏳  Ödeme işleniyor…";
        await Task.Delay(900);
        try
        {
            var code = AppServices.Bookings.Create(AppServices.Auth.CurrentUser!.Id, _items, plan.Fee);
            ShowDone(code, plan, payment?.MaskedCard, payment?.Reference);
            Purchased?.Invoke(this, EventArgs.Empty);
            SendTicketMail(code);
        }
        catch (InvalidOperationException ex)
        {
            _feedback.Error("Satın alma tamamlanamadı", ex.Message);
            _pay.Enabled = _installments.Enabled = true;
            UpdatePayText();
        }
    }

    private string _doneHtml = "";
    private const string MailLine = "<!--e-posta-->";

    /// <summary>Bilet bilgilerini e-postayla gönderir. Gönderilemezse satın alma etkilenmez, yalnızca bilgi verilir.</summary>
    private async void SendTicketMail(string code)
    {
        var user = AppServices.Auth.CurrentUser!;
        if (!AppServices.BookingMail.CanSend(user)) return;
        var page = _doneHtml;
        void Show(string text)
        {
            // Bu arada yeni bir satın alma yapıldıysa onun onay sayfasına dokunma
            if (!IsDisposed && ReferenceEquals(page, _doneHtml))
                _done.HtmlTemplate.Template = page.Replace(MailLine, $"<div class='mail'>{H(text)}</div>");
        }
        Show($"✉ Bilet bilgileri {user.Email} adresine gönderiliyor…");
        try
        {
            await AppServices.BookingMail.SendAsync(user, code);
            Show($"✉ Bilet bilgileri {user.Email} adresine gönderildi. Görünmüyorsa spam klasörüne bak.");
        }
        catch (MailSendException ex)
        {
            Show($"✉ Bilet bilgileri e-postayla gönderilemedi. {ex.Message} Biletin Rezervasyonlarım sayfasında duruyor.");
        }
    }

    private void ShowDone(string code, InstallmentPlan plan, string? maskedCard, string? reference)
    {
        RenderSteps(4);
        var paidWith = maskedCard != null
            ? $"{H(maskedCard)} · {plan.Name}" + (plan.Count > 1 ? $" ({plan.Count} × {Money(plan.Monthly)})" : "")
            : "Havale / EFT (demo)";
        var sb = new StringBuilder("<div class='box'><div class='check'>✔</div>")
            .Append("<div class='title'>Satın alma tamamlandı!</div>")
            .Append("<div class='sub'>Biletlerin ve rezervasyonların hesabına kaydedildi.</div>")
            .Append(MailLine)
            .Append($"<div class='code'><div class='cap'>REZERVASYON KODUN</div><div class='val'>{H(code)}</div></div>")
            .Append("<div class='rows'>")
            .Append($"<div class='r'><div>Ödenen tutar</div><div><b>{Money(plan.Total)}</b></div></div>")
            .Append($"<div class='r'><div>Ödeme</div><div>{paidWith}</div></div>");
        if (reference != null) sb.Append($"<div class='r'><div>Ödeme referansı</div><div>{H(reference)}</div></div>");
        foreach (var i in _items) sb.Append($"<div class='r'><div>{H(i.Title)}{(i.Seats.Count > 0 ? $" · Koltuk {string.Join(", ", i.Seats)}" : "")}</div><div>{i.Total:#,##0} ₺</div></div>");
        if (plan.Fee > 0) sb.Append($"<div class='r'><div>Taksit bedeli (%{plan.RatePercent:0.#})</div><div>+{Money(plan.Fee)}</div></div>");
        sb.Append("</div><div class='sub'>Bu bir demo ödemedir; karttan para çekilmedi.</div></div>");
        _done.HtmlTemplate.Template = _doneHtml = sb.ToString();
        ShowPage(_donePage);
        // Kart bilgisi ekranda da kalmasın
        ClearCard();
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
        .hotelbadge { width: 80px; background-color: #FFF1E8; color: {{Theme.Hex(Theme.Accent)}}; }
        .name { margin-top: 3px; font-size: 12pt; font-weight: bold; color: {{Theme.Hex(Theme.Text)}}; }
        .detail { margin-top: 2px; color: {{Theme.Hex(Theme.Muted)}}; }
        .price { display: flex; flex-direction: column; align-items: flex-end; margin-left: 12px; }
        .amount { font-size: 12pt; font-weight: bold; white-space: nowrap; color: {{Theme.Hex(Theme.Text)}}; }
        .unit { white-space: nowrap; font-size: 9pt; color: {{Theme.Hex(Theme.Muted)}}; }
        .totals { margin: 8px 12px 0 12px; padding: 10px 14px; border-radius: 10px; background-color: #F7F9FA; }
        .trow { display: flex; flex-direction: row; justify-content: space-between; padding: 3px 0; color: {{Theme.Hex(Theme.Text)}}; }
        .bigrow { margin-top: 4px; font-size: 15pt; font-weight: bold; color: {{Theme.Hex(Theme.PrimaryDark)}}; }
        .who { margin: 12px; color: {{Theme.Hex(Theme.Muted)}}; }
        .transfer { margin: 4px 2px 8px 2px; padding: 12px 14px; border-radius: 10px; background-color: #F7F9FA; }
        """;

    private static string CardCss => $$"""
        .card { margin: 4px 12px 8px 12px; padding: 12px 20px; height: 112px; border-radius: 14px;
                background-color: {{Theme.Hex(Theme.PrimaryDark)}}; color: white; display: flex; flex-direction: column; }
        .visa { background-color: #1A3C8F; }
        .mastercard { background-color: #2B2B2B; }
        .troy { background-color: #0B6E6E; }
        .amex { background-color: #2E6FA8; }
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
        .mail { margin-top: 6px; color: {{Theme.Hex(Theme.Primary)}}; }
        .code { margin-top: 16px; padding: 10px 28px; border-radius: 10px; background-color: {{Theme.Hex(Theme.PrimaryLight)}};
                display: flex; flex-direction: column; align-items: center; }
        .code .cap { font-size: 8.5pt; font-weight: bold; color: {{Theme.Hex(Theme.Primary)}}; }
        .code .val { font-size: 20pt; font-weight: bold; color: {{Theme.Hex(Theme.PrimaryDark)}}; }
        .rows { margin-top: 16px; width: 520px; }
        .r { display: flex; flex-direction: row; justify-content: space-between; padding: 6px 0; border-bottom: 1px solid {{Theme.Hex(Theme.Border)}}; color: {{Theme.Hex(Theme.Text)}}; }
        """;
}
