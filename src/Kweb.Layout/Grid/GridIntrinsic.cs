using Kweb.Layout.Block;
using Kweb.Layout.Boxes;

namespace Kweb.Layout.Grid;

/// <summary>Column-axis size contributions of grid items (css-grid-1 6.6 and 11.5) and the intrinsic widths of grid containers (css-grid-1 11.1, css-sizing-3).</summary>
internal static class GridIntrinsic
{
    /// <summary>The min-content and max-content content-box widths of a grid container: its columns sized under each constraint.</summary>
    public static (LayoutUnit Min, LayoutUnit Max) Of(LayoutBox box)
    {
        double gap = box.Style.ColumnGap.Resolve(null)?.ToDouble() ?? 0;
        double? minimum = ContentLimit(box, box.Style.MinWidth), maximum = ContentLimit(box, box.Style.MaxWidth);
        GridSetup grid = GridSetup.Create(box, [new AxisInput(null, minimum is > 0 ? minimum : null, maximum, gap), new AxisInput(null, null, null, 0)]);
        LayoutUnit Measure(SizingMode mode)
        {
            (List<Track> tracks, double[] gaps) = grid.BuildTracks(0, null, gap);
            var sizer = new TrackSizer(tracks, gaps, [.. grid.Items.Select(i => ColumnItem(i, tracks, gaps))], mode, 0);
            sizer.Run();
            return LayoutUnit.FromDouble(tracks.Sum(t => t.Base) + sizer.GapTotal);
        }

        LayoutUnit min = Measure(SizingMode.MinContent);
        return (min, LayoutUnit.Max(min, Measure(SizingMode.MaxContent)));
    }

    private static double? ContentLimit(LayoutBox box, CssSize size)
    {
        if (size.Kind != SizeKind.Length || size.Resolve(null) is not { } value)
        {
            return null;
        }

        LayoutUnit sides = (box.Style.Border + Sizing.Padding(box, null)).Horizontal;
        return box.Style.BorderBox ? Math.Max(0, (value - sides).ToDouble()) : value.ToDouble();
    }

    /// <summary>6.6 and 11.5: the contributions of an item to the column tracks it spans.</summary>
    public static SizingItem ColumnItem(GridItem item, List<Track> columns, double[] gaps)
    {
        List<Track> spanned = columns.GetRange(item.Start[0], item.Span[0]);
        bool autoMinimum = !item.Style.IsScrollContainer && spanned.Any(t => t.MinKind == BreadthKind.Auto)
            && (spanned.Count == 1 || !spanned.Any(t => t.IsFlex));
        (LayoutUnit Min, LayoutUnit Max)? contribution = null;
        (LayoutUnit Min, LayoutUnit Max) Get() => contribution ??= Sizing.Contribution(item.Box);
        return new SizingItem(
            item.Start[0],
            item.End(0),
            () => InlineMinimum(item, autoMinimum, Get(), FixedSpanLimit(spanned, gaps, item.Start[0])).ToDouble(),
            () => Get().Min.ToDouble(),
            () => Get().Max.ToDouble());
    }

    /// <summary>The minimum contribution (11.5): the used minimum size as the preferred size when that is automatic, else the min-content contribution.</summary>
    private static LayoutUnit InlineMinimum(GridItem item, bool autoMinimum, (LayoutUnit Min, LayoutUnit Max) contribution, double? limit)
    {
        LayoutStyle s = item.Style;
        LayoutUnit sides = (s.Border + Sizing.Padding(item.Box, null)).Horizontal;
        LayoutUnit margins = Sizing.Margins(item.Box, null).Horizontal;
        bool automatic = s.Width.Kind is SizeKind.Auto or SizeKind.Stretch or SizeKind.FitContent || s.Width.HasPercent;
        if (!automatic)
        {
            return contribution.Min;
        }

        if (s.MinWidth.Kind == SizeKind.Length && s.MinWidth.Resolve(null) is { } fixedMinimum)
        {
            return LayoutUnit.Max(Sizing.ToBorderBox(s, fixedMinimum, sides), sides) + margins;
        }

        if (!autoMinimum)
        {
            return sides + margins;
        }

        // 6.6: with only fixed maximums in the span, the automatic minimum is clamped to what fits the span (never below the box's own sides).
        return limit is { } cap ? LayoutUnit.Max(sides + margins, LayoutUnit.Min(contribution.Min, LayoutUnit.FromDouble(cap) + margins + sides)) : contribution.Min;
    }

    /// <summary>6.6: the stretch fit into the grid area of an item whose spanned tracks all have a fixed maximum (null otherwise).</summary>
    public static double? FixedSpanLimit(List<Track> spanned, double[] gaps, int first)
    {
        if (!spanned.All(t => t.MaxKind == BreadthKind.Fixed))
        {
            return null;
        }

        // The sum of the maximums plus the gutters between the spanned tracks (gaps[i] lies between track i and i + 1).
        double gutters = 0;
        for (int i = first; i < first + spanned.Count - 1 && i < gaps.Length; i++)
        {
            gutters += gaps[i];
        }

        return spanned.Sum(t => t.MaxPx) + gutters;
    }
}
