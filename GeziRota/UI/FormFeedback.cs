using DevExpress.XtraEditors;
using DevExpress.XtraLayout;
using DevExpress.XtraLayout.Utils;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>
/// Formun içinde gösterilen uyarı / bilgi kutusu. Açılır pencere yerine formun üstünde
/// renkli bir kutu çıkar, hatalı alan kırmızı çerçeve ve simgeyle işaretlenir.
/// Kullanıcı o alana yazmaya başlayınca işaret kendiliğinden kalkar.
/// </summary>
public sealed class FormFeedback
{
    private readonly LabelControl _box = new() { AllowHtmlString = true, AutoSizeMode = LabelAutoSizeMode.Vertical };
    private LayoutControlItem? _item;
    private readonly List<BaseEdit> _marked = new();
    // Alan işaretleri: alandan çıkınca silinmesin diye editörün kendi ErrorText'i yerine ayrı sağlayıcı
    private readonly DevExpress.XtraEditors.DXErrorProvider.DXErrorProvider _errors = new();
    private Color _stripe = Theme.Danger;

    public FormFeedback()
    {
        _box.Padding = Theme.Px(14, 10, 12, 10);
        _box.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        _box.Appearance.Options.UseBackColor = _box.Appearance.Options.UseForeColor = true;
        _box.Paint += (_, e) =>
        {
            using var b = new SolidBrush(_stripe);
            e.Graphics.FillRectangle(b, 0, 0, Theme.Px(4), _box.Height);
        };
        _box.HyperlinkClick += (_, e) => LinkClicked?.Invoke(e.Link);
    }

    /// <summary>Kutudaki bağlantıya (&lt;href=...&gt;) tıklanınca; değer bağlantının adı.</summary>
    public event Action<string>? LinkClicked;

    /// <summary>Kutuyu bir LayoutControl'ün en üstüne ekler (form alanlarından önce çağrılmalı).</summary>
    public void Attach(LayoutControl lc)
    {
        _item = lc.Root.AddItem("", _box);
        _item.TextVisible = false;
        _item.Visibility = LayoutVisibility.Never;
    }

    /// <summary>Alanlara yazılınca o alanın hata işareti ve kutu temizlensin.</summary>
    public void Watch(params BaseEdit[] editors)
    {
        foreach (var ed in editors)
            ed.EditValueChanged += (_, _) =>
            {
                if (!_marked.Remove(ed)) return;
                _errors.SetError(ed, "");
                if (_marked.Count == 0) Hide();
            };
    }

    public void Error(string title, string message, BaseEdit? field = null, string? linkName = null, string? linkText = null)
    {
        Clear();
        _stripe = Theme.Danger;
        Show($"<b>⚠  {Esc(title)}</b><br>{Esc(message)}" + (linkName != null ? $"<br><href={linkName}><b>{Esc(linkText!)} →</b></href>" : ""),
            Color.FromArgb(253, 236, 236), Color.FromArgb(140, 28, 28));
        if (field != null)
        {
            _errors.SetError(field, message, DevExpress.XtraEditors.DXErrorProvider.ErrorType.Critical);
            _marked.Add(field);
            field.Focus();
            if (field is TextEdit te) te.SelectAll();
        }
    }

    public void Success(string title, string message)
    {
        Clear();
        _stripe = Theme.Success;
        Show($"<b>✔  {Esc(title)}</b><br>{Esc(message)}", Color.FromArgb(230, 246, 236), Color.FromArgb(18, 98, 48));
    }

    public void Clear()
    {
        foreach (var f in _marked) _errors.SetError(f, "");
        _marked.Clear();
        Hide();
    }

    private void Show(string html, Color back, Color fore)
    {
        _box.Text = html;
        _box.Appearance.BackColor = back;
        _box.Appearance.ForeColor = fore;
        if (_item != null) _item.Visibility = LayoutVisibility.Always;
        _box.Invalidate();
    }

    private void Hide()
    {
        if (_item != null) _item.Visibility = LayoutVisibility.Never;
    }

    private static string Esc(string s) => s.Replace("<", "&lt;").Replace(">", "&gt;");
}

/// <summary>
/// Şifre yazılırken kuralları canlı gösteren satır: "● 6+ karakter  ● harf  ● rakam".
/// Karşılanan kural yeşil ✔, karşılanmayan gri olur. İsteğe bağlı olarak tekrar alanıyla eşleşmeyi de gösterir.
/// </summary>
public sealed class PasswordHint
{
    public LabelControl Label { get; } = new() { AllowHtmlString = true, AutoSizeMode = LabelAutoSizeMode.Vertical };

    public PasswordHint(TextEdit password, TextEdit? repeat = null)
    {
        Label.Padding = Theme.Px(2, 0, 0, 4);
        void Update()
        {
            var (len, letter, digit) = AuthService.PasswordRules(password.Text);
            string Rule(bool ok, string text) =>
                ok ? $"<color={Theme.Hex(Theme.Success)}>✔ {text}</color>" : $"<color={Theme.Hex(Theme.Muted)}>○ {text}</color>";
            var line = $"{Rule(len, "6+ karakter")}   {Rule(letter, "Harf")}   {Rule(digit, "Rakam")}";
            if (repeat != null && repeat.Text.Length > 0)
                line += password.Text == repeat.Text
                    ? $"   <color={Theme.Hex(Theme.Success)}>✔ Eşleşiyor</color>"
                    : $"   <color={Theme.Hex(Theme.Danger)}>✖ Eşleşmiyor</color>";
            Label.Text = line;
        }
        password.EditValueChanged += (_, _) => Update();
        if (repeat != null) repeat.EditValueChanged += (_, _) => Update();
        Update();
    }

    /// <summary>İpucunu verilen alanın hemen altına yerleştirir.</summary>
    public void AddBelow(LayoutControl lc, LayoutControlItem field)
    {
        var item = new LayoutControlItem(lc, Label) { TextVisible = false };
        item.Move(field, InsertType.Bottom);
    }
}
