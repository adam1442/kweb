namespace Kweb.Syntax.Html;

internal static partial class HtmlForeignTables
{
    private static readonly Dictionary<string, string> SvgTags = ToMap(SvgTagNames);
    private static readonly Dictionary<string, string> SvgAttributes = ToMap(SvgAttributeNames);
    private static readonly Dictionary<string, string> MathAttributes = ToMap(MathMlAttributeNames);
    private static readonly Dictionary<string, (string Prefix, string Local, HtmlNamespace Namespace)> Foreign = BuildForeign();

    internal static string AdjustSvgTagName(string name) => SvgTags.TryGetValue(name, out string? adjusted) ? adjusted : name;

    internal static void AdjustAttributes(List<HtmlAttributeToken>? attributes, HtmlNamespace elementNamespace)
    {
        if (attributes is null)
        {
            return;
        }

        foreach (HtmlAttributeToken attribute in attributes)
        {
            Dictionary<string, string>? map = elementNamespace switch
            {
                HtmlNamespace.Svg => SvgAttributes,
                HtmlNamespace.MathMl => MathAttributes,
                _ => null,
            };
            if (map is not null && map.TryGetValue(attribute.Name, out string? adjusted))
            {
                attribute.Name = adjusted;
            }

            if (Foreign.TryGetValue(attribute.Name, out (string Prefix, string Local, HtmlNamespace Namespace) f))
            {
                attribute.Prefix = f.Prefix.Length == 0 ? null : f.Prefix;
                attribute.Name = f.Local;
                attribute.Namespace = f.Namespace;
            }
        }
    }

    private static Dictionary<string, string> ToMap((string From, string To)[] pairs)
    {
        var map = new Dictionary<string, string>(pairs.Length, StringComparer.Ordinal);
        foreach ((string from, string to) in pairs)
        {
            map[from] = to;
        }

        return map;
    }

    private static Dictionary<string, (string Prefix, string Local, HtmlNamespace Namespace)> BuildForeign()
    {
        var map = new Dictionary<string, (string, string, HtmlNamespace)>(ForeignAttributes.Length, StringComparer.Ordinal);
        foreach ((string q, string prefix, string local, HtmlNamespace ns) in ForeignAttributes)
        {
            map[q] = (prefix, local, ns);
        }

        return map;
    }
}
