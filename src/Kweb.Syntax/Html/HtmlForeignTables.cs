namespace Kweb.Syntax.Html;

internal static partial class HtmlForeignTables
{
    // The generated arrays live in another part of this partial class, so the lookup maps are initialised in a nested type
    // (static initialisation order across partial-class files is unspecified).
    private static class Maps
    {
        internal static readonly Dictionary<string, string> SvgTags = ToMap(SvgTagNames);
        internal static readonly Dictionary<string, string> SvgAttributes = ToMap(SvgAttributeNames);
        internal static readonly Dictionary<string, string> MathAttributes = ToMap(MathMlAttributeNames);
        internal static readonly Dictionary<string, (string Prefix, string Local, HtmlNamespace Namespace)> Foreign = BuildForeign();
    }

    internal static string AdjustSvgTagName(string name) => Maps.SvgTags.TryGetValue(name, out string? adjusted) ? adjusted : name;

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
                HtmlNamespace.Svg => Maps.SvgAttributes,
                HtmlNamespace.MathMl => Maps.MathAttributes,
                _ => null,
            };
            if (map is not null && map.TryGetValue(attribute.Name, out string? adjusted))
            {
                attribute.Name = adjusted;
            }

            if (Maps.Foreign.TryGetValue(attribute.Name, out (string Prefix, string Local, HtmlNamespace Namespace) f))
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
