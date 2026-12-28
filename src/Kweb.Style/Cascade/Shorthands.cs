using System.Collections.Immutable;
using Kweb.Syntax.Css;

namespace Kweb.Style;

/// <summary>Expands shorthand values into longhand token streams.</summary>
internal static class Shorthands
{
    private static readonly string[] Sides = ["top", "right", "bottom", "left"];
    private static readonly Dictionary<string, ImmutableArray<CssComponentValue>> InitialTokens = new(StringComparer.Ordinal);
    private static readonly Lock Gate = new();

    public static ImmutableArray<CssComponentValue> Tokens(string text) => CssSyntaxParser.ParseComponentValueList(text);

    private static ImmutableArray<CssComponentValue> Initial(string longhand)
    {
        lock (Gate)
        {
            if (!InitialTokens.TryGetValue(longhand, out ImmutableArray<CssComponentValue> t))
            {
                InitialTokens[longhand] = t = Tokens(PropertyRegistry.Find(longhand)?.Initial ?? "initial");
            }

            return t;
        }
    }

    /// <summary>Longhands a shorthand sets (flattened to real longhands).</summary>
    public static string[] Longhands(string name)
    {
        switch (name)
        {
            case "margin" or "padding":
                return [.. Sides.Select(s => name + "-" + s)];
            case "inset":
                return Sides;
            case "border-width" or "border-style" or "border-color":
                return [.. Sides.Select(s => "border-" + s + name[6..])];
            case "border":
                return [.. Parts("width").Concat(Parts("style")).Concat(Parts("color"))];
            case "border-top" or "border-right" or "border-bottom" or "border-left" or "outline" or "column-rule"
                or "border-block-start" or "border-block-end" or "border-inline-start" or "border-inline-end":
                return [name + "-width", name + "-style", name + "-color"];
            case "border-block" or "border-inline":
                return [.. new[] { "width", "style", "color" }.SelectMany(k => new[] { $"{name}-start-{k}", $"{name}-end-{k}" })];
            case "border-block-width" or "border-block-style" or "border-block-color" or "border-inline-width" or "border-inline-style" or "border-inline-color":
                string axis = name[..name.LastIndexOf('-')], kind = name[name.LastIndexOf('-')..];
                return [axis + "-start" + kind, axis + "-end" + kind];
            case "margin-block" or "margin-inline" or "padding-block" or "padding-inline" or "inset-block" or "inset-inline":
                return [name + "-start", name + "-end"];
            default:
                return [.. (PropertyRegistry.Find(name)?.Longhands ?? []).Where(l => PropertyRegistry.Find(l) is not null)];
        }

        static IEnumerable<string> Parts(string k) => Sides.Select(s => $"border-{s}-{k}");
    }

    private static bool Valid(string longhand, ImmutableArray<CssComponentValue> value) =>
        PropertyRegistry.Find(longhand) is { } d && ValueParser.Parse(d, value) is not null;

    private static List<ImmutableArray<CssComponentValue>> Split(ImmutableArray<CssComponentValue> v, bool slash)
    {
        var parts = new List<ImmutableArray<CssComponentValue>>();
        int start = 0;
        for (int i = 0; i <= v.Length; i++)
        {
            if (i == v.Length || (v[i] is CssToken t && (slash ? t.Kind == CssTokenKind.Delim && t.Value == "/" : t.Kind == CssTokenKind.Comma)))
            {
                parts.Add(v[start..i]);
                start = i + 1;
            }
        }

        return parts;
    }

    private static ImmutableArray<CssComponentValue> Join(IEnumerable<ImmutableArray<CssComponentValue>> parts, string separator)
    {
        ImmutableArray<CssComponentValue> sep = Tokens(separator);
        var b = ImmutableArray.CreateBuilder<CssComponentValue>();
        foreach (ImmutableArray<CssComponentValue> p in parts)
        {
            if (b.Count > 0)
            {
                b.AddRange(sep);
            }

            b.AddRange(Spaced(p));
        }

        return b.ToImmutable();
    }

    // Puts white space back between significant tokens so the value serializes correctly.
    private static ImmutableArray<CssComponentValue> Spaced(ImmutableArray<CssComponentValue> v)
    {
        CssComponentValue space = Tokens(" ")[0];
        var b = ImmutableArray.CreateBuilder<CssComponentValue>();
        foreach (CssComponentValue x in v)
        {
            if (b.Count > 0 && x is not CssToken { Kind: CssTokenKind.Whitespace } && b[^1] is not CssToken { Kind: CssTokenKind.Whitespace })
            {
                b.Add(space);
            }

            b.Add(x);
        }

        return b.ToImmutable();
    }

    /// <summary>Returns longhand values, or null when the shorthand value is invalid.</summary>
    public static Dictionary<string, ImmutableArray<CssComponentValue>>? Expand(string name, ImmutableArray<CssComponentValue> value)
    {
        ImmutableArray<CssComponentValue> v = GrammarMatcher.Significant(value);
        string[] longhands = Longhands(name);
        if (v.IsEmpty || longhands.Length == 0)
        {
            return null;
        }

        Dictionary<string, ImmutableArray<CssComponentValue>>? r = name switch
        {
            "margin" or "padding" or "inset" or "border-width" or "border-style" or "border-color" => Box(longhands, v),
            "border" => Sided(v),
            "border-radius" => Radius(longhands, v),
            "border-block" or "border-inline" => BothSides(name, v),
            "border-top" or "border-right" or "border-bottom" or "border-left" or "outline" or "column-rule" or "border-block-start"
                or "border-block-end" or "border-inline-start" or "border-inline-end" or "flex-flow" or "text-decoration" or "columns" => Unordered(longhands, v),
            "margin-block" or "margin-inline" or "padding-block" or "padding-inline" or "inset-block" or "inset-inline" or "overflow" or "gap"
                or "place-content" or "place-items" or "place-self" or "border-block-width" or "border-block-style" or "border-block-color"
                or "border-inline-width" or "border-inline-style" or "border-inline-color" => Pair(longhands, v),
            "flex" => Flex(v),
            "font" => Font(v),
            "background" => Background(longhands, v),
            "list-style" => ListStyle(v),
            "transition" => Layers(longhands, v, ["transition-duration", "transition-delay", "transition-timing-function", "transition-behavior", "transition-property"]),
            "animation" => Layers(longhands, v, ["animation-duration", "animation-delay", "animation-timing-function", "animation-iteration-count", "animation-direction", "animation-fill-mode", "animation-play-state", "animation-name", "animation-timeline"]),
            "white-space" => WhiteSpace(longhands, v),

            // Only the line count of the legacy property is kept; block-ellipsis and continue stay initial.
            "-webkit-line-clamp" => v is [CssToken { Kind: CssTokenKind.Number or CssTokenKind.Ident }]
                ? new(StringComparer.Ordinal) { ["max-lines"] = v[0] is CssToken { Kind: CssTokenKind.Number } ? v : Tokens("auto") }
                : null,
            "grid-row" or "grid-column" => GridLines(longhands, v, 2),
            "grid-area" => GridLines(longhands, v, 4),
            "grid-template" => GridTemplate(v),
            "grid" => Grid(v),
            _ => Unordered(longhands, v),
        };
        if (r is null)
        {
            return null;
        }

        foreach (string l in longhands)
        {
            if (!r.TryGetValue(l, out ImmutableArray<CssComponentValue> t))
            {
                r[l] = Initial(l);
            }
            else if (PropertyRegistry.Find(l) is { Supported: true } && !Valid(l, t))
            {
                return null;
            }
        }

        return r;
    }

    private static Dictionary<string, ImmutableArray<CssComponentValue>>? Box(string[] l, ImmutableArray<CssComponentValue> v)
    {
        if (v.Length > 4)
        {
            return null;
        }

        int[] pick = v.Length switch { 1 => [0, 0, 0, 0], 2 => [0, 1, 0, 1], 3 => [0, 1, 2, 1], _ => [0, 1, 2, 3] };
        return Enumerable.Range(0, 4).ToDictionary(i => l[i], i => ImmutableArray.Create(v[pick[i]]), StringComparer.Ordinal);
    }

    private static Dictionary<string, ImmutableArray<CssComponentValue>>? Pair(string[] l, ImmutableArray<CssComponentValue> v)
    {
        // "first baseline" and "safe center" are one alignment value.
        var groups = new List<ImmutableArray<CssComponentValue>>();
        for (int i = 0; i < v.Length; i++)
        {
            bool modifier = v[i] is CssToken { Kind: CssTokenKind.Ident } t && t.Value.ToLowerInvariant() is "first" or "last" or "safe" or "unsafe" or "legacy";
            if (modifier && i + 1 < v.Length)
            {
                groups.Add(Spaced(v[i..(i + 2)]));
                i++;
            }
            else
            {
                groups.Add([v[i]]);
            }
        }

        return groups.Count is 1 or 2 ? new(StringComparer.Ordinal) { [l[0]] = groups[0], [l[1]] = groups[^1] } : null;
    }

    private static Dictionary<string, ImmutableArray<CssComponentValue>>? Unordered(string[] l, ImmutableArray<CssComponentValue> v)
    {
        var r = new Dictionary<string, ImmutableArray<CssComponentValue>>(StringComparer.Ordinal);
        string? previous = null;
        foreach (CssComponentValue x in v)
        {
            if (previous is not null)
            {
                ImmutableArray<CssComponentValue> longer = Spaced(r[previous].Where(t => t is not CssToken { Kind: CssTokenKind.Whitespace }).Append(x).ToImmutableArray());
                if (Valid(previous, longer))
                {
                    r[previous] = longer;
                    continue;
                }
            }

            previous = l.FirstOrDefault(n => !r.ContainsKey(n) && Valid(n, [x]));
            if (previous is null)
            {
                return null;
            }

            r[previous] = [x];
        }

        return r;
    }

    private static Dictionary<string, ImmutableArray<CssComponentValue>>? Sided(ImmutableArray<CssComponentValue> v)
    {
        if (Unordered(["border-top-width", "border-top-style", "border-top-color"], v) is not { } one)
        {
            return null;
        }

        var r = new Dictionary<string, ImmutableArray<CssComponentValue>>(StringComparer.Ordinal);
        foreach (string s in Sides)
        {
            foreach (string k in (string[])["width", "style", "color"])
            {
                r[$"border-{s}-{k}"] = one.TryGetValue("border-top-" + k, out ImmutableArray<CssComponentValue> t) ? t : Initial($"border-{s}-{k}");
            }
        }

        return r;
    }

    private static Dictionary<string, ImmutableArray<CssComponentValue>>? BothSides(string name, ImmutableArray<CssComponentValue> v)
    {
        if (Unordered([name + "-start-width", name + "-start-style", name + "-start-color"], v) is not { } one)
        {
            return null;
        }

        foreach (string key in one.Keys.ToList())
        {
            one[key.Replace("-start-", "-end-", StringComparison.Ordinal)] = one[key];
        }

        return one;
    }

    private static Dictionary<string, ImmutableArray<CssComponentValue>>? Radius(string[] l, ImmutableArray<CssComponentValue> v)
    {
        List<ImmutableArray<CssComponentValue>> parts = Split(v, true);
        if (parts.Count > 2 || Box(l, parts[0]) is not { } h || Box(l, parts[^1]) is not { } vert)
        {
            return null;
        }

        return l.ToDictionary(n => n, n => h[n][0] == vert[n][0] || Text(h[n]) == Text(vert[n]) ? h[n] : Spaced([h[n][0], vert[n][0]]), StringComparer.Ordinal);
    }

    private static string Text(ImmutableArray<CssComponentValue> v) => CssSerializer.SerializeValues(v).Trim();

    private static Dictionary<string, ImmutableArray<CssComponentValue>>? Flex(ImmutableArray<CssComponentValue> v)
    {
        static Dictionary<string, ImmutableArray<CssComponentValue>> Make(ImmutableArray<CssComponentValue> g, ImmutableArray<CssComponentValue> s, ImmutableArray<CssComponentValue> b) =>
            new(StringComparer.Ordinal) { ["flex-grow"] = g, ["flex-shrink"] = s, ["flex-basis"] = b };

        ImmutableArray<CssComponentValue> one = Tokens("1"), zero = Tokens("0");
        if (v is [CssToken { Kind: CssTokenKind.Ident } k] && k.Value.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            return Make(zero, zero, Tokens("auto"));
        }

        var numbers = new List<ImmutableArray<CssComponentValue>>();
        ImmutableArray<CssComponentValue>? basis = null;
        for (int i = 0; i < v.Length; i++)
        {
            bool number = v[i] is CssToken { Kind: CssTokenKind.Number } n && n.Number >= 0;
            if (number && numbers.Count < 2 && (numbers.Count == 0 || (v[i - 1] is CssToken { Kind: CssTokenKind.Number })))
            {
                numbers.Add([v[i]]);
            }
            else if (basis is null && Valid("flex-basis", [v[i]]))
            {
                basis = [v[i]];
            }
            else
            {
                return null;
            }
        }

        return Make(numbers.Count > 0 ? numbers[0] : one, numbers.Count > 1 ? numbers[1] : one, basis ?? Tokens("0%"));
    }

    private static Dictionary<string, ImmutableArray<CssComponentValue>>? Font(ImmutableArray<CssComponentValue> v)
    {
        var r = new Dictionary<string, ImmutableArray<CssComponentValue>>(StringComparer.Ordinal);
        int i = 0;
        for (; i < v.Length; i++)
        {
            if (v[i] is CssToken { Kind: CssTokenKind.Ident, Value: var w } && w.Equals("normal", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string? target = ((string[])["font-style", "font-variant-caps", "font-weight", "font-stretch"]).FirstOrDefault(n => !r.ContainsKey(n)
                && (v[i] is CssToken { Kind: CssTokenKind.Ident } || (n == "font-weight" && v[i] is CssToken { Kind: CssTokenKind.Number })) && Valid(n, [v[i]]));
            if (target is null)
            {
                break;
            }

            r[target] = [v[i]];
        }

        if (i >= v.Length || !Valid("font-size", [v[i]]))
        {
            return null;
        }

        r["font-size"] = [v[i++]];
        if (i < v.Length && v[i] is CssToken { Kind: CssTokenKind.Delim, Value: "/" })
        {
            if (i + 1 >= v.Length)
            {
                return null;
            }

            r["line-height"] = [v[i + 1]];
            i += 2;
        }

        if (i >= v.Length)
        {
            return null;
        }

        r["font-family"] = Spaced(v[i..]);
        return r;
    }

    private static Dictionary<string, ImmutableArray<CssComponentValue>>? Background(string[] longhands, ImmutableArray<CssComponentValue> v)
    {
        List<ImmutableArray<CssComponentValue>> layers = Split(v, false);
        var values = longhands.ToDictionary(n => n, _ => new List<ImmutableArray<CssComponentValue>>(), StringComparer.Ordinal);
        for (int li = 0; li < layers.Count; li++)
        {
            ImmutableArray<CssComponentValue> layer = layers[li];
            var r = new Dictionary<string, ImmutableArray<CssComponentValue>>(StringComparer.Ordinal);
            int i = 0;

            // Takes the longest run starting at i that the longhand accepts.
            bool Take(string name, int max)
            {
                if (r.ContainsKey(name))
                {
                    return false;
                }

                for (int n = Math.Min(max, layer.Length - i); n > 0; n--)
                {
                    ImmutableArray<CssComponentValue> slice = Spaced(layer[i..(i + n)]);
                    if (Valid(name, slice))
                    {
                        r[name] = slice;
                        i += n;
                        return true;
                    }
                }

                return false;
            }

            while (i < layer.Length)
            {
                if (Take("background-image", 1) || Take("background-repeat", 2) || Take("background-attachment", 1))
                {
                    continue;
                }

                if (Take("background-position", 4))
                {
                    if (i < layer.Length && layer[i] is CssToken { Kind: CssTokenKind.Delim, Value: "/" })
                    {
                        i++;
                        if (!Take("background-size", 2))
                        {
                            return null;
                        }
                    }

                    continue;
                }

                if (Take("background-origin", 1))
                {
                    r["background-clip"] = r.TryGetValue("background-clip", out ImmutableArray<CssComponentValue> c) ? c : r["background-origin"];
                    continue;
                }

                if (r.ContainsKey("background-origin") && Valid("background-clip", [layer[i]]))
                {
                    r["background-clip"] = [layer[i++]];
                    continue;
                }

                if (li == layers.Count - 1 && Take("background-color", 1))
                {
                    continue;
                }

                return null;
            }

            foreach (string n in longhands.Where(n => n != "background-color"))
            {
                values[n].Add(r.TryGetValue(n, out ImmutableArray<CssComponentValue> t) ? t : Initial(n));
            }

            if (r.TryGetValue("background-color", out ImmutableArray<CssComponentValue> color))
            {
                values["background-color"].Add(color);
            }
        }

        return values.Where(p => p.Value.Count > 0).ToDictionary(p => p.Key, p => Join(p.Value, ", "), StringComparer.Ordinal);
    }

    private static Dictionary<string, ImmutableArray<CssComponentValue>>? ListStyle(ImmutableArray<CssComponentValue> v)
    {
        int nones = v.Count(x => x is CssToken { Kind: CssTokenKind.Ident } t && t.Value.Equals("none", StringComparison.OrdinalIgnoreCase));
        ImmutableArray<CssComponentValue> rest = [.. v.Where(x => !(x is CssToken { Kind: CssTokenKind.Ident } t && t.Value.Equals("none", StringComparison.OrdinalIgnoreCase)))];
        var r = rest.IsEmpty ? new(StringComparer.Ordinal) : Unordered(["list-style-position", "list-style-image", "list-style-type"], rest);
        if (r is null)
        {
            return null;
        }

        string[] free = [.. ((string[])["list-style-type", "list-style-image"]).Where(n => !r.ContainsKey(n))];
        if (nones > free.Length)
        {
            return null;
        }

        if (nones > 0)
        {
            foreach (string n in free)
            {
                r[n] = Tokens("none");
            }
        }

        return r;
    }

    private static Dictionary<string, ImmutableArray<CssComponentValue>>? Layers(string[] longhands, ImmutableArray<CssComponentValue> v, string[] order)
    {
        var values = longhands.ToDictionary(n => n, _ => new List<ImmutableArray<CssComponentValue>>(), StringComparer.Ordinal);
        foreach (ImmutableArray<CssComponentValue> item in Split(v, false))
        {
            var r = new Dictionary<string, ImmutableArray<CssComponentValue>>(StringComparer.Ordinal);
            foreach (CssComponentValue x in item)
            {
                string? target = order.FirstOrDefault(n => !r.ContainsKey(n) && Array.IndexOf(longhands, n) >= 0 && Valid(n, [x]));
                if (target is null)
                {
                    return null;
                }

                r[target] = [x];
            }

            if (r.Count == 0)
            {
                return null;
            }

            foreach (string n in longhands)
            {
                values[n].Add(r.TryGetValue(n, out ImmutableArray<CssComponentValue> t) ? t : Initial(n));
            }
        }

        return values.ToDictionary(p => p.Key, p => Join(p.Value, ", "), StringComparer.Ordinal);
    }

    private static Dictionary<string, ImmutableArray<CssComponentValue>>? WhiteSpace(string[] longhands, ImmutableArray<CssComponentValue> v)
    {
        if (v is [CssToken { Kind: CssTokenKind.Ident } k])
        {
            (string, string)? pair = k.Value.ToLowerInvariant() switch
            {
                "normal" => ("collapse", "wrap"),
                "pre" => ("preserve", "nowrap"),
                "nowrap" => ("collapse", "nowrap"),
                "pre-wrap" => ("preserve", "wrap"),
                "pre-line" => ("preserve-breaks", "wrap"),
                _ => null,
            };
            if (pair is var (c, w))
            {
                return new(StringComparer.Ordinal) { ["white-space-collapse"] = Tokens(c), ["text-wrap-mode"] = Tokens(w) };
            }
        }

        return Unordered(longhands, v);
    }

    private static Dictionary<string, ImmutableArray<CssComponentValue>>? GridLines(string[] l, ImmutableArray<CssComponentValue> v, int count)
    {
        List<ImmutableArray<CssComponentValue>> parts = [.. Split(v, true).Select(Spaced)];
        if (parts.Count > count || parts.Any(p => p.IsEmpty || !Valid(l[0], p)))
        {
            return null;
        }

        // An omitted end repeats a custom-ident start, otherwise it is auto.
        ImmutableArray<CssComponentValue> Omitted(ImmutableArray<CssComponentValue> from) =>
            from is [CssToken { Kind: CssTokenKind.Ident } t] && !t.Value.Equals("auto", StringComparison.OrdinalIgnoreCase) ? from : Tokens("auto");
        var values = new List<ImmutableArray<CssComponentValue>>(parts);
        if (count == 2 && values.Count < 2)
        {
            values.Add(Omitted(values[0]));
        }
        else if (count == 4)
        {
            while (values.Count < 4)
            {
                values.Add(Omitted(values[values.Count == 1 ? 0 : values.Count - 2]));
            }
        }

        return Enumerable.Range(0, count).ToDictionary(i => l[i], i => values[i], StringComparer.Ordinal);
    }

    private static Dictionary<string, ImmutableArray<CssComponentValue>>? GridTemplate(ImmutableArray<CssComponentValue> v)
    {
        var r = new Dictionary<string, ImmutableArray<CssComponentValue>>(StringComparer.Ordinal)
        {
            ["grid-template-rows"] = Tokens("none"),
            ["grid-template-columns"] = Tokens("none"),
            ["grid-template-areas"] = Tokens("none"),
        };
        if (v is [CssToken { Kind: CssTokenKind.Ident } k] && k.Value.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            return r;
        }

        List<ImmutableArray<CssComponentValue>> parts = Split(v, true);
        if (parts.Count > 2 || parts.Any(p => p.IsEmpty))
        {
            return null;
        }

        if (parts.Count == 2)
        {
            r["grid-template-columns"] = Spaced(parts[1]);
        }

        if (!parts[0].Any(x => x is CssToken { Kind: CssTokenKind.QuotedString }))
        {
            r["grid-template-rows"] = Spaced(parts[0]);
            return parts.Count == 2 ? r : null;
        }

        // Area strings, each optionally followed by a row size.
        var areas = new List<CssComponentValue>();
        var rows = new List<CssComponentValue>();
        bool sized = true;
        foreach (CssComponentValue x in parts[0])
        {
            if (x is CssToken { Kind: CssTokenKind.QuotedString })
            {
                if (!sized)
                {
                    rows.AddRange(Tokens("auto"));
                }

                areas.Add(x);
                sized = false;
            }
            else
            {
                rows.Add(x);
                sized |= x is not CssSimpleBlock;
            }
        }

        if (!sized)
        {
            rows.AddRange(Tokens("auto"));
        }

        r["grid-template-areas"] = Spaced([.. areas]);
        r["grid-template-rows"] = Spaced([.. rows]);
        return r;
    }

    private static Dictionary<string, ImmutableArray<CssComponentValue>>? Grid(ImmutableArray<CssComponentValue> v)
    {
        List<ImmutableArray<CssComponentValue>> parts = Split(v, true);
        static bool AutoFlow(ImmutableArray<CssComponentValue> p) => p.Any(x => x is CssToken { Kind: CssTokenKind.Ident } t && t.Value.Equals("auto-flow", StringComparison.OrdinalIgnoreCase));
        if (!parts.Any(AutoFlow))
        {
            return GridTemplate(v);
        }

        if (parts.Count != 2 || AutoFlow(parts[0]) == AutoFlow(parts[1]))
        {
            return null;
        }

        bool rowFlow = AutoFlow(parts[0]);
        ImmutableArray<CssComponentValue> flow = parts[rowFlow ? 0 : 1];
        ImmutableArray<CssComponentValue> template = parts[rowFlow ? 1 : 0];
        bool dense = flow.Any(x => x is CssToken { Kind: CssTokenKind.Ident } t && t.Value.Equals("dense", StringComparison.OrdinalIgnoreCase));
        ImmutableArray<CssComponentValue> auto = [.. flow.Where(x => !(x is CssToken { Kind: CssTokenKind.Ident } t && t.Value.ToLowerInvariant() is "auto-flow" or "dense"))];
        var r = new Dictionary<string, ImmutableArray<CssComponentValue>>(StringComparer.Ordinal)
        {
            ["grid-template-areas"] = Tokens("none"),
            ["grid-auto-flow"] = Tokens((rowFlow ? "row" : "column") + (dense ? " dense" : string.Empty)),
            [rowFlow ? "grid-template-columns" : "grid-template-rows"] = Spaced(template),
        };
        if (!auto.IsEmpty)
        {
            r[rowFlow ? "grid-auto-rows" : "grid-auto-columns"] = Spaced(auto);
        }

        return r;
    }

    private static List<string> TopLevel(string list)
    {
        var parts = new List<string>();
        int depth = 0, start = 0;
        for (int i = 0; i < list.Length; i++)
        {
            depth += list[i] == '(' ? 1 : list[i] == ')' ? -1 : 0;
            if (list[i] == ',' && depth == 0)
            {
                parts.Add(list[start..i].Trim());
                start = i + 1;
            }
        }

        parts.Add(list[start..].Trim());
        return parts;
    }

    /// <summary>Serializes a shorthand from longhand serializations; empty when it cannot represent them.</summary>
    public static string Serialize(string name, Func<string, string?> get)
    {
        string[] longhands = Longhands(name);
        var v = new string[longhands.Length];
        for (int i = 0; i < v.Length; i++)
        {
            v[i] = get(longhands[i]) ?? string.Empty;
        }

        if (v.Length == 0 || v.Any(x => x.Length == 0))
        {
            return string.Empty;
        }

        static string Quad(IReadOnlyList<string> q) => q[1] != q[3] ? $"{q[0]} {q[1]} {q[2]} {q[3]}" : q[0] != q[2] ? $"{q[0]} {q[1]} {q[2]}" : q[0] != q[1] ? $"{q[0]} {q[1]}" : q[0];
        static string Two(string a, string b) => a == b ? a : a + " " + b;
        static string Layered(string[] longhands, string[] v, string[] order, string fallback)
        {
            int count = TopLevel(v[Array.IndexOf(longhands, order[0])]).Count;
            var lists = order.Select(o => TopLevel(v[Array.IndexOf(longhands, o)])).ToArray();
            var layers = new List<string>();
            for (int i = 0; i < count; i++)
            {
                var parts = new List<string>();
                for (int k = 0; k < order.Length; k++)
                {
                    string value = lists[k][i % lists[k].Count];
                    // A delay is ambiguous without the duration before it.
                    bool needed = value != PropertyRegistry.Find(order[k])!.Initial
                        || (order[k].EndsWith("duration", StringComparison.Ordinal) && lists[k + 2][i % lists[k + 2].Count] != "0s");
                    if (needed)
                    {
                        parts.Add(value);
                    }
                }

                layers.Add(parts.Count == 0 ? fallback : string.Join(" ", parts));
            }

            return string.Join(", ", layers);
        }

        static string Lines(string[] v, int[] startOf)
        {
            // Trailing lines equal to what omission implies are dropped (css-grid-2 §8.3).
            int n = v.Length;
            while (n > 1)
            {
                string from = v[startOf[n - 1]];
                string implied = from == "auto" || char.IsAsciiDigit(from[0]) || from[0] == '-' || from.StartsWith("span", StringComparison.Ordinal) ? "auto" : from;
                if (v[n - 1] != implied)
                {
                    break;
                }

                n--;
            }

            return string.Join(" / ", v.Take(n));
        }

        switch (name)
        {
            case "margin" or "padding" or "inset" or "border-width" or "border-style" or "border-color":
                return Quad(v);
            case "transition":
                return Layered(longhands, v, ["transition-property", "transition-duration", "transition-timing-function", "transition-delay", "transition-behavior"], "all");
            case "animation":
                return Layered(longhands, v, ["animation-duration", "animation-timing-function", "animation-delay", "animation-iteration-count", "animation-direction", "animation-fill-mode", "animation-play-state", "animation-name"], "none");
            case "grid-row" or "grid-column":
                return Lines(v, [0, 0]);
            case "grid-area":
                return Lines(v, [0, 0, 0, 1]);
            case "flex-flow":
                return v[0] + " " + v[1];
            case "list-style":
                return $"{v[1]} {v[2]} {v[0]}";
            case "text-decoration":
                string[] set = [.. v.Where((x, i) => x != (i == 0 ? "none" : i == 1 ? "auto" : i == 2 ? "solid" : "currentcolor"))];
                return set.Length == 0 ? "none" : string.Join(" ", set);
            case "margin-block" or "margin-inline" or "padding-block" or "padding-inline" or "inset-block" or "inset-inline" or "gap" or "overflow"
                or "place-content" or "place-items" or "place-self" or "border-block-width" or "border-block-style" or "border-block-color"
                or "border-inline-width" or "border-inline-style" or "border-inline-color":
                return Two(v[0], v[1]);
            case "border":
                string Same(int from) => v.Skip(from).Take(4).Distinct().Count() == 1 ? v[from] : string.Empty;
                string bw = Same(0), bs = Same(4), bc = Same(8);
                return bw.Length == 0 || bs.Length == 0 || bc.Length == 0 ? string.Empty : $"{bw} {bs} {bc}";
            case "border-radius":
                string[][] c = [.. v.Select(x => x.Split(' '))];
                string h = Quad([.. c.Select(x => x[0])]), vert = Quad([.. c.Select(x => x[^1])]);
                return h == vert ? h : h + " / " + vert;
            case "flex":
                return $"{v[0]} {v[1]} {v[2]}";
            case "white-space":
                return (v[0], v[1]) switch
                {
                    ("collapse", "wrap") => "normal",
                    ("preserve", "nowrap") => "pre",
                    ("collapse", "nowrap") => "nowrap",
                    ("preserve", "wrap") => "pre-wrap",
                    ("preserve-breaks", "wrap") => "pre-line",
                    _ => v[0] + " " + v[1],
                };
            case "font":
                string prefix = string.Concat(v.Take(4).Where(x => x is not ("normal" or "400" or "100%")).Select(x => x + " "));
                return prefix + v[4] + (v[5] == "normal" ? string.Empty : " / " + v[5]) + " " + v[6];
            case "columns":
                string[] shown = [.. v.Where((x, i) => x != PropertyRegistry.Find(longhands[i])?.Initial?.ToLowerInvariant())];
                return shown.Length == 0 ? v[0] : string.Join(" ", shown);
            case "border-top" or "border-right" or "border-bottom" or "border-left" or "outline" or "column-rule"
                or "border-block-start" or "border-block-end" or "border-inline-start" or "border-inline-end":
                return string.Join(" ", v);
            default:
                return string.Empty;
        }
    }
}
