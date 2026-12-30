using Kweb.Layout.Boxes;

namespace Kweb.Layout.Grid;

/// <summary>What a grid axis knows about its container before tracks are sized: used for the number of auto-repeat repetitions (7.2.3.2).</summary>
/// <param name="Size">Definite inner size of the container in this axis.</param>
/// <param name="Min">Definite minimum inner size.</param>
/// <param name="Max">Definite maximum inner size.</param>
/// <param name="Gap">The gap between tracks.</param>
internal readonly record struct AxisInput(double? Size, double? Min, double? Max, double Gap);

/// <summary>The grid of a container: explicit tracks, items and their placement, and the track list of the implicit grid.</summary>
internal sealed class GridSetup
{
    private GridSetup(LayoutBox box)
    {
        Box = box;
        Style = GridContainerStyle.From(box.Style);
    }

    public LayoutBox Box { get; }

    public GridContainerStyle Style { get; }

    public List<GridItem> Items { get; } = [];

    public List<LayoutBox> OutOfFlow { get; } = [];

    /// <summary>Per positioned child (same order as <see cref="OutOfFlow"/>) and axis: the lines of the implicit grid that bound its grid area, null for the padding edge (9.2).</summary>
    public List<(int? Start, int? End)[]> PositionedLines { get; } = [];

    public ExpandedTemplate[] Templates { get; } = new ExpandedTemplate[2];

    /// <summary>Index of the first explicit track in the implicit grid, per axis.</summary>
    public int[] Offset { get; } = new int[2];

    public int[] TrackCount { get; } = new int[2];

    /// <summary>Whether the track is an empty auto-fit track, which collapses (7.2.3.2).</summary>
    public bool[][] Collapsed { get; } = [[], []];

    public static GridSetup Create(LayoutBox box, AxisInput[] input)
    {
        var setup = new GridSetup(box);
        int index = 0;
        foreach (LayoutBox child in box.Children)
        {
            if (child.Style.IsOutOfFlow)
            {
                setup.OutOfFlow.Add(child);
            }
            else
            {
                setup.Items.Add(new GridItem(child, index++));
            }
        }

        // 6.? order: items are placed and painted in order-modified document order.
        List<GridItem> ordered = [.. setup.Items.OrderBy(i => i.Style.Order).ThenBy(i => i.Index)];
        setup.Items.Clear();
        setup.Items.AddRange(ordered);

        GridTemplate[] templates = [setup.Style.Columns, setup.Style.Rows];
        int[] explicitCount = new int[2];
        var names = new Dictionary<string, List<int>>[] { [], [] };
        for (int axis = 0; axis < 2; axis++)
        {
            templates[axis].Expand(AutoRepetitions(templates[axis], input[axis]), out ExpandedTemplate expanded);
            setup.Templates[axis] = expanded;
            explicitCount[axis] = Math.Max(expanded.Tracks.Count, axis == 0 ? setup.Style.Areas.Columns : setup.Style.Areas.Rows);
            for (int line = 0; line < expanded.LineNames.Count; line++)
            {
                foreach (string name in expanded.LineNames[line])
                {
                    Add(names[axis], name, line);
                }
            }
        }

        foreach ((string name, var a) in setup.Style.Areas.Areas)
        {
            Add(names[0], name + "-start", a.ColumnStart);
            Add(names[0], name + "-end", a.ColumnEnd);
            Add(names[1], name + "-start", a.RowStart);
            Add(names[1], name + "-end", a.RowEnd);
        }

        foreach (List<int> lines in names.SelectMany(n => n.Values))
        {
            lines.Sort();
        }

        var placer = new GridPlacer(setup.Items, explicitCount, names, setup.Style.ColumnFlow, setup.Style.Dense);
        (int First, int Last)[] extent = placer.Place();
        for (int axis = 0; axis < 2; axis++)
        {
            setup.Offset[axis] = -extent[axis].First;
            setup.TrackCount[axis] = extent[axis].Last - extent[axis].First;
            foreach (GridItem item in setup.Items)
            {
                item.Start[axis] += setup.Offset[axis];
            }

            // Empty tracks of an auto-fit repetition collapse.
            setup.Collapsed[axis] = new bool[setup.TrackCount[axis]];
            ExpandedTemplate t = setup.Templates[axis];
            if (t.AutoFit && t.AutoStart >= 0)
            {
                for (int i = t.AutoStart; i < t.AutoStart + t.AutoLength; i++)
                {
                    int at = i + setup.Offset[axis];
                    setup.Collapsed[axis][at] = !setup.Items.Any(x => x.Start[axis] <= at && x.End(axis) > at);
                }
            }
        }

        foreach (LayoutBox child in setup.OutOfFlow)
        {
            GridItemStyle placement = GridItemStyle.From(child);
            var lines = new (int? Start, int? End)[2];
            for (int axis = 0; axis < 2; axis++)
            {
                (int? start, int? end) = placer.ResolvePositioned(axis == 0 ? placement.ColumnStart : placement.RowStart, axis == 0 ? placement.ColumnEnd : placement.RowEnd, axis);
                lines[axis] = (Shift(start, setup, axis), Shift(end, setup, axis));
            }

            setup.PositionedLines.Add(lines);
        }

        return setup;
    }

    /// <summary>A line that lies outside the implicit grid does not create tracks: it is treated as auto (9.2).</summary>
    private static int? Shift(int? line, GridSetup setup, int axis) =>
        line is { } l && l + setup.Offset[axis] is var shifted && shifted >= 0 && shifted <= setup.TrackCount[axis] ? shifted : null;

    /// <summary>The tracks of an axis with their sizing functions resolved against <paramref name="basis"/>, and the gaps between them.</summary>
    public (List<Track> Tracks, double[] Gaps) BuildTracks(int axis, double? basis, double gap)
    {
        var tracks = new List<Track>(TrackCount[axis]);
        for (int i = 0; i < TrackCount[axis]; i++)
        {
            tracks.Add(Track.From(DefinitionAt(axis, i), basis, Collapsed[axis][i]));
        }

        double[] gaps = new double[Math.Max(0, tracks.Count - 1)];
        Array.Fill(gaps, gap);

        // The gutters on either side of a collapsed track collapse into one.
        for (int i = 0; i < tracks.Count; i++)
        {
            if (tracks[i].Collapsed)
            {
                if (i < gaps.Length)
                {
                    gaps[i] = 0;
                }
                else if (i > 0)
                {
                    gaps[i - 1] = 0;
                }
            }
        }

        return (tracks, gaps);
    }

    /// <summary>The track size at an index of the implicit grid (explicit template, else the grid-auto-* pattern; 7.6).</summary>
    public TrackSize DefinitionAt(int axis, int index)
    {
        int rel = index - Offset[axis];
        List<TrackSize> template = Templates[axis].Tracks;
        if (rel >= 0 && rel < template.Count)
        {
            return template[rel];
        }

        var autos = axis == 0 ? Style.AutoColumns : Style.AutoRows;
        int j = rel < 0 ? rel : rel - template.Count;
        return autos[((j % autos.Length) + autos.Length) % autos.Length];
    }

    private static void Add(Dictionary<string, List<int>> map, string name, int line)
    {
        if (!map.TryGetValue(name, out List<int>? list))
        {
            map[name] = list = [];
        }

        if (!list.Contains(line))
        {
            list.Add(line);
        }
    }

    /// <summary>7.2.3.2 Repeat-to-fill: the number of repetitions of an auto-fill or auto-fit notation.</summary>
    private static int AutoRepetitions(GridTemplate template, AxisInput axis)
    {
        RepeatEntry? repeat = template.AutoRepeat;
        if (repeat is null)
        {
            return 0;
        }

        double? basis = axis.Size ?? axis.Max ?? axis.Min;
        static double? Px(Breadth b, double? basis) => b.Kind == BreadthKind.Fixed ? b.Size.Resolve(basis is { } v ? LayoutUnit.FromDouble(v) : null)?.ToDouble() : null;
        static double SizeOf(TrackSize t, double? basis)
        {
            double? max = Px(t.Max, basis), min = Px(t.Min, basis);
            return max is { } a && min is { } b ? Math.Max(a, b) : max ?? min ?? 0;
        }

        double fixedSum = 0;
        int fixedCount = 0;
        void Count(IEnumerable<TemplateEntry> entries, int times)
        {
            foreach (TemplateEntry e in entries)
            {
                switch (e)
                {
                    case TrackEntry t:
                        fixedSum += SizeOf(t.Size, basis) * times;
                        fixedCount += times;
                        break;
                    case RepeatEntry { IsAuto: false } r:
                        Count(r.Body, times * r.Count);
                        break;
                }
            }
        }

        Count(template.Entries, 1);
        List<TrackSize> body = [.. repeat.Body.OfType<TrackEntry>().Select(t => t.Size)];
        if (body.Count == 0)
        {
            return 1;
        }

        double bodySize = Math.Max(1, body.Sum(t => SizeOf(t, basis)));

        double Total(int k) => fixedSum + (k * bodySize) + (axis.Gap * Math.Max(0, fixedCount + (k * body.Count) - 1));
        if (axis.Size is null && axis.Max is null && axis.Min is null)
        {
            return 1;
        }

        if (axis.Size is { } || axis.Max is { })
        {
            double limit = axis.Size ?? axis.Max!.Value;
            int k = 1;
            while (k < 100000 && Total(k + 1) <= limit + 1e-6)
            {
                k++;
            }

            return k;
        }

        double min = axis.Min!.Value;
        int smallest = 1;
        while (smallest < 100000 && Total(smallest) < min - 1e-6)
        {
            smallest++;
        }

        return smallest;
    }
}
