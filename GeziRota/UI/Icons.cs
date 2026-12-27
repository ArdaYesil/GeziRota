using System.Text;
using DevExpress.Utils.Svg;

namespace GeziRota.UI;

/// <summary>Ribbon için uygulamanın kendi SVG simgeleri (dış dosya gerektirmez).</summary>
public static class Icons
{
    private static SvgImage Svg(string body) =>
        SvgImage.FromStream(new MemoryStream(Encoding.UTF8.GetBytes(
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 32 32\">{body}</svg>")));

    public static SvgImage Discover => Svg(
        "<path d='M16 3l3 8 8 3-8 3-3 8-3-8-8-3 8-3z' fill='#F4B400'/>" +
        "<path d='M26 21l1.2 3 3 1.2-3 1.2-1.2 3-1.2-3-3-1.2 3-1.2z' fill='#7B61FF'/>" +
        "<path d='M6 2l.9 2.1L9 5l-2.1.9L6 8l-.9-2.1L3 5l2.1-.9z' fill='#0078D4'/>");

    public static SvgImage Ticket => Svg(
        "<path d='M3 9h26v4a3 3 0 0 0 0 6v4H3v-4a3 3 0 0 0 0-6z' fill='#0078D4'/>" +
        "<path d='M20 9v14' stroke='#fff' stroke-width='1.5' stroke-dasharray='2 2'/>" +
        "<path d='M8 14h9M8 18h6' stroke='#fff' stroke-width='2'/>");

    public static SvgImage Hotel => Svg(
        "<rect x='5' y='5' width='22' height='24' rx='2' fill='#E8710A'/>" +
        "<g fill='#fff'><rect x='9' y='9' width='4' height='4'/><rect x='19' y='9' width='4' height='4'/>" +
        "<rect x='9' y='16' width='4' height='4'/><rect x='19' y='16' width='4' height='4'/>" +
        "<rect x='14' y='22' width='4' height='7'/></g>");

    public static SvgImage Assistant => Svg(
        "<path d='M4 6h24v15H13l-6 5v-5H4z' fill='#7B61FF'/>" +
        "<circle cx='11' cy='13.5' r='2' fill='#fff'/><circle cx='16' cy='13.5' r='2' fill='#fff'/><circle cx='21' cy='13.5' r='2' fill='#fff'/>");

    public static SvgImage Suitcase => Svg(
        "<rect x='4' y='10' width='24' height='17' rx='3' fill='#0F9D58'/>" +
        "<path d='M12 10V6h8v4' fill='none' stroke='#0F9D58' stroke-width='2.5'/>" +
        "<path d='M4 17h24' stroke='#fff' stroke-width='2'/>");

    public static SvgImage Map => Svg(
        "<path d='M3 7l8-3 10 3 8-3v21l-8 3-10-3-8 3z' fill='#34A853'/>" +
        "<path d='M11 4v21M21 7v21' stroke='#fff' stroke-width='1.5'/>" +
        "<circle cx='16' cy='14' r='3' fill='#EA4335'/>");

    public static SvgImage User => Svg(
        "<circle cx='16' cy='11' r='6' fill='#0078D4'/><path d='M5 28a11 9 0 0 1 22 0z' fill='#0078D4'/>");

    public static SvgImage Account => Svg(
        "<circle cx='16' cy='16' r='14' fill='#0A7E8C'/><circle cx='16' cy='12.5' r='5' fill='#fff'/>" +
        "<path d='M7.5 25a9.5 7.5 0 0 1 17 0' fill='#fff'/>");

    public static SvgImage MyTrips => Svg(
        "<rect x='3' y='8' width='26' height='17' rx='3' fill='#E25734'/>" +
        "<path d='M9 19l12-6M14 12l2 2' stroke='#fff' stroke-width='2' stroke-linecap='round'/>" +
        "<path d='M24 8v17' stroke='#fff' stroke-width='1.5' stroke-dasharray='2 2'/>");

    public static SvgImage Login => Svg(
        "<path d='M14 5h11a2 2 0 0 1 2 2v18a2 2 0 0 1-2 2H14' fill='none' stroke='#E8F4F6' stroke-width='2.5'/>" +
        "<path d='M4 16h14M13 10l6 6-6 6' fill='none' stroke='#F4B400' stroke-width='2.5' stroke-linecap='round'/>");

    public static SvgImage Register => Svg(
        "<circle cx='13' cy='11' r='5.5' fill='#E8F4F6'/><path d='M3 27a10 8 0 0 1 20 0z' fill='#E8F4F6'/>" +
        "<path d='M25 9v10M20 14h10' stroke='#34A853' stroke-width='3' stroke-linecap='round'/>");

    public static SvgImage Logout => Svg(
        "<path d='M18 5H7a2 2 0 0 0-2 2v18a2 2 0 0 0 2 2h11' fill='none' stroke='#E8F4F6' stroke-width='2.5'/>" +
        "<path d='M13 16h15M23 10l6 6-6 6' fill='none' stroke='#EA4335' stroke-width='2.5' stroke-linecap='round'/>");

    public static SvgImage Admin => Svg(
        "<path d='M16 3l11 4v8c0 7-5 12-11 14C10 27 5 22 5 15V7z' fill='#E25734'/>" +
        "<path d='M11 16l3.5 3.5L21 12' fill='none' stroke='#fff' stroke-width='2.8' stroke-linecap='round' stroke-linejoin='round'/>");

    public static SvgImage Database => Svg(
        "<path d='M16 3C9 3 4 5 4 8v16c0 3 5 5 12 5s12-2 12-5V8c0-3-5-5-12-5z' fill='#93C5FD'/><ellipse cx='16' cy='8' rx='12' ry='5' fill='#3B82F6'/>" +
        "<path d='M4 14c0 3 5 5 12 5s12-2 12-5M4 20c0 3 5 5 12 5s12-2 12-5' fill='none' stroke='#3B82F6' stroke-width='2'/>");

    public static SvgImage Mail => Svg(
        "<rect x='3' y='7' width='26' height='19' rx='3' fill='#0078D4'/>" +
        "<path d='M5 10l11 8 11-8' fill='none' stroke='#fff' stroke-width='2.4' stroke-linecap='round' stroke-linejoin='round'/>");

    public static SvgImage Settings => Svg(
        "<circle cx='16' cy='16' r='9' fill='none' stroke='#5F6368' stroke-width='5' stroke-dasharray='4 3'/>" +
        "<circle cx='16' cy='16' r='6' fill='#5F6368'/><circle cx='16' cy='16' r='2.5' fill='#fff'/>");
}
