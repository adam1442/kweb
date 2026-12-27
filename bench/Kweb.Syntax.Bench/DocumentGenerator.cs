using System.Globalization;
using System.Text;

namespace Kweb.Syntax.Bench;

/// <summary>Generates a deterministic, realistic HTML document of a requested size (articles, tables, lists, forms, bindings).</summary>
public static class DocumentGenerator
{
    public static string Generate(int minimumLength)
    {
        var sb = new StringBuilder(minimumLength + 4096);
        sb.Append("<!DOCTYPE html>\n<html lang=\"en\"><head><meta charset=\"utf-8\"><title>Generated &amp; benchmarked</title><style>body { margin: 0 } a > b { color: red }</style></head><body>\n");
        int i = 0;
        while (sb.Length < minimumLength)
        {
            Section(sb, i++);
        }

        sb.Append("</body></html>\n");
        return sb.ToString();
    }

    private static void Section(StringBuilder sb, int n)
    {
        string id = n.ToString(CultureInfo.InvariantCulture);
        sb.Append("<section id=\"s").Append(id).Append("\" class=\"card primary\" data-index=\"").Append(id).Append("\">\n");
        sb.Append("  <h2 class=title>Section ").Append(id).Append(" &mdash; caf&eacute; &#169; 2026</h2>\n");
        sb.Append("  <p>Lorem <b>ipsum</b> dolor <i>sit</i> amet, <a href=\"/items/").Append(id).Append("?a=1&amp;b=2\" title='Item {Model.Name}'>consectetur</a> adipiscing elit &lt; sed &gt; do. {Model.Items[").Append(id).Append("].Title}</p>\n");
        sb.Append("  <!-- generated comment ").Append(id).Append(" -->\n");
        sb.Append("  <ul>");
        for (int k = 0; k < 6; k++)
        {
            sb.Append("<li class=\"item\">Item ").Append(k.ToString(CultureInfo.InvariantCulture)).Append("<span>x</span></li>");
        }

        sb.Append("</ul>\n  <table class=\"grid\"><thead><tr><th>A<th>B<th>C</thead><tbody>");
        for (int r = 0; r < 4; r++)
        {
            sb.Append("<tr><td>").Append(r.ToString(CultureInfo.InvariantCulture)).Append("</td><td><em>cell</em></td><td>&nbsp;</td></tr>");
        }

        sb.Append("</tbody></table>\n  <form action=\"/save\" method=post><label for=n").Append(id).Append(">Name</label><input id=n").Append(id).Append(" name=name value=\"\" disabled><select><option>One<option selected>Two</select><button type=submit onclick={Save}>Save</button></form>\n");
        sb.Append("  <p>Mis<b>nested <i>formatting</b> text</i> and <img src=\"a.png\" alt=\"\"><br><my-widget size=\"large\"></my-widget></p>\n</section>\n");
    }
}
