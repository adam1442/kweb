namespace Kweb.Layout.Tests.Flex;

/// <summary>
/// An independent, deliberately naive implementation of css-flexbox-1 section 9 used as the oracle of the differential
/// tests. It shares no code with <c>Kweb.Layout</c>: plain doubles, flex coordinates (main start, cross start) and one
/// loop per step of the specification. Only what the generated containers use is modelled: empty items (so the content
/// size is zero), border-box items, definite container sizes (a row container may have an automatic height), gaps,
/// order, wrapping, content and item alignment without baselines or auto margins.
/// </summary>
internal static class NaiveFlex
{
    public sealed record Item(
        int Index, int Order, double Grow, double Shrink, double? Basis, double? Width, double? Height, double? MinMain, double? MaxMain,
        double MarginLeft, double MarginTop, double MarginRight, double MarginBottom, double BorderPaddingHorizontal, double BorderPaddingVertical);

    public sealed record Container(
        bool Row, bool Reverse, string Wrap, string Justify, string AlignItems, string AlignContent, double ColumnGap, double RowGap,
        double Width, double? Height);

    public readonly record struct Rect(double X, double Y, double Width, double Height);

    private sealed class Box
    {
        public required Item Source { get; init; }
        public double MainBp, CrossBp, MarginMainStart, MarginMainEnd, MarginCrossStart, MarginCrossEnd;
        public double Base, Min, Max, Hypothetical, Target, HypotheticalCross, UsedCross, MainStart, CrossStart;
        public bool Frozen;

        public double Outer => Target + MarginMainStart + MarginMainEnd;
    }

    /// <returns>The border boxes (relative to the content box of the container, indexed by source order) or null when the
    /// case depends on behaviour this oracle does not model (lines overflowing with distributed content alignment).</returns>
    public static (Rect[] Items, double InnerHeight)? Layout(Container c, IReadOnlyList<Item> items)
    {
        bool row = c.Row;
        double innerMain = row ? c.Width : c.Height!.Value;
        double? definiteCross = row ? c.Height : c.Width;
        double mainGap = row ? c.ColumnGap : c.RowGap, crossGap = row ? c.RowGap : c.ColumnGap;
        bool wrapReverse = c.Wrap == "wrap-reverse";

        // 9.2 Line length determination: flex base size and hypothetical main size.
        var boxes = new List<Box>();
        foreach (Item i in items.OrderBy(i => i.Order).ThenBy(i => i.Index))
        {
            var b = new Box { Source = i };
            b.MainBp = row ? i.BorderPaddingHorizontal : i.BorderPaddingVertical;
            b.CrossBp = row ? i.BorderPaddingVertical : i.BorderPaddingHorizontal;
            (b.MarginMainStart, b.MarginMainEnd) = row ? (i.MarginLeft, i.MarginRight) : (i.MarginTop, i.MarginBottom);
            (b.MarginCrossStart, b.MarginCrossEnd) = row ? (i.MarginTop, i.MarginBottom) : (i.MarginLeft, i.MarginRight);
            // The start margin is the one on the flex-start side: reversed axes swap the physical margins.
            if (c.Reverse)
            {
                (b.MarginMainStart, b.MarginMainEnd) = (b.MarginMainEnd, b.MarginMainStart);
            }

            if (wrapReverse)
            {
                (b.MarginCrossStart, b.MarginCrossEnd) = (b.MarginCrossEnd, b.MarginCrossStart);
            }

            double? specifiedMain = row ? i.Width : i.Height;
            b.Base = Math.Max(i.Basis ?? specifiedMain ?? 0, b.MainBp);
            // The content of an item is empty: its content-based minimum is zero, so the automatic minimum is the border box.
            b.Min = Math.Max(i.MinMain ?? 0, b.MainBp);
            b.Max = i.MaxMain is { } max ? Math.Max(max, b.MainBp) : double.PositiveInfinity;
            b.Hypothetical = Math.Max(b.Min, Math.Min(b.Base, b.Max));
            b.Target = b.Hypothetical;
            boxes.Add(b);
        }

        // 9.3 Main size determination: collect the items into flex lines.
        var lines = new List<List<Box>>();
        double lineSum = 0;
        foreach (Box b in boxes)
        {
            double outer = b.Hypothetical + b.MarginMainStart + b.MarginMainEnd;
            if (lines.Count == 0 || (c.Wrap != "nowrap" && lines[^1].Count > 0 && lineSum + mainGap + outer > innerMain))
            {
                lines.Add([]);
                lineSum = 0;
            }

            lineSum += (lines[^1].Count == 0 ? 0 : mainGap) + outer;
            lines[^1].Add(b);
        }

        // 9.7 Resolving flexible lengths.
        foreach (List<Box> line in lines)
        {
            ResolveFlexibleLengths(line, innerMain, mainGap);
        }

        // 9.4 Cross size determination.
        foreach (Box b in boxes)
        {
            double? specifiedCross = row ? b.Source.Height : b.Source.Width;
            b.HypotheticalCross = Math.Max(specifiedCross ?? 0, b.CrossBp);
        }

        var lineCross = new List<double>();
        foreach (List<Box> line in lines)
        {
            lineCross.Add(c.Wrap == "nowrap" && definiteCross is { } d
                ? d
                : line.Max(b => b.HypotheticalCross + b.MarginCrossStart + b.MarginCrossEnd));
        }

        double linesTotal = lineCross.Sum() + crossGap * (lines.Count - 1);
        double innerCross = definiteCross ?? linesTotal;
        double freeCross = innerCross - linesTotal;
        bool multiLine = c.Wrap != "nowrap";
        if (multiLine && freeCross < 0 && c.AlignContent is "space-between" or "space-around" or "space-evenly")
        {
            return null;
        }

        // 9.6 step 15 and 9.4 step 15: align-content distributes the free cross space between the lines.
        double lineOffset = 0, lineSpacing = 0;
        if (multiLine)
        {
            switch (c.AlignContent)
            {
                case "stretch" when freeCross > 0:
                    for (int i = 0; i < lineCross.Count; i++)
                    {
                        lineCross[i] += freeCross / lineCross.Count;
                    }

                    break;
                case "flex-end":
                    lineOffset = freeCross;
                    break;
                case "center":
                    lineOffset = freeCross / 2;
                    break;
                case "space-between" when lines.Count > 1:
                    lineSpacing = freeCross / (lines.Count - 1);
                    break;
                case "space-around":
                    lineSpacing = freeCross / lines.Count;
                    lineOffset = lineSpacing / 2;
                    break;
                case "space-evenly":
                    lineSpacing = freeCross / (lines.Count + 1);
                    lineOffset = lineSpacing;
                    break;
            }
        }

        // 9.5 Main-axis alignment and 9.6 cross-axis alignment, in flex coordinates.
        double linePosition = lineOffset;
        for (int l = 0; l < lines.Count; l++)
        {
            List<Box> line = lines[l];
            double free = innerMain - mainGap * (line.Count - 1) - line.Sum(b => b.Outer);
            double offset = 0, spacing = 0;
            switch (c.Justify)
            {
                case "flex-end":
                    offset = free;
                    break;
                case "center":
                    offset = free / 2;
                    break;
                case "space-between" when free > 0 && line.Count > 1:
                    spacing = free / (line.Count - 1);
                    break;
                case "space-around" when free > 0:
                    spacing = free / line.Count;
                    offset = spacing / 2;
                    break;
                case "space-evenly" when free > 0:
                    spacing = free / (line.Count + 1);
                    offset = spacing;
                    break;
            }

            double position = offset;
            foreach (Box b in line)
            {
                b.MainStart = position + b.MarginMainStart;
                position += b.Outer + mainGap + spacing;
                bool stretch = c.AlignItems == "stretch" && (row ? b.Source.Height : b.Source.Width) is null;
                b.UsedCross = stretch ? Math.Max(lineCross[l] - b.MarginCrossStart - b.MarginCrossEnd, b.CrossBp) : b.HypotheticalCross;
                double outerCross = b.UsedCross + b.MarginCrossStart + b.MarginCrossEnd;
                b.CrossStart = linePosition + b.MarginCrossStart + c.AlignItems switch
                {
                    "flex-end" => lineCross[l] - outerCross,
                    "center" => (lineCross[l] - outerCross) / 2,
                    _ => 0,
                };
            }

            linePosition += lineCross[l] + crossGap + lineSpacing;
        }

        // Make the flex coordinates physical: reversed main axis and wrap-reverse mirror them.
        var result = new Rect[items.Count];
        foreach (Box b in boxes)
        {
            double main = c.Reverse ? innerMain - b.MainStart - b.Target : b.MainStart;
            double cross = wrapReverse ? innerCross - b.CrossStart - b.UsedCross : b.CrossStart;
            result[b.Source.Index] = row ? new Rect(main, cross, b.Target, b.UsedCross) : new Rect(cross, main, b.UsedCross, b.Target);
        }

        return (result, row ? innerCross : innerMain);
    }

    private static void ResolveFlexibleLengths(List<Box> line, double innerMain, double gap)
    {
        double gaps = gap * (line.Count - 1);
        bool growing = line.Sum(b => b.Hypothetical + b.MarginMainStart + b.MarginMainEnd) + gaps < innerMain;
        double Factor(Box b) => growing ? b.Source.Grow : b.Source.Shrink;
        foreach (Box b in line)
        {
            b.Frozen = Factor(b) == 0 || (growing && b.Base > b.Hypothetical) || (!growing && b.Base < b.Hypothetical);
            b.Target = b.Frozen ? b.Hypothetical : b.Base;
        }

        double initialFree = innerMain - gaps - line.Sum(b => (b.Frozen ? b.Target : b.Base) + b.MarginMainStart + b.MarginMainEnd);
        while (line.Any(b => !b.Frozen))
        {
            double remaining = innerMain - gaps - line.Sum(b => (b.Frozen ? b.Target : b.Base) + b.MarginMainStart + b.MarginMainEnd);
            List<Box> open = [.. line.Where(b => !b.Frozen)];
            double factorSum = open.Sum(Factor);
            if (factorSum < 1 && Math.Abs(initialFree * factorSum) < Math.Abs(remaining))
            {
                remaining = initialFree * factorSum;
            }

            if (remaining != 0)
            {
                if (growing)
                {
                    foreach (Box b in open)
                    {
                        b.Target = b.Base + remaining * b.Source.Grow / factorSum;
                    }
                }
                else
                {
                    double scaledSum = open.Sum(b => b.Source.Shrink * (b.Base - b.MainBp));
                    foreach (Box b in open.Where(_ => scaledSum > 0))
                    {
                        b.Target = b.Base - -remaining * (b.Source.Shrink * (b.Base - b.MainBp)) / scaledSum;
                    }
                }
            }

            double violation = 0;
            var clamped = new Dictionary<Box, double>();
            foreach (Box b in open)
            {
                double value = Math.Max(b.Min, Math.Min(b.Target, b.Max));
                clamped[b] = value - b.Target;
                violation += value - b.Target;
                b.Target = value;
            }

            foreach (Box b in open)
            {
                if (violation == 0 || (violation > 0 && clamped[b] > 0) || (violation < 0 && clamped[b] < 0))
                {
                    b.Frozen = true;
                }
            }
        }
    }
}
