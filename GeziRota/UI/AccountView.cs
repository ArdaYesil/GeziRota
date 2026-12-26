using System.Text;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraLayout;
using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>
/// Hesabım: profil kartı, gezi özeti (yaklaşan sefer, rezervasyon, plan, harcama),
/// sıradaki sefer ve aynı sayfada bilgi / şifre güncelleme.
/// </summary>
public class AccountView : AccountViewBase
{
    private readonly HtmlContentControl _summary = new() { Dock = DockStyle.Top };
    private readonly TextEdit _name = new();
    private readonly TextEdit _email = new();
    private readonly LabelControl _mailState = new() { AllowHtmlString = true, AutoSizeMode = LabelAutoSizeMode.Vertical };
    private readonly TextEdit _code = new();
    private readonly SimpleButton _saveProfile;
    private LayoutControlItem _codeItem = null!;
    private string? _codeFor;   // kod gönderilen adres; kod beklenmiyorsa null
    private bool _sending;
    private readonly TextEdit _current = new();
    private readonly TextEdit _new = new();
    private readonly TextEdit _new2 = new();
    private readonly FormFeedback _profileFeedback = new();
    private readonly FormFeedback _passFeedback = new();

    public AccountView() : base("👤 Hesabım", "Profil bilgilerin, gezi özetin ve şifren.")
    {
        _summary.Height = Theme.Px(208);
        _summary.BackColor = Theme.Background;
        _summary.HtmlTemplate.Styles = Theme.Css(Css);
        _summary.ElementMouseClick += (_, e) =>
        {
            for (var el = e.Element; el != null; el = el.ParentElement)
                if (el.Id.StartsWith("go-")) { (FindForm() as MainForm)?.Navigate(el.Id[3..]); return; }
        };

        foreach (var t in new[] { _current, _new, _new2 }) t.Properties.UseSystemPasswordChar = true;
        _new.Properties.NullValuePrompt = "En az 6 karakter, harf + rakam";
        _new2.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) ChangePassword(); };

        _profileFeedback.Watch(_name, _email, _code);
        _passFeedback.Watch(_current, _new, _new2);
        var profile = FormCard("📝 Bilgilerim", "Adın ve e-posta adresin.", _profileFeedback,
            _saveProfile = Ui.Button("Bilgileri Kaydet", (_, _) => SaveProfile(), true), null,
            ("Ad Soyad", _name), ("E-posta", _email), ("E-posta doğrulaması", _mailState), ("E-postana gelen 6 haneli kod", _code));
        _codeItem = ((LayoutControl)_code.Parent!).GetItemByControl(_code);
        _code.Properties.MaxLength = 10;
        _code.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) SaveProfile(); };
        _email.EditValueChanged += (_, _) => { if (_codeFor != null && _email.Text.Trim() != _codeFor) CodeStep(null); };
        _mailState.HyperlinkClick += (_, _) => SendCode(resend: _codeFor != null);
        CodeStep(null);
        var password = FormCard("🔑 Şifre Değiştir", "Güvenliğin için şifreni ara sıra değiştir.", _passFeedback,
            Ui.Button("Şifreyi Değiştir", (_, _) => ChangePassword(), true), new PasswordHint(_new, _new2),
            ("Mevcut şifre", _current), ("Yeni şifre", _new), ("Yeni şifre (tekrar)", _new2));

        Content.Controls.Add(SideBySide(profile, password));
        Content.Controls.Add(_summary);
    }

    /// <summary>İki form kartı yan yana, eşit genişlikte.</summary>
    internal static Control SideBySide(Control left, Control right)
    {
        var forms = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Theme.Background, Padding = Theme.Px(0, 14, 0, 0) };
        forms.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        forms.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        forms.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.Margin = Theme.Px(0, 0, 8, 0);
        right.Margin = Theme.Px(8, 0, 0, 0);
        forms.Controls.Add(left, 0, 0);
        forms.Controls.Add(right, 1, 0);
        return forms;
    }

    /// <summary>Başlıklı, beyaz bir form kartı: alanlar alt alta, en altta düğme.</summary>
    internal static Control FormCard(string title, string subtitle, FormFeedback feedback, SimpleButton button, PasswordHint? hint,
        params (string caption, Control editor)[] fields)
    {
        var lc = new LayoutControl { Dock = DockStyle.Fill };
        lc.Root.GroupBordersVisible = false;
        LayoutControlItem? last = null;
        foreach (var (caption, editor) in fields)
        {
            last = lc.Root.AddItem(caption, editor);
            last.TextLocation = DevExpress.Utils.Locations.Top;
        }
        if (hint != null && last != null) hint.AddBelow(lc, last);
        feedback.Attach(lc);   // uyarı / başarı kutusu düğmenin hemen üstünde
        var bi = lc.Root.AddItem("", button);
        bi.TextVisible = false;
        bi.SizeConstraintsType = SizeConstraintsType.Custom;
        bi.MinSize = Theme.Scaled(100, 40);
        bi.MaxSize = Theme.Scaled(0, 40);
        lc.Root.AddItem(new EmptySpaceItem());

        var head = new PanelControl { Dock = DockStyle.Top, Height = Theme.Px(62), BorderStyle = BorderStyles.NoBorder, Padding = Theme.Px(14, 12, 14, 0) };
        Theme.Back(head, Theme.Surface);
        var sub = new LabelControl { Text = subtitle, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = Theme.Px(20) };
        sub.Appearance.ForeColor = Theme.Muted;
        sub.Appearance.Options.UseForeColor = true;
        var t = new LabelControl { Text = title, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = Theme.Px(26) };
        t.Appearance.Font = Theme.Font(12f, FontStyle.Bold);
        t.Appearance.ForeColor = Theme.Text;
        t.Appearance.Options.UseFont = t.Appearance.Options.UseForeColor = true;
        head.Controls.Add(sub);
        head.Controls.Add(t);

        var body = new PanelControl { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder };
        Theme.Back(body, Theme.Surface);
        body.Controls.Add(lc);
        body.Controls.Add(head);
        var card = Ui.Card(body, Padding.Empty);
        card.Dock = DockStyle.Fill;
        return card;
    }

    protected override void LoadData(int userId)
    {
        var user = AppServices.Auth.CurrentUser!;
        _name.Text = user.FullName;
        _email.Text = user.Email;
        _current.Text = _new.Text = _new2.Text = "";
        CodeStep(null);
        // Sayfa her açıldığında ve her girişte önceki işlemin mesajı kalksın
        _profileFeedback.Clear();
        _passFeedback.Clear();

        var bookings = AppServices.Bookings.GetByUser(userId);
        var plans = AppServices.Plans.GetByUser(userId);
        RenderSummary(user, bookings, plans.Count);
    }

    private static string H(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    /// <summary>"Arda Yeşil" → "AY"</summary>
    private static string Initials(string name) =>
        string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpper(p[0])));

    private void RenderSummary(User user, List<Booking> bookings, int planCount)
    {
        var upcoming = bookings.Where(b => b.IsTicket && b.IsUpcoming).OrderBy(b => b.StartDate).ToList();
        var active = bookings.Count(b => !b.IsCancelled);
        var spent = bookings.Where(b => !b.IsCancelled).Sum(b => b.TotalPrice);

        string Stat(string value, string label, string link) =>
            $"<div class='stat' id='go-{link}'><div class='num'>{value}</div><div class='lbl'>{label}</div></div>";

        var sb = new StringBuilder("<div class='wrap'><div class='top'>");
        sb.Append("<div class='profile'>")
          .Append($"<div class='avatar'>{H(Initials(user.FullName))}</div>")
          .Append($"<div class='who'><div class='name'>{H(user.FullName)}</div><div class='mail'>{H(user.Email)}</div>")
          .Append("<div class='member'>✔ BiletRota üyesi</div></div></div>");
        sb.Append("<div class='stats'>")
          .Append(Stat(upcoming.Count.ToString(), "Yaklaşan sefer", "mytrips"))
          .Append(Stat(active.ToString(), "Rezervasyon", "bookings"))
          .Append(Stat(planCount.ToString(), "Gezi planı", "plans"))
          .Append(Stat($"{spent:#,##0} ₺", "Toplam harcama", "bookings"))
          .Append("</div></div>");

        if (upcoming.FirstOrDefault() is { } next)
            sb.Append("<div class='next' id='go-mytrips'>")
              .Append($"<div class='nexticon'>{next.Icon}</div><div class='nextmain'><div class='nextlbl'>Sıradaki seferin · {MyTripsView.Countdown(next.StartDate)}</div>")
              .Append($"<div class='nextroute'>{H(next.FromCity)} → {H(next.ToCity)}  <span class='nextwhen'>{next.StartDate:dd MMMM dddd, HH:mm} · {H(next.Company)} {H(next.TripCode)}</span></div></div>")
              .Append("<div class='nextgo'>Seferlerim →</div></div>");
        else
            sb.Append("<div class='next empty' id='go-discover'><div class='nexticon'>🧭</div><div class='nextmain'>")
              .Append("<div class='nextlbl'>Yaklaşan bir seferin yok</div><div class='nextroute'>Yeni bir gezi planlayalım mı?</div></div>")
              .Append("<div class='nextgo'>Keşfet →</div></div>");
        sb.Append("</div>");
        _summary.HtmlTemplate.Template = sb.ToString();
    }

    private void SaveProfile()
    {
        _profileFeedback.Clear();
        if (_sending) return;
        var confirming = _codeFor != null;
        if (AppServices.Auth.UpdateProfile(_name.Text, _email.Text, out var error, confirming ? _code.Text : null))
        {
            // Oturum bilgisi değişince sayfa yeniden yüklenir ve kod adımı kapanır
            if (confirming) _profileFeedback.Success("E-posta adresin doğrulandı", "Şifreni unutursan yenileme kodu bu adrese gelecek.");
            else _profileFeedback.Success("Bilgilerin güncellendi", "Yeni adın ve e-posta adresin kaydedildi.");
            return;
        }
        // Yeni adres, oraya gönderilen kodla onaylanır
        if (!confirming && AppServices.Auth.LastErrorField == AuthField.Code) { SendCode(resend: false); return; }
        switch (AppServices.Auth.LastErrorField)
        {
            case AuthField.Code: _profileFeedback.Error("Kod onaylanmadı", error); break;
            case AuthField.Name: _profileFeedback.Error("Ad soyad eksik", error); break;
            case AuthField.EmailTaken:
                _profileFeedback.Error("Bu e-posta başka bir hesapta", "Bu adres başka bir kullanıcıya ait. Farklı bir e-posta yaz."); break;
            case AuthField.Email: _profileFeedback.Error("E-posta adresini kontrol et", error); break;
            default: _profileFeedback.Error("Kaydedilemedi", error); break;
        }
    }

    /// <summary>Kod adımını açar (adres verilirse) ya da kapatır (null).</summary>
    private void CodeStep(string? address)
    {
        _codeFor = address;
        _code.Text = "";
        _codeItem.Visibility = address != null ? DevExpress.XtraLayout.Utils.LayoutVisibility.Always : DevExpress.XtraLayout.Utils.LayoutVisibility.Never;
        _saveProfile.Text = address != null ? "Kodu Onayla ve Kaydet" : "Bilgileri Kaydet";
        string Colored(Color c, string text) => $"<color={Theme.Hex(c)}>{text}</color>";
        var state = AppServices.Auth.CurrentUser?.EmailState;
        _mailState.Text = address != null ? "Kod gelmedi mi?  <href=send>Yeni kod gönder</href>"
            : state == EmailState.Verified ? Colored(Theme.Success, "✔ Doğrulandı")
            : state == EmailState.NoMail ? Colored(Theme.Success, "✔ Doğrulandı") + Colored(Theme.Muted, "   (örnek hesap, e-posta gönderilmez)")
            : AppServices.Auth.UsesEmailCodes ? Colored(Theme.Muted, "Henüz doğrulanmadı") + "   <href=send>Kod gönder</href>"
            : Colored(Theme.Muted, "Henüz doğrulanmadı");
    }

    private async void SendCode(bool resend)
    {
        if (_sending) return;
        _sending = true;
        _saveProfile.Enabled = false;
        _profileFeedback.Clear();
        var userId = AppServices.Auth.CurrentUser?.Id;
        var address = _email.Text.Trim();
        string? error;
        try { error = await AppServices.Auth.SendCodeAsync(CodePurpose.ConfirmEmail, address, resend); }
        finally { _sending = false; _saveProfile.Enabled = true; }
        if (IsDisposed || AppServices.Auth.CurrentUser?.Id != userId || _email.Text.Trim() != address) return;
        if (error != null) { _profileFeedback.Error("Kod gönderilemedi", error); return; }
        CodeStep(address);
        _profileFeedback.Success("Kod gönderildi", $"{address} adresine gelen 6 haneli kodu yaz. Görünmüyorsa spam klasörüne bak.");
        _code.Focus();
    }

    private void ChangePassword()
    {
        _passFeedback.Clear();
        if (_current.Text.Length == 0) { _passFeedback.Error("Şifre değiştirilemedi", "Önce mevcut şifreni yaz."); return; }
        if (_new.Text != _new2.Text)
        {
            _passFeedback.Error("Şifreler eşleşmiyor", "\"Yeni şifre\" ve \"Yeni şifre (tekrar)\" alanlarına aynı şifreyi yaz.");
            return;
        }
        if (!AppServices.Auth.ChangePassword(_current.Text, _new.Text, out var error))
        {
            switch (AppServices.Auth.LastErrorField)
            {
                case AuthField.CurrentPassword: _passFeedback.Error("Mevcut şifre yanlış", error); break;
                case AuthField.Password: _passFeedback.Error("Yeni şifre uygun değil", error); break;
                default: _passFeedback.Error("Şifre değiştirilemedi", error); break;
            }
            return;
        }
        _current.Text = _new.Text = _new2.Text = "";
        _passFeedback.Success("Şifren değiştirildi", "Bir sonraki girişte yeni şifreni kullan.");
    }

    private static string Css => $$"""
        .wrap { padding: 0; }
        .top { display: flex; flex-direction: row; }
        .profile { display: flex; flex-direction: row; align-items: center; width: 340px; margin-right: 14px; padding: 18px 20px;
                   border-radius: 10px; background-color: {{Theme.Hex(Theme.PrimaryDark)}}; }
        .avatar { width: 64px; height: 64px; border-radius: 32px; background-color: {{Theme.Hex(Theme.Accent)}}; color: white;
                  font-size: 20pt; font-weight: bold; display: flex; align-items: center; justify-content: center; }
        .who { margin-left: 16px; }
        .name { font-size: 15pt; font-weight: bold; color: white; }
        .mail { color: #BFE3E8; margin-top: 2px; }
        .member { margin-top: 8px; font-size: 9pt; color: #8FD4C0; }
        .stats { display: flex; flex-direction: row; flex-grow: 1; }
        .stat { flex-grow: 1; flex-basis: 0; min-width: 0; margin-right: 12px; padding: 16px 14px; border-radius: 10px;
                background-color: white; border: 1px solid {{Theme.Hex(Theme.Border)}}; }
        .stat:hover { border-color: {{Theme.Hex(Theme.Primary)}}; }
        .num { font-size: 16pt; font-weight: bold; white-space: nowrap; color: {{Theme.Hex(Theme.Primary)}}; }
        .lbl { margin-top: 2px; color: {{Theme.Hex(Theme.Muted)}}; }
        .next { display: flex; flex-direction: row; align-items: center; margin-top: 14px; margin-right: 12px; padding: 14px 18px;
                border-radius: 10px; background-color: {{Theme.Hex(Theme.PrimaryLight)}}; }
        .next:hover { background-color: #D2EEF1; }
        .nexticon { font-size: 20pt; width: 48px; }
        .nextmain { flex-grow: 1; }
        .nextlbl { font-size: 9pt; font-weight: bold; color: {{Theme.Hex(Theme.Primary)}}; }
        .nextroute { margin-top: 2px; font-size: 13pt; font-weight: bold; color: {{Theme.Hex(Theme.PrimaryDark)}}; }
        .nextwhen { font-size: 10pt; font-weight: normal; color: {{Theme.Hex(Theme.Text)}}; }
        .nextgo { font-weight: bold; color: {{Theme.Hex(Theme.Primary)}}; }
        """;
}
