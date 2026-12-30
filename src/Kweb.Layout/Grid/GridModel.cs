using System.Collections.Immutable;
using System.Globalization;
using Kweb.Layout.Boxes;
using Kweb.Style;

namespace Kweb.Layout.Grid;

/// <summary>The kind of a track breadth (css-grid-1 7.2.3).</summary>
internal enum BreadthKind
{
    Fixed,
    Flex,
    Auto,
    MinContent,
    MaxContent,
    FitContent,
}

/// <summary>One track sizing function: a fixed length or percentage, a flexible factor or an intrinsic keyword.</summary>
/// <param name="Kind">Kind of breadth.</param>
/// <param name="Size">The length or percentage for <see cref="BreadthKind.Fixed"/>, the limit for <see cref="BreadthKind.FitContent"/>.</param>
/// <param name="Fr">The flex factor of <see cref="BreadthKind.Flex"/>.</param>
internal readonly record struct Breadth(BreadthKind Kind, CssSize Size = default, double Fr = 0)
{
    public static Breadth Auto => new(BreadthKind.Auto);

    public bool IsIntrinsic => Kind is BreadthKind.Auto or BreadthKind.MinContent or BreadthKind.MaxContent or BreadthKind.FitContent;
}

/// <summary>A track size: minmax(min, max); a plain length is minmax(length, length), a flex is minmax(auto, flex).</summary>
internal sealed record TrackSize(Breadth Min, Breadth Max)
{
    public static TrackSize AutoTrack { get; } = new(Breadth.Auto, Breadth.Auto);
}

internal abstract record TemplateEntry;

internal sealed record NamesEntry(ImmutableArray<string> Names) : TemplateEntry;

internal sealed record TrackEntry(TrackSize Size) : TemplateEntry;

/// <summary>A <c>repeat()</c> notation; <paramref name="Count"/> is 0 for auto-fill and auto-fit.</summary>
internal sealed record RepeatEntry(int Count, bool AutoFill, bool AutoFit, ImmutableArray<TemplateEntry> Body) : TemplateEntry
{
    public bool IsAuto => AutoFill || AutoFit;
}

/// <summary>A parsed <c>grid-template-columns | rows</c> value.</summary>
internal sealed class GridTemplate
{
    public static GridTemplate None { get; } = new();

    public ImmutableArray<TemplateEntry> Entries { get; init; } = [];

    /// <summary>The keyword <c>subgrid</c> or <c>masonry</c> was given (not supported, KWEB2310).</summary>
    public string? Unsupported { get; init; }

    /// <summary>Whether a track size contains a percentage (it needs a definite container size).</summary>
    public bool HasPercentage => Flatten(Entries).Any(t => (t.Min.Kind is BreadthKind.Fixed or BreadthKind.FitContent && t.Min.Size.HasPercent) || (t.Max.Kind is BreadthKind.Fixed or BreadthKind.FitContent && t.Max.Size.HasPercent));

    private static IEnumerable<TrackSize> Flatten(IEnumerable<TemplateEntry> entries) =>
        entries.SelectMany(e => e switch { TrackEntry t => [t.Size], RepeatEntry r => Flatten(r.Body), _ => Enumerable.Empty<TrackSize>() });

    public RepeatEntry? AutoRepeat => Entries.OfType<RepeatEntry>().FirstOrDefault(r => r.IsAuto);

    /// <summary>The tracks outside the auto-repeat notation (used to compute the number of repetitions).</summary>
    public int Expand(int autoRepetitions, out ExpandedTemplate expanded)
    {
        expanded = new ExpandedTemplate();
        foreach (TemplateEntry e in Entries)
        {
            expanded.Add(e, autoRepetitions);
        }

        return expanded.Tracks.Count;
    }
}

/// <summary>The explicit tracks and line names of a template after <c>repeat()</c> expansion.</summary>
internal sealed class ExpandedTemplate
{
    public List<TrackSize> Tracks { get; } = [];

    /// <summary>Names of explicit line i (0-based), Tracks.Count + 1 entries.</summary>
    public List<List<string>> LineNames { get; } = [[]];

    public int AutoStart { get; private set; } = -1;

    public int AutoLength { get; private set; }

    public bool AutoFit { get; private set; }

    public void Add(TemplateEntry entry, int autoRepetitions)
    {
        switch (entry)
        {
            case NamesEntry n:
                LineNames[^1].AddRange(n.Names);
                break;
            case TrackEntry t:
                Tracks.Add(t.Size);
                LineNames.Add([]);
                break;
            case RepeatEntry r:
                int times = r.IsAuto ? autoRepetitions : r.Count;
                int before = Tracks.Count;
                for (int i = 0; i < times; i++)
                {
                    foreach (TemplateEntry b in r.Body)
                    {
                        Add(b, autoRepetitions);
                    }
                }

                if (r.IsAuto)
                {
                    AutoStart = before;
                    AutoLength = Tracks.Count - before;
                    AutoFit = r.AutoFit;
                }

                break;
        }
    }
}

/// <summary>One <c>grid-row-start</c>-like value (css-grid-1 8.3).</summary>
/// <param name="IsAuto">The keyword auto.</param>
/// <param name="IsSpan">A span.</param>
/// <param name="Number">The integer or span count (0 when only a name was given).</param>
/// <param name="Name">The line or area name.</param>
internal readonly record struct GridLine(bool IsAuto, bool IsSpan, int Number, string? Name)
{
    public static GridLine Auto => new(true, false, 0, null);

    public static GridLine Parse(string text)
    {
        string[] parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || parts[0] == "auto")
        {
            return Auto;
        }

        bool span = false;
        int number = 0;
        string? name = null;
        foreach (string p in parts)
        {
            if (p == "span")
            {
                span = true;
            }
            else if (int.TryParse(p, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int n))
            {
                number = n;
            }
            else
            {
                name = p.Trim('"');
            }
        }

        return new GridLine(false, span, number, name);
    }
}

/// <summary>Named grid areas (<c>grid-template-areas</c>) as rectangles of line indices.</summary>
internal sealed class GridAreas
{
    public static GridAreas None { get; } = new();

    public int Rows { get; init; }

    public int Columns { get; init; }

    /// <summary>Area name to (row start, row end, column start, column end), 0-based lines.</summary>
    public Dictionary<string, (int RowStart, int RowEnd, int ColumnStart, int ColumnEnd)> Areas { get; } = [];

    /// <summary>Parses the computed value; an invalid value (non-rectangular, ragged) is treated as none.</summary>
    public static GridAreas Parse(string text)
    {
        var rows = new List<string[]>();
        int i = 0;
        while (i < text.Length)
        {
            if (text[i] == '"')
            {
                int close = text.AsSpan(i + 1).IndexOf('"');
                int end = close < 0 ? -1 : i + 1 + close;
                if (end < 0)
                {
                    return None;
                }

                rows.Add(text[(i + 1)..end].Split([' ', '\t', '\n'], StringSplitOptions.RemoveEmptyEntries));
                i = end + 1;
            }
            else
            {
                i++;
            }
        }

        if (rows.Count == 0 || rows[0].Length == 0 || rows.Any(r => r.Length != rows[0].Length))
        {
            return None;
        }

        var bounds = new Dictionary<string, (int R0, int R1, int C0, int C1, int N)>();
        for (int r = 0; r < rows.Count; r++)
        {
            for (int c = 0; c < rows[r].Length; c++)
            {
                string cell = rows[r][c];
                if (cell.All(ch => ch == '.'))
                {
                    continue;
                }

                bounds[cell] = bounds.TryGetValue(cell, out var b)
                    ? (Math.Min(b.R0, r), Math.Max(b.R1, r + 1), Math.Min(b.C0, c), Math.Max(b.C1, c + 1), b.N + 1)
                    : (r, r + 1, c, c + 1, 1);
            }
        }

        var result = new GridAreas { Rows = rows.Count, Columns = rows[0].Length };
        foreach ((string name, var b) in bounds)
        {
            if (b.N != (b.R1 - b.R0) * (b.C1 - b.C0))
            {
                return None;
            }

            result.Areas[name] = (b.R0, b.R1, b.C0, b.C1);
        }

        return result;
    }
}

/// <summary>The grid properties of a container, read from the computed style once.</summary>
internal sealed class GridContainerStyle
{
    public GridTemplate Columns { get; init; } = GridTemplate.None;

    public GridTemplate Rows { get; init; } = GridTemplate.None;

    public ImmutableArray<TrackSize> AutoColumns { get; init; } = [TrackSize.AutoTrack];

    public ImmutableArray<TrackSize> AutoRows { get; init; } = [TrackSize.AutoTrack];

    public GridAreas Areas { get; init; } = GridAreas.None;

    public bool ColumnFlow { get; init; }

    public bool Dense { get; init; }

    public string JustifyItems { get; init; } = "normal";

    public static GridContainerStyle From(LayoutStyle s)
    {
        ComputedStyle? c = s.Computed;
        if (c is null)
        {
            return new GridContainerStyle();
        }

        string flow = c.GetPropertyValue("grid-auto-flow");
        return new GridContainerStyle
        {
            Columns = GridParser.Template(c, "grid-template-columns"),
            Rows = GridParser.Template(c, "grid-template-rows"),
            AutoColumns = GridParser.AutoTracks(c.GetValue("grid-auto-columns")),
            AutoRows = GridParser.AutoTracks(c.GetValue("grid-auto-rows")),
            Areas = GridAreas.Parse(c.GetPropertyValue("grid-template-areas")),
            ColumnFlow = flow.Contains("column", StringComparison.Ordinal),
            Dense = flow.Contains("dense", StringComparison.Ordinal),
            JustifyItems = c.GetPropertyValue("justify-items"),
        };
    }
}

/// <summary>The grid placement and self-alignment properties of an item.</summary>
internal sealed record GridItemStyle(GridLine ColumnStart, GridLine ColumnEnd, GridLine RowStart, GridLine RowEnd, string JustifySelf)
{
    public static GridItemStyle Default { get; } = new(GridLine.Auto, GridLine.Auto, GridLine.Auto, GridLine.Auto, "auto");

    public static GridItemStyle From(LayoutBox box)
    {
        // Anonymous boxes copy the computed style of their parent; the parent's placement must not apply to them.
        ComputedStyle? c = box.Element is null ? null : box.Style.Computed;
        if (c is null)
        {
            return Default;
        }

        return new GridItemStyle(
            GridLine.Parse(c.GetPropertyValue("grid-column-start")),
            GridLine.Parse(c.GetPropertyValue("grid-column-end")),
            GridLine.Parse(c.GetPropertyValue("grid-row-start")),
            GridLine.Parse(c.GetPropertyValue("grid-row-end")),
            c.GetPropertyValue("justify-self"));
    }
}

/// <summary>Parsing of grid track lists from typed computed values.</summary>
internal static class GridParser
{
    public static GridTemplate Template(ComputedStyle c, string property)
    {
        string text = c.GetPropertyValue(property);
        if (text.StartsWith("subgrid", StringComparison.Ordinal) || text.StartsWith("masonry", StringComparison.Ordinal))
        {
            return new GridTemplate { Unsupported = text.StartsWith("subgrid", StringComparison.Ordinal) ? "subgrid" : "masonry" };
        }

        CssValue? value = c.GetValue(property);
        if (value is null or CssKeyword)
        {
            return GridTemplate.None;
        }

        return new GridTemplate { Entries = Entries(Flatten(value)) };
    }

    public static ImmutableArray<TrackSize> AutoTracks(CssValue? value)
    {
        if (value is null or CssKeyword { Name: "auto" })
        {
            return [TrackSize.AutoTrack];
        }

        ImmutableArray<TrackSize> tracks = [.. Entries(Flatten(value)).OfType<TrackEntry>().Select(t => t.Size)];
        return tracks.IsEmpty ? [TrackSize.AutoTrack] : tracks;
    }

    private static ImmutableArray<CssValue> Flatten(CssValue? v) => v switch
    {
        null => [],
        CssTrackList t => t.Items,
        CssList { Separator: CssSeparator.Space } l => l.Items,
        _ => [v],
    };

    private static ImmutableArray<CssValue> CommaArguments(CssValue? v) =>
        v is CssList { Separator: CssSeparator.Comma } l ? l.Items : v is null ? [] : [v];

    private static ImmutableArray<TemplateEntry> Entries(ImmutableArray<CssValue> items)
    {
        var entries = new List<TemplateEntry>();
        foreach (CssValue item in items)
        {
            switch (item)
            {
                case CssLineNames n:
                    entries.Add(new NamesEntry(n.Names));
                    break;
                case CssFunctionValue { Name: "repeat" } f when CommaArguments(f.Arguments) is [var count, var body]:
                    ImmutableArray<TemplateEntry> inner = Entries(Flatten(body));
                    entries.Add(count switch
                    {
                        CssKeyword { Name: "auto-fill" } => new RepeatEntry(0, true, false, inner),
                        CssKeyword { Name: "auto-fit" } => new RepeatEntry(0, false, true, inner),
                        CssInteger i => new RepeatEntry((int)Math.Max(1, i.Value), false, false, inner),
                        CssNumber num => new RepeatEntry((int)Math.Max(1, num.Value), false, false, inner),
                        _ => new RepeatEntry(1, false, false, inner),
                    });
                    break;
                default:
                    entries.Add(new TrackEntry(Track(item)));
                    break;
            }
        }

        return [.. entries];
    }

    private static TrackSize Track(CssValue v)
    {
        switch (v)
        {
            case CssFlex fr:
                return new TrackSize(Breadth.Auto, new Breadth(BreadthKind.Flex, Fr: fr.Value));
            case CssFunctionValue { Name: "minmax" } f when CommaArguments(f.Arguments) is [var min, var max]:
                return new TrackSize(Single(min), Single(max));
            case CssFunctionValue { Name: "fit-content" } f when CommaArguments(f.Arguments) is [var limit]:
                return new TrackSize(Breadth.Auto, new Breadth(BreadthKind.FitContent, CssSize.From(limit)));
            default:
                Breadth b = Single(v);
                return new TrackSize(b.Kind == BreadthKind.Flex ? Breadth.Auto : b, b);
        }
    }

    private static Breadth Single(CssValue v) => v switch
    {
        CssFlex fr => new Breadth(BreadthKind.Flex, Fr: fr.Value),
        CssKeyword { Name: "min-content" } => new Breadth(BreadthKind.MinContent),
        CssKeyword { Name: "max-content" } => new Breadth(BreadthKind.MaxContent),
        CssKeyword => Breadth.Auto,
        _ => CssSize.From(v) is { Kind: SizeKind.Length } size ? new Breadth(BreadthKind.Fixed, size) : Breadth.Auto,
    };
}
