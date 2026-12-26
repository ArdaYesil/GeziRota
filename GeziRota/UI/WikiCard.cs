using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>Seçilen gezilecek yerin fotoğrafı, kısa tanıtımı ve Vikipedi bağlantısı.</summary>
public sealed class WikiCard : PanelControl
{
    private readonly PictureEdit _photo = new() { Dock = DockStyle.Top, Height = Theme.Px(190), Visible = false };
    private readonly LabelControl _title = new() { Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.Vertical };
    private readonly MemoEdit _text = new() { Dock = DockStyle.Fill };
    private readonly SimpleButton _open;
    private CancellationTokenSource? _cts;
    private string _url = "";

    public WikiCard()
    {
        BorderStyle = BorderStyles.NoBorder;
        Padding = Theme.Px(14, 12, 14, 12);
        Theme.Back(this, Theme.Surface);

        _photo.Properties.SizeMode = PictureSizeMode.Zoom;
        _photo.Properties.ShowMenu = false;
        _photo.Properties.ReadOnly = true;
        _photo.Properties.BorderStyle = BorderStyles.NoBorder;
        _title.Appearance.Font = new Font(Theme.FontName, 13f, FontStyle.Bold);
        _title.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        _title.Appearance.Options.UseFont = _title.Appearance.Options.UseTextOptions = true;
        _title.Padding = Theme.Px(0, 8, 0, 6);
        _text.Properties.ReadOnly = true;
        _text.Properties.BorderStyle = BorderStyles.NoBorder;
        _text.Properties.ScrollBars = ScrollBars.Vertical;
        _text.Properties.AppearanceReadOnly.BackColor = Theme.Surface;
        _open = Ui.Button("Vikipedi'de Aç", (_, _) => Ui.OpenWeb(_url));
        _open.Dock = DockStyle.Bottom;
        _open.Height = Theme.Px(36);
        _open.Visible = false;

        Controls.Add(_text);
        Controls.Add(_open);
        Controls.Add(_title);
        Controls.Add(_photo);
    }

    public async Task ShowAsync(Place? place, City? city)
    {
        _cts?.Cancel();
        var cts = _cts = new CancellationTokenSource();
        if (city == null) { Set("", "", null, ""); return; }

        var name = place?.Name ?? city.Name;
        Set(name, "Tanıtım yükleniyor…", null, "");
        try
        {
            var info = place == null ? null : await AppServices.Wikipedia.GetAsync(place.Wiki, cts.Token);
            var note = "";
            if (info == null)
            {
                info = await AppServices.Wikipedia.GetCityAsync(city, cts.Token);
                if (place != null) note = $"Bu yerin Türkçe Vikipedi sayfası yok. {city.Name} hakkında:{Environment.NewLine}{Environment.NewLine}";
            }
            if (cts.IsCancellationRequested || IsDisposed) return;   // bu arada başka satır seçildi
            Set(name, info == null ? "Tanıtım bulunamadı." : note + info.Text, info?.Image, info?.PageUrl ?? "");
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            if (cts.IsCancellationRequested || IsDisposed) return;
            Set(name, "Tanıtım şu an alınamadı. İnternet bağlantını kontrol edip yeniden seç.", null, "");
        }
    }

    private void Set(string title, string text, byte[]? image, string url)
    {
        _title.Text = title;
        _text.Text = text;
        _url = url;
        _open.Visible = url != "";
        var old = _photo.Image;
        _photo.Image = Load(image);
        _photo.Visible = _photo.Image != null;
        old?.Dispose();
    }

    private static Image? Load(byte[]? data)
    {
        if (data == null) return null;
        try
        {
            using var stream = new MemoryStream(data);
            using var source = Image.FromStream(stream);
            return new Bitmap(source);
        }
        catch (ArgumentException) { return null; }   // desteklenmeyen resim biçimi
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _cts?.Cancel(); _photo.Image?.Dispose(); }
        base.Dispose(disposing);
    }
}
