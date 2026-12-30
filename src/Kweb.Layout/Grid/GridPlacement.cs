using Kweb.Layout.Boxes;

namespace Kweb.Layout.Grid;

/// <summary>A grid item with its resolved placement (axis 0 = columns, axis 1 = rows; lines are 0-based, 0 = the first explicit line).</summary>
internal sealed class GridItem(LayoutBox box, int index)
{
    public LayoutBox Box { get; } = box;

    public LayoutStyle Style { get; } = box.Style;

    public GridItemStyle Placement { get; } = GridItemStyle.From(box);

    public int Index { get; } = index;

    public int[] Start { get; } = new int[2];

    public int[] Span { get; } = [1, 1];

    public bool[] Definite { get; } = new bool[2];

    /// <summary>Extra start / end margin in the block axis that aligns baselines (11.5 step 1).</summary>
    public double ShimStart { get; set; }

    public double ShimEnd { get; set; }

    public int End(int axis) => Start[axis] + Span[axis];
}

/// <summary>css-grid-1 8 Placing Grid Items: line resolution (8.3, 8.4) and the auto-placement algorithm (8.5).</summary>
internal sealed class GridPlacer(List<GridItem> items, int[] explicitCount, Dictionary<string, List<int>>[] names, bool columnFlow, bool dense)
{
    private readonly HashSet<(int Column, int Row)> _occupied = [];

    /// <summary>Resolves the placement of every item; returns, per axis, the first and the last line of the implicit grid.</summary>
    public (int First, int Last)[] Place()
    {
        foreach (GridItem item in items)
        {
            ResolveAxis(item, 0, item.Placement.ColumnStart, item.Placement.ColumnEnd);
            ResolveAxis(item, 1, item.Placement.RowStart, item.Placement.RowEnd);
        }

        int minor = columnFlow ? 1 : 0, major = 1 - minor;

        // 8.5 step 1: items with a definite position in both axes.
        foreach (GridItem item in items.Where(i => i.Definite[0] && i.Definite[1]))
        {
            Occupy(item);
        }

        // Step 2: items locked to a row (a column for column flow); sparse packing never goes back past an earlier item of the same row.
        var cursors = new Dictionary<int, int>();
        foreach (GridItem item in items.Where(i => i.Definite[major] && !i.Definite[minor]))
        {
            int at = !dense && cursors.TryGetValue(item.Start[major], out int c) ? c : 0;
            while (Overlaps(item, minor, at, major, item.Start[major]))
            {
                at++;
            }

            item.Start[minor] = at;
            item.Definite[minor] = true;
            cursors[item.Start[major]] = at + item.Span[minor];
            Occupy(item);
        }

        // Step 3: the size of the implicit grid in the minor axis.
        int minorFirst = Math.Min(0, items.Where(i => i.Definite[minor]).Select(i => i.Start[minor]).DefaultIfEmpty(0).Min());
        int minorLast = Math.Max(explicitCount[minor], items.Where(i => i.Definite[minor]).Select(i => i.End(minor)).DefaultIfEmpty(0).Max());
        int largest = items.Where(i => !i.Definite[minor]).Select(i => i.Span[minor]).DefaultIfEmpty(0).Max();
        minorLast = Math.Max(minorLast, minorFirst + largest);
        int majorFirst = Math.Min(0, items.Where(i => i.Definite[major]).Select(i => i.Start[major]).DefaultIfEmpty(0).Min());

        // Step 4: the remaining items, in order-modified document order, with the auto-placement cursor.
        int cursorMajor = majorFirst, cursorMinor = minorFirst;
        foreach (GridItem item in items.Where(i => !(i.Definite[0] && i.Definite[1])).ToList())
        {
            if (item.Definite[minor])
            {
                if (dense)
                {
                    cursorMajor = majorFirst;
                }
                else if (item.Start[minor] < cursorMinor)
                {
                    cursorMajor++;
                }

                cursorMinor = item.Start[minor];
                while (Overlaps(item, minor, cursorMinor, major, cursorMajor))
                {
                    cursorMajor++;
                }
            }
            else
            {
                if (dense)
                {
                    (cursorMajor, cursorMinor) = (majorFirst, minorFirst);
                }

                while (true)
                {
                    bool found = false;
                    for (; cursorMinor + item.Span[minor] <= minorLast; cursorMinor++)
                    {
                        if (!Overlaps(item, minor, cursorMinor, major, cursorMajor))
                        {
                            found = true;
                            break;
                        }
                    }

                    if (found)
                    {
                        break;
                    }

                    cursorMajor++;
                    cursorMinor = minorFirst;
                }
            }

            item.Start[minor] = cursorMinor;
            item.Start[major] = cursorMajor;
            item.Definite[0] = item.Definite[1] = true;
            Occupy(item);
        }

        return
        [
            (Math.Min(0, items.Select(i => i.Start[0]).DefaultIfEmpty(0).Min()), Math.Max(explicitCount[0], items.Select(i => i.End(0)).DefaultIfEmpty(0).Max())),
            (Math.Min(0, items.Select(i => i.Start[1]).DefaultIfEmpty(0).Min()), Math.Max(explicitCount[1], items.Select(i => i.End(1)).DefaultIfEmpty(0).Max())),
        ];
    }

    private bool Overlaps(GridItem item, int minor, int minorAt, int major, int majorAt)
    {
        for (int a = 0; a < item.Span[minor]; a++)
        {
            for (int b = 0; b < item.Span[major]; b++)
            {
                if (_occupied.Contains(minor == 0 ? (minorAt + a, majorAt + b) : (majorAt + b, minorAt + a)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void Occupy(GridItem item)
    {
        for (int c = item.Start[0]; c < item.End(0); c++)
        {
            for (int r = item.Start[1]; r < item.End(1); r++)
            {
                _occupied.Add((c, r));
            }
        }
    }

    // ---- 8.3 and 8.4: resolving grid positions to lines ----------------------------------------------------------------

    private void ResolveAxis(GridItem item, int axis, GridLine start, GridLine end)
    {
        if (start.IsSpan && end.IsSpan)
        {
            end = GridLine.Auto;
        }

        int SpanCount(GridLine l) => l.Number > 0 ? l.Number : 1;
        int? startLine = Definite(start, axis, true), endLine = Definite(end, axis, false);
        item.Definite[axis] = true;
        if (startLine is { } s && endLine is { } e)
        {
            if (s > e)
            {
                (s, e) = (e, s);
            }

            item.Start[axis] = s;
            item.Span[axis] = Math.Max(1, e - s);
        }
        else if (startLine is { } s2 && end.IsSpan)
        {
            item.Start[axis] = s2;
            item.Span[axis] = LineAfter(axis, s2, SpanCount(end), end.Name) - s2;
        }
        else if (endLine is { } e2 && start.IsSpan)
        {
            int from = LineBefore(axis, e2, SpanCount(start), start.Name);
            item.Start[axis] = from;
            item.Span[axis] = e2 - from;
        }
        else if (startLine is { } s3)
        {
            item.Start[axis] = s3;
            item.Span[axis] = 1;
        }
        else if (endLine is { } e3)
        {
            item.Start[axis] = e3 - 1;
            item.Span[axis] = 1;
        }
        else
        {
            item.Definite[axis] = false;
            item.Span[axis] = start.IsSpan ? SpanCount(start) : end.IsSpan ? SpanCount(end) : 1;
        }

        item.Span[axis] = Math.Max(1, item.Span[axis]);
    }

    /// <summary>
    /// css-grid-1 9.2: the lines (0-based, counted from the first explicit line) that bound the containing block of an absolutely
    /// positioned child. A null line is the padding edge: <c>auto</c>, and a named line that does not exist, which is treated as auto
    /// instead of creating implicit lines.
    /// </summary>
    public (int? Start, int? End) ResolvePositioned(GridLine start, GridLine end, int axis)
    {
        int? startLine = Known(start, axis, true), endLine = Known(end, axis, false);
        if (startLine is null && endLine is { } e && start.IsSpan && start.Name is null)
        {
            startLine = LineBefore(axis, e, start.Number > 0 ? start.Number : 1, null);
        }
        else if (endLine is null && startLine is { } s && end.IsSpan && end.Name is null)
        {
            endLine = LineAfter(axis, s, end.Number > 0 ? end.Number : 1, null);
        }

        if (startLine is { } a && endLine is { } b && a > b)
        {
            (startLine, endLine) = (b, a);
        }

        return (startLine, endLine);
    }

    private int? Known(GridLine line, int axis, bool isStart)
    {
        if (line.Name is not null && !line.IsSpan
            && !names[axis].ContainsKey(line.Name) && !(line.Number == 0 && names[axis].ContainsKey(line.Name + (isStart ? "-start" : "-end"))))
        {
            return null;
        }

        return Definite(line, axis, isStart);
    }

    /// <summary>The 0-based line a non-span, non-auto value names; null for auto and spans.</summary>
    private int? Definite(GridLine line, int axis, bool isStart)
    {
        if (line.IsAuto || line.IsSpan || (line.Number == 0 && line.Name is null))
        {
            return null;
        }

        int count = explicitCount[axis];
        if (line.Name is null)
        {
            return line.Number > 0 ? line.Number - 1 : count + 1 + line.Number;
        }

        // An identifier alone first tries the implicit lines of a named area: name-start for starts, name-end for ends.
        if (line.Number == 0 && names[axis].TryGetValue(line.Name + (isStart ? "-start" : "-end"), out List<int>? edge) && edge.Count > 0)
        {
            return edge[0];
        }

        int n = line.Number == 0 ? 1 : line.Number;
        names[axis].TryGetValue(line.Name, out List<int>? found);
        found ??= [];
        if (n > 0)
        {
            return n <= found.Count ? found[n - 1] : count + (n - found.Count);
        }

        int m = -n;
        return m <= found.Count ? found[found.Count - m] : -(m - found.Count);
    }

    private int LineAfter(int axis, int from, int n, string? name)
    {
        if (name is null)
        {
            return from + n;
        }

        List<int> after = names[axis].TryGetValue(name, out List<int>? all) ? [.. all.Where(l => l > from)] : [];
        return n <= after.Count ? after[n - 1] : Math.Max(from, explicitCount[axis]) + (n - after.Count);
    }

    private int LineBefore(int axis, int to, int n, string? name)
    {
        if (name is null)
        {
            return to - n;
        }

        List<int> before = names[axis].TryGetValue(name, out List<int>? all) ? [.. all.Where(l => l < to)] : [];
        return n <= before.Count ? before[before.Count - n] : Math.Min(to, 0) - (n - before.Count);
    }
}
