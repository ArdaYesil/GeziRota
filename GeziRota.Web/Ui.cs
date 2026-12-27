using GeziRota.Models;
using Markdig;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GeziRota.Web;

/// <summary>Sayfaların ortak tabanı: oturum, bir kez gösterilen bilgi mesajı ve giriş zorunluluğu.</summary>
public abstract class WebPage(WebSession session) : PageModel
{
    public WebSession Session { get; } = session;
    public string? Error { get; protected set; }

    /// <summary>Bir sonraki sayfada bir kez gösterilir.</summary>
    protected void Say(string message) => TempData["bilgi"] = message;

    protected string Here => Request.Path + Request.QueryString;
    protected IActionResult ToLogin() => Redirect("/giris?donusAdresi=" + Uri.EscapeDataString(HttpMethods.IsGet(Request.Method) ? Here : Request.Path));
    protected IActionResult ToVerify() => Redirect("/dogrula?donusAdresi=" + Uri.EscapeDataString(Here));
    /// <summary>Yalnızca site içindeki bir adrese döner.</summary>
    protected IActionResult Back(string? url) => Redirect(Url.IsLocalUrl(url) ? url! : "/");
}

/// <summary>Biçimlendirme ve simgeler.</summary>
public static class Ui
{
    private static readonly MarkdownPipeline Markdown = new MarkdownPipelineBuilder().DisableHtml().UseSoftlineBreakAsHardlineBreak().Build();
    public static string ToHtml(string markdown) => Markdig.Markdown.ToHtml(markdown, Markdown);

    public static string Money(decimal v) => v == Math.Truncate(v) ? $"{v:#,##0} ₺" : $"{v:#,##0.00} ₺";
    public static string Iso(DateTime d) => d.ToString("yyyy-MM-dd");
    /// <summary>Varış ertesi güne kalıyorsa "+1".</summary>
    public static string NextDay(DateTime from, DateTime to) => (to.Date - from.Date).Days is > 0 and var n ? $"+{n}" : "";

    public static readonly string[] Modes = ["Uçak", "Otobüs", "Tren"];

    public static readonly (string Key, string Label)[] Interests =
    [
        ("deniz", "Deniz ve plaj"), ("tarih", "Tarih"), ("doğa", "Doğa"), ("kültür", "Kültür ve sanat"), ("gastronomi", "Yeme içme"),
        ("gece", "Gece hayatı"), ("kayak", "Kayak ve kış"), ("macera", "Macera"), ("alışveriş", "Alışveriş"), ("sakin", "Sakinlik")
    ];

    public static string ModeIcon(string type) => type switch { "Uçak" => "ucak", "Tren" => "tren", "Otobüs" => "otobus", _ => "otel" };

    private static readonly Dictionary<string, string> Paths = new()
    {
        ["ucak"] = "M10.2 13.8 3 11.5l1.4-1.4 6.6.5 4.6-4.7c.9-.9 2.6-1.4 3.3-.8.6.7.1 2.4-.8 3.3L13.4 13l.5 6.6-1.4 1.4-2.3-7.2Zm0 0-3.4 3.4M4.6 17l2.4.4.4 2.4",
        ["otobus"] = "M5 17V6.5C5 5 6.5 4 12 4s7 1 7 2.500V17M5 17h14M5 17v2.500M19 17v2.500M5 11.500h14M8 14.300h.01M16 14.300h.01",
        ["tren"] = "M6 5.500C6 4 8 3.500 12 3.500S18 4 18 5.500V15a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2V5.500ZM6 11h12M9 14h.01M15 14h.01M8.500 17 6 20.500M15.500 17l2.500 3.500",
        ["otel"] = "M3.500 19V6M3.500 15.500h17M20.500 19v-6a2.500 2.500 0 0 0-2.500-2.500h-7v5M7.300 12.300a1.600 1.600 0 1 0 0-3.200 1.600 1.600 0 0 0 0 3.200Z",
        ["kesfet"] = "M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18ZM15.500 8.500l-2 5-5 2 2-5 5-2Z",
        ["sohbet"] = "M4 5.500h16v11H10l-4 3.500v-3.500H4v-11ZM8 9.500h8M8 12.500h5",
        ["kisi"] = "M12 11.500a3.700 3.700 0 1 0 0-7.400 3.700 3.700 0 0 0 0 7.400ZM4.500 20c.8-3.500 3.700-5.300 7.500-5.300s6.700 1.800 7.500 5.300",
        ["ok"] = "M5 12h14M13 6l6 6-6 6",
        ["degis"] = "M4 9h15M15 5l4 4-4 4M20 15H5M9 11l-4 4 4 4",
        ["konum"] = "M12 21c-4-4.500-6.500-7.700-6.500-11a6.500 6.500 0 0 1 13 0c0 3.300-2.500 6.500-6.500 11ZM12 12.300a2.300 2.300 0 1 0 0-4.600 2.300 2.300 0 0 0 0 4.600Z",
        ["menu"] = "M4 7h16M4 12h16M4 17h16",
        ["tik"] = "M5 12.500l4.500 4.500L19 7.500"
    };

    public static IHtmlContent Icon(string name) =>
        new HtmlString($"<svg class=\"i\" viewBox=\"0 0 24 24\" aria-hidden=\"true\"><path d=\"{Paths[name]}\"/></svg>");

    /// <summary>Türkiye haritasındaki yeri (1000 × 430'luk çizim alanında).</summary>
    public static (double x, double y) MapPoint(City c) => (Math.Round((c.Lon - 25.6) / 19.6 * 1000, 1), Math.Round((42.3 - c.Lat) / 6.6 * 430, 1));

    /// <summary>Türkiye'nin sınırı (Anadolu, Trakya, Gökçeada) ve Van Gölü; <see cref="MapPoint"/> ile aynı ölçekte, sadeleştirilmiş çizim.</summary>
    public const string MapLand = "M181 70 205 73 237 73 260 77 282 79 296 66 316 55 328 48 346 36 378 26 416 21 446 23 464 23 477 13 490 18 484 24 490 33 508 43 529 37 533 46 548 66 564 60 582 68 596 76 607 82 617 76 627 85 653 90 674 84 684 82 705 78 720 84 748 87 761 83 780 73 802 62 814 51 827 56 839 52 861 56 867 47 879 47 898 64 911 77 925 78 926 102 917 117 921 142 939 149 954 147 967 156 980 169 980 174 963 169 959 188 942 190 949 208 954 225 955 254 963 259 950 287 970 298 968 317 980 324 978 334 957 343 951 336 936 331 913 329 893 321 877 321 855 338 846 326 821 340 796 341 769 339 737 356 709 364 681 365 653 352 634 357 602 368 587 368 564 357 559 378 565 395 551 397 549 410 538 422 527 416 529 405 519 390 539 372 540 355 532 351 520 360 511 373 499 374 473 364 461 358 444 371 433 391 422 390 413 401 394 401 367 409 342 394 327 375 295 361 260 353 254 360 254 375 245 396 224 397 206 398 188 394 179 375 179 368 169 362 153 358 137 356 127 364 122 373 126 360 107 364 90 366 107 359 125 357 139 343 121 344 93 344 84 345 86 337 102 329 92 322 83 322 80 309 72 301 84 296 85 281 64 278 60 268 48 272 35 263 39 251 39 237 47 240 54 259 60 255 78 252 64 246 58 236 69 228 68 220 65 210 56 195 68 181 65 177 51 180 23 184 28 155 31 149 41 140 42 136 55 127 77 121 87 123 97 129 108 128 106 119 122 117 121 127 140 124 167 126 180 122 162 115 187 107 214 104 220 101 199 98 189 98 174 86 176 80Z" +
        "M179 69 157 62 137 53 128 44 124 27 124 21 101 19 99 14 85 13 69 20 51 22 49 26 39 38 51 46 53 62 37 70 37 89 22 102 27 110 56 108 62 111 46 121 32 129 30 147 39 138 55 123 77 110 97 87 120 87 135 80 152 85 164 87 172 84 177 76ZM4 141 10 136 21 137 19 141 10 144Z";
    public const string MapLake = "M853 251 858 240 865 231 885 223 903 215 909 220 905 235 902 253 888 259 867 257Z";

    public static string Num(double v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
