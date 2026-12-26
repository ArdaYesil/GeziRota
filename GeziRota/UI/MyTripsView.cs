using System.Text;
using DevExpress.XtraEditors;
using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>
/// Seferlerim: kullanıcının aldığı uçak, otobüs ve tren biletleri kart olarak.
/// Yaklaşan seferler üstte (kaç gün kaldığıyla), geçmiş ve iptal edilenler altta.
/// </summary>
public class MyTripsView : AccountViewBase
{
    private readonly HtmlContentControl _html = new() { Dock = DockStyle.Fill };
    private List<Booking> _trips = new();

    public MyTripsView() : base("🎫 Seferlerim", "Aldığın uçak, otobüs ve tren biletleri. Yaklaşan bir seferi buradan iptal edebilirsin.")
    {
        _html.BackColor = Theme.Background;
        _html.HtmlTemplate.Styles = Theme.Css(Css);
        _html.ElementMouseClick += (_, e) =>
        {
            for (var el = e.Element; el != null; el = el.ParentElement)
            {
                if (el.Id.StartsWith("cancel-") && int.TryParse(el.Id[7..], out var id)) { Cancel(id); return; }
                if (el.Id.StartsWith("go-")) { (FindForm() as MainForm)?.Navigate(el.Id[3..]); return; }
            }
        };
        Content.Controls.Add(_html);
    }

    protected override void LoadData(int userId)
    {
        _trips = AppServices.Bookings.GetByUser(userId).Where(b => b.IsTicket).ToList();
        Render();
    }

    private static string H(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    /// <summary>Kalan süreyi okunur yazar: Bugün, Yarın, 5 gün sonra.</summary>
    public static string Countdown(DateTime start)
    {
        var days = (start.Date - DateTime.Today).Days;
        return days <= 0 ? "Bugün" : days == 1 ? "Yarın" : $"{days} gün sonra";
    }

    private void Render()
    {
        var upcoming = _trips.Where(t => t.IsUpcoming).OrderBy(t => t.StartDate).ToList();
        var past = _trips.Where(t => !t.IsUpcoming && !t.IsCancelled).OrderByDescending(t => t.StartDate).ToList();
        var cancelled = _trips.Where(t => t.IsCancelled).OrderByDescending(t => t.StartDate).ToList();

        var sb = new StringBuilder("<div class='page'>");
        sb.Append($"<div class='sect'>Yaklaşan seferler <span class='count'>{upcoming.Count}</span></div>");
        if (upcoming.Count == 0)
            sb.Append("<div class='empty'><div>🧭 Yaklaşan bir seferin yok.</div>" +
                      "<div class='links'><div class='link' id='go-tickets'>🎫 Bilet ara →</div>" +
                      "<div class='link' id='go-discover'>✨ Yapay zekâya yer önerdir →</div></div></div>");
        foreach (var t in upcoming) sb.Append(Card(t, "soon", Countdown(t.StartDate), canCancel: true));

        if (past.Count > 0)
        {
            sb.Append($"<div class='sect'>Geçmiş seferler <span class='count'>{past.Count}</span></div>");
            foreach (var t in past) sb.Append(Card(t, "done", "Tamamlandı", canCancel: false));
        }
        if (cancelled.Count > 0)
        {
            sb.Append($"<div class='sect'>İptal edilenler <span class='count'>{cancelled.Count}</span></div>");
            foreach (var t in cancelled) sb.Append(Card(t, "cancel", "İptal edildi", canCancel: false));
        }
        sb.Append("<div class='note'>Otel rezervasyonların \"Rezervasyonlarım\" sayfasında.</div></div>");
        _html.HtmlTemplate.Template = sb.ToString();
    }

    private static string Card(Booking t, string state, string badge, bool canCancel)
    {
        var arrive = t.EndDate is { } a ? (a.Date == t.StartDate.Date ? $"{a:HH:mm}" : $"{a:dd MMM HH:mm}") : "";
        var seats = t.Seats != "" ? $" · Koltuk {H(t.Seats)}" : "";
        return
            $"<div class='card {state}'>" +
            $"<div class='icon'>{t.Icon}</div>" +
            "<div class='main'>" +
            $"<div class='route'>{H(t.FromCity)} → {H(t.ToCity)}</div>" +
            $"<div class='when'>{t.StartDate:dd MMMM yyyy dddd} · {t.StartDate:HH:mm} → {arrive}</div>" +
            $"<div class='meta'>{H(t.TripType)} · {H(t.Company)} {H(t.TripCode)}{seats} · {t.People} kişi</div>" +
            "</div>" +
            "<div class='side'>" +
            $"<div class='badge {state}'>{badge}</div>" +
            $"<div class='price'>{t.TotalPrice:#,##0} ₺</div>" +
            $"<div class='pnr'>PNR {H(t.Pnr)}</div>" +
            (canCancel ? $"<div class='cancelLink' id='cancel-{t.Id}'>İptal et</div>" : "") +
            "</div></div>";
    }

    private void Cancel(int bookingId)
    {
        var b = _trips.FirstOrDefault(t => t.Id == bookingId);
        if (b == null || !b.IsUpcoming) return;
        if (XtraMessageBox.Show(FindForm(), $"{b.FromCity} → {b.ToCity} ({b.StartDate:dd.MM.yyyy HH:mm}) seferi iptal edilsin mi?\nPNR: {b.Pnr}",
                "Seferi İptal Et", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        AppServices.Bookings.Cancel(AppServices.Auth.CurrentUser!.Id, b.Id);
        LoadData(AppServices.Auth.CurrentUser.Id);
    }

    private static string Css => $$"""
        .page { padding: 0 4px 16px 0; }
        .sect { font-size: 12pt; font-weight: bold; color: {{Theme.Hex(Theme.Text)}}; margin: 6px 0 10px 0; }
        .count { font-size: 9pt; padding: 1px 8px; border-radius: 9px; background-color: {{Theme.Hex(Theme.PrimaryLight)}}; color: {{Theme.Hex(Theme.Primary)}}; }
        .card { display: flex; flex-direction: row; align-items: center; margin-bottom: 10px; padding: 14px 18px;
                background-color: white; border: 1px solid {{Theme.Hex(Theme.Border)}}; border-radius: 10px; }
        .card.soon { border-left: 4px solid {{Theme.Hex(Theme.Primary)}}; }
        .card.done { background-color: #FAFBFC; }
        .card.cancel { background-color: #FAFBFC; }
        .icon { font-size: 22pt; width: 54px; }
        .main { flex-grow: 1; }
        .route { font-size: 14pt; font-weight: bold; color: {{Theme.Hex(Theme.Text)}}; }
        .card.done .route, .card.cancel .route { color: {{Theme.Hex(Theme.Muted)}}; }
        .when { margin-top: 3px; color: {{Theme.Hex(Theme.Text)}}; }
        .meta { margin-top: 3px; color: {{Theme.Hex(Theme.Muted)}}; }
        .side { display: flex; flex-direction: column; align-items: flex-end; margin-left: 16px; }
        .badge { padding: 3px 10px; border-radius: 10px; font-size: 9pt; font-weight: bold; }
        .badge.soon { background-color: {{Theme.Hex(Theme.PrimaryLight)}}; color: {{Theme.Hex(Theme.PrimaryDark)}}; }
        .badge.done { background-color: #EEF1F4; color: {{Theme.Hex(Theme.Muted)}}; }
        .badge.cancel { background-color: #FBE1E1; color: {{Theme.Hex(Theme.Danger)}}; }
        .price { margin-top: 6px; font-size: 13pt; font-weight: bold; color: {{Theme.Hex(Theme.Text)}}; }
        .pnr { margin-top: 2px; font-size: 9pt; color: {{Theme.Hex(Theme.Muted)}}; }
        .cancelLink { margin-top: 6px; font-weight: bold; color: {{Theme.Hex(Theme.Danger)}}; cursor: pointer; }
        .cancelLink:hover { text-decoration: underline; }
        .empty { padding: 18px 20px; margin-bottom: 12px; border: 1px dashed #C9D2DA; border-radius: 10px;
                 background-color: white; color: {{Theme.Hex(Theme.Muted)}}; }
        .links { display: flex; flex-direction: row; margin-top: 10px; }
        .link { margin-right: 18px; font-weight: bold; color: {{Theme.Hex(Theme.Primary)}}; cursor: pointer; }
        .link:hover { text-decoration: underline; }
        .note { margin-top: 8px; font-size: 9pt; color: {{Theme.Hex(Theme.Muted)}}; }
        """;
}
