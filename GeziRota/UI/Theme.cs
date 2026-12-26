using System.Globalization;
using System.Text.RegularExpressions;
using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;

namespace GeziRota.UI;

/// <summary>
/// Uygulamanın renk paleti ve yazı tipleri. Tüm ekranlar renkleri buradan alır;
/// böylece tasarım tek yerden değiştirilebilir.
/// </summary>
public static class Theme
{
    // Ana renk: deniz turkuazı (başlıklar, seçili menü, birincil düğmeler)
    public static readonly Color Primary = Color.FromArgb(10, 126, 140);
    public static readonly Color PrimaryDark = Color.FromArgb(9, 72, 84);
    public static readonly Color PrimaryLight = Color.FromArgb(224, 244, 246);

    // Vurgu: mercan (satın al / rezerve et gibi asıl eylemler)
    public static readonly Color Accent = Color.FromArgb(226, 87, 52);

    // Zemin ve yazı
    public static readonly Color Background = Color.FromArgb(244, 246, 248);
    public static readonly Color Surface = Color.White;
    public static readonly Color Border = Color.FromArgb(226, 231, 236);
    public static readonly Color Text = Color.FromArgb(28, 37, 46);
    public static readonly Color Muted = Color.FromArgb(104, 114, 125);

    // Durum renkleri
    public static readonly Color Success = Color.FromArgb(22, 128, 61);
    public static readonly Color Danger = Color.FromArgb(200, 40, 40);
    public static readonly Color WarningBack = Color.FromArgb(255, 246, 219);
    public static readonly Color WarningText = Color.FromArgb(122, 82, 0);

    public const string FontName = "Segoe UI";

    /// <summary>Ekran ölçeği (%100 = 96). Boyutlar ölçeğe göre büyütülür.</summary>
    public static float Dpi { get; private set; } = 96f;

    /// <summary>
    /// Uygulamanın kendi yakınlaştırması. Ekranlar 1536×816'lık alana göre tasarlandı (1920×1080, %125);
    /// daha küçük ya da büyük ekranda her şey aynı oranda küçülüp büyür, yerleşim değişmez.
    /// </summary>
    public static float Zoom { get; private set; } = 1f;

    private const float DesignWidth = 1536, DesignHeight = 816, MinScale = 0.85f, MaxZoom = 1.25f;

    /// <summary>Çalışma alanına (piksel) ve Windows ölçeğine uygun yakınlaştırma.</summary>
    public static float ZoomFor(Size workArea, float dpi)
    {
        float windows = dpi / 96f;
        var zoom = Math.Min(workArea.Width / windows / DesignWidth, workArea.Height / windows / DesignHeight);
        // Yazı, %100 ölçekteki boyunun %85'inden küçük olmasın
        return Math.Abs(zoom - 1) < 0.03f ? 1f : Math.Clamp(zoom, MinScale / windows, MaxZoom);
    }

    /// <summary>Tasarımdaki piksel değerini bu ekranın ölçeğine çevirir.</summary>
    public static int Px(int value) => (int)Math.Round(value * Dpi / 96f * Zoom);

    /// <summary>Windows ölçeğini DevExpress'in kendisi uyguladığı boyutlar için (LayoutControl, simge).</summary>
    public static Size Scaled(int width, int height) => new((int)Math.Round(width * Zoom), (int)Math.Round(height * Zoom));

    public static Font Font(float size, FontStyle style = FontStyle.Regular) => new(FontName, size * Zoom, style);

    /// <summary>HTML şablonlarının CSS'indeki px ve pt değerlerini yakınlaştırır (ince çizgiler aynı kalır).</summary>
    public static string Css(string css) => Zoom == 1f ? css : Regex.Replace(css, @"(\d+(?:\.\d+)?)(px|pt)\b", m =>
    {
        var value = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        return value <= 2 ? m.Value : (value * Zoom).ToString("0.##", CultureInfo.InvariantCulture) + m.Groups[2].Value;
    });

    public static Padding Px(int left, int top, int right, int bottom) => new(Px(left), Px(top), Px(right), Px(bottom));

    /// <summary>CSS ve HTML şablonlarında kullanmak için #RRGGBB biçimi.</summary>
    public static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    /// <summary>Program başlarken bir kez çağrılır: ekran ölçeği, tema ve yazı tipi.</summary>
    /// <param name="workArea">Çalışma alanı (piksel); verilmezse ana ekranınki.</param>
    public static void Apply(Size? workArea = null)
    {
        DevExpress.Skins.SkinManager.EnableFormSkins();
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) Dpi = g.DpiX;
        Zoom = ZoomFor(workArea ?? Screen.PrimaryScreen!.WorkingArea.Size, Dpi);
        WindowsFormsSettings.DefaultFont = Font(10f);
        WindowsFormsSettings.DefaultMenuFont = Font(10f);
        UserLookAndFeel.Default.SetSkinStyle(SkinStyle.WXI);
    }

    /// <summary>Bir denetimin zemin rengini temanın üstüne yazar.</summary>
    public static T Back<T>(T control, Color color) where T : Control
    {
        switch (control)
        {
            case PanelControl p:
                p.Appearance.BackColor = color;
                p.Appearance.Options.UseBackColor = true;
                break;
            case XtraUserControl u:
                u.Appearance.BackColor = color;
                u.Appearance.Options.UseBackColor = true;
                break;
            default:
                control.BackColor = color;
                break;
        }
        return control;
    }
}
