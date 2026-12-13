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

    public static SvgImage Settings => Svg(
        "<circle cx='16' cy='16' r='9' fill='none' stroke='#5F6368' stroke-width='5' stroke-dasharray='4 3'/>" +
        "<circle cx='16' cy='16' r='6' fill='#5F6368'/><circle cx='16' cy='16' r='2.5' fill='#fff'/>");
}
