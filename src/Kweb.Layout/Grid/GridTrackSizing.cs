namespace Kweb.Layout.Grid;

/// <summary>How the available space of an axis constrains track sizing (css-grid-1 11.3, 11.6, 11.7).</summary>
internal enum SizingMode
{
    /// <summary>The grid container has a definite inner size in this axis.</summary>
    Definite,

    /// <summary>The inner size is indefinite (an automatic block size): the grid is as large as its tracks.</summary>
    Indefinite,

    /// <summary>The container is sized under a min-content constraint.</summary>
    MinContent,

    /// <summary>The container is sized under a max-content constraint.</summary>
    MaxContent,
}

/// <summary>A grid track with its sizing functions resolved against the container (percentages are px or auto when indefinite).</summary>
internal sealed class Track
{
    public BreadthKind MinKind { get; init; }

    public BreadthKind MaxKind { get; init; }

    public double MinPx { get; init; }

    public double MaxPx { get; init; }

    public double Fr { get; init; }

    /// <summary>The resolved fit-content() limit in px.</summary>
    public double FitPx { get; init; } = double.PositiveInfinity;

    public double Base { get; set; }

    public double Limit { get; set; } = double.PositiveInfinity;

    public bool InfinitelyGrowable { get; set; }

    public double Planned { get; set; }

    public bool Collapsed { get; init; }

    public bool IsFlex => MaxKind == BreadthKind.Flex;

    public bool HasIntrinsicMin => MinKind is BreadthKind.Auto or BreadthKind.MinContent or BreadthKind.MaxContent;

    public bool HasIntrinsicMax => MaxKind is BreadthKind.Auto or BreadthKind.MinContent or BreadthKind.MaxContent or BreadthKind.FitContent;

    /// <summary>The fixed maximum, which is the argument of fit-content(); null for other functions.</summary>
    public double? FixedMax => MaxKind == BreadthKind.Fixed ? MaxPx : MaxKind == BreadthKind.FitContent ? FitPx : null;

    /// <summary>Resolves a track size; percentages against an indefinite size behave as auto (11.4).</summary>
    public static Track From(TrackSize size, double? basis, bool collapsed)
    {
        if (collapsed)
        {
            return new Track { MinKind = BreadthKind.Fixed, MaxKind = BreadthKind.Fixed, Collapsed = true };
        }

        (BreadthKind minKind, double minPx) = Fixed(size.Min, basis);
        (BreadthKind maxKind, double maxPx) = Fixed(size.Max, basis);
        double fit = double.PositiveInfinity;
        if (size.Max.Kind == BreadthKind.FitContent)
        {
            if (size.Max.Size.Resolve(basis is { } b ? Kweb.Layout.LayoutUnit.FromDouble(b) : null) is { } limit)
            {
                fit = Math.Max(0, limit.ToDouble());
            }
            else
            {
                maxKind = BreadthKind.MaxContent;
            }
        }

        return new Track { MinKind = minKind, MaxKind = maxKind, MinPx = minPx, MaxPx = maxPx, Fr = size.Max.Fr, FitPx = fit };
    }

    private static (BreadthKind Kind, double Px) Fixed(Breadth breadth, double? basis)
    {
        if (breadth.Kind != BreadthKind.Fixed)
        {
            return (breadth.Kind, 0);
        }

        return breadth.Size.Resolve(basis is { } b ? Kweb.Layout.LayoutUnit.FromDouble(b) : null) is { } px
            ? (BreadthKind.Fixed, Math.Max(0, px.ToDouble()))
            : (BreadthKind.Auto, 0);
    }
}

/// <summary>A grid item in one axis: the tracks it spans and its size contributions (margin box sizes, lazily computed).</summary>
internal sealed class SizingItem(int start, int end, Func<double> minimum, Func<double> minContent, Func<double> maxContent)
{
    private double? _minimum, _minContent, _maxContent;

    public int Start { get; } = start;

    public int End { get; } = end;

    public int Span => End - Start;

    public double Minimum => _minimum ??= Math.Max(0, minimum());

    public double MinContent => _minContent ??= Math.Max(Minimum, minContent());

    public double MaxContent => _maxContent ??= Math.Max(MinContent, maxContent());
}

/// <summary>
/// css-grid-1 section 11 "Grid Layout Algorithm" for one axis. The step numbers are those of the current Working Draft (11.x);
/// the Candidate Recommendation of 2020 numbers the same steps 12.x. Sizes are border-box margin-box contributions in px.
/// </summary>
internal sealed class TrackSizer(List<Track> tracks, double[] gaps, List<SizingItem> items, SizingMode mode, double available)
{
    private const double Epsilon = 1e-7;

    private bool UnderContentConstraint => mode is SizingMode.MinContent or SizingMode.MaxContent;

    public double GapTotal => gaps.Sum();

    /// <summary>Runs 11.4 to 11.7 (11.8 is <see cref="StretchAutoTracks"/>, which needs the final container size).</summary>
    public void Run()
    {
        InitializeTrackSizes();
        ResolveIntrinsicTrackSizes();
        MaximizeTracks();
        ExpandFlexibleTracks();
    }

    private double GapsBetween(int start, int end)
    {
        double sum = 0;
        for (int i = start; i < end - 1; i++)
        {
            sum += gaps[i];
        }

        return sum;
    }

    // ---- 11.4 Initialize Track Sizes ----------------------------------------------------------------------------------

    private void InitializeTrackSizes()
    {
        foreach (Track t in tracks)
        {
            t.Base = t.MinKind == BreadthKind.Fixed ? t.MinPx : 0;
            t.Limit = t.MaxKind == BreadthKind.Fixed ? t.MaxPx : double.PositiveInfinity;
            if (t.Limit < t.Base)
            {
                t.Limit = t.Base;
            }

            t.InfinitelyGrowable = false;
        }
    }

    // ---- 11.5 Resolve Intrinsic Track Sizes ---------------------------------------------------------------------------

    private bool CrossesFlex(SizingItem item) => Spanned(item).Any(t => t.IsFlex);

    private List<Track> Spanned(SizingItem item) => tracks.GetRange(item.Start, item.Span);

    /// <summary>The limited min-/max-content contribution: capped by the fixed max functions when the item spans only such tracks, floored by the minimum contribution.</summary>
    private double Limited(SizingItem item, double contribution)
    {
        List<Track> spanned = Spanned(item);
        if (spanned.All(t => t.FixedMax is not null))
        {
            contribution = Math.Min(contribution, spanned.Sum(t => t.FixedMax!.Value) + GapsBetween(item.Start, item.End));
        }

        return Math.Max(contribution, item.Minimum);
    }

    private void ResolveIntrinsicTrackSizes()
    {
        // 11.5 step 2: size tracks to fit non-spanning items.
        for (int i = 0; i < tracks.Count; i++)
        {
            Track t = tracks[i];
            if (t.IsFlex || !(t.HasIntrinsicMin || t.HasIntrinsicMax))
            {
                continue;
            }

            List<SizingItem> here = items.Where(x => x.Span == 1 && x.Start == i).ToList();
            if (here.Count == 0)
            {
                continue;
            }

            switch (t.MinKind)
            {
                case BreadthKind.MinContent:
                    t.Base = here.Max(x => x.MinContent);
                    break;
                case BreadthKind.MaxContent:
                    t.Base = here.Max(x => x.MaxContent);
                    break;
                case BreadthKind.Auto:
                    t.Base = UnderContentConstraint ? here.Max(x => Limited(x, x.MinContent)) : here.Max(x => x.Minimum);
                    break;
            }

            switch (t.MaxKind)
            {
                case BreadthKind.MinContent:
                    t.Limit = here.Max(x => x.MinContent);
                    break;
                case BreadthKind.MaxContent or BreadthKind.Auto:
                    t.Limit = here.Max(x => x.MaxContent);
                    break;
                case BreadthKind.FitContent:
                    t.Limit = Math.Min(here.Max(x => x.MaxContent), t.FitPx);
                    break;
            }

            if (t.Limit < t.Base)
            {
                t.Limit = t.Base;
            }
        }

        // 11.5 step 3: spanning items that do not cross a flexible track, by increasing span.
        foreach (int span in items.Where(x => x.Span > 1 && !CrossesFlex(x)).Select(x => x.Span).Distinct().Order())
        {
            List<SizingItem> group = items.Where(x => x.Span == span && !CrossesFlex(x)).ToList();
            foreach (Track t in tracks)
            {
                t.InfinitelyGrowable = false;
            }

            // intrinsic minimums
            Distribute(group, x => UnderContentConstraint ? Limited(x, x.MinContent) : x.Minimum, true, t => t.HasIntrinsicMin, t => t.HasIntrinsicMax);

            // content-based minimums
            Distribute(group, x => x.MinContent, true, t => t.MinKind is BreadthKind.MinContent or BreadthKind.MaxContent, t => t.HasIntrinsicMax);

            // max-content minimums
            if (mode == SizingMode.MaxContent)
            {
                Distribute(group, x => Limited(x, x.MaxContent), true, t => t.MinKind is BreadthKind.Auto or BreadthKind.MaxContent, IsMaxContentMax);
            }

            Distribute(group, x => x.MaxContent, true, t => t.MinKind == BreadthKind.MaxContent, IsMaxContentMax);
            FloorLimits();

            // intrinsic maximums
            var infinite = tracks.Where(t => double.IsPositiveInfinity(t.Limit)).ToList();
            Distribute(group, x => x.MinContent, false, t => t.HasIntrinsicMax, null);
            foreach (Track t in infinite.Where(t => !double.IsPositiveInfinity(t.Limit)))
            {
                t.InfinitelyGrowable = true;
            }

            // max-content maximums
            Distribute(group, x => x.MaxContent, false, IsMaxContentMax, null);
        }

        // 11.5 step 4: items that cross a flexible track, together, distributing only to flexible tracks by their factors.
        List<SizingItem> flexItems = items.Where(CrossesFlex).ToList();
        if (flexItems.Count > 0)
        {
            Distribute(flexItems, x => UnderContentConstraint ? Limited(x, x.MinContent) : x.Minimum, true, t => t.IsFlex && t.HasIntrinsicMin, null, weighted: true);
            if (mode == SizingMode.MaxContent)
            {
                Distribute(flexItems, x => Limited(x, x.MaxContent), true, t => t.IsFlex && t.MinKind is BreadthKind.Auto or BreadthKind.MaxContent, null, weighted: true);
            }

            FloorLimits();
        }

        // 11.5 step 5: a track that still has an infinite growth limit takes its base size.
        foreach (Track t in tracks.Where(t => double.IsPositiveInfinity(t.Limit)))
        {
            t.Limit = t.Base;
        }

        FloorLimits();
    }

    private static bool IsMaxContentMax(Track t) => t.MaxKind is BreadthKind.MaxContent or BreadthKind.Auto or BreadthKind.FitContent;

    private void FloorLimits()
    {
        foreach (Track t in tracks.Where(t => t.Limit < t.Base))
        {
            t.Limit = t.Base;
        }
    }

    private static double AffectedSize(Track t, bool toBase) => toBase ? t.Base : double.IsPositiveInfinity(t.Limit) ? t.Base : t.Limit;

    private static double LimitOf(Track t, bool toBase)
    {
        if (toBase)
        {
            return Math.Min(t.Limit, t.MaxKind == BreadthKind.FitContent ? t.FitPx : double.PositiveInfinity);
        }

        if (!double.IsPositiveInfinity(t.Limit) && !t.InfinitelyGrowable)
        {
            return t.Limit;
        }

        return t.MaxKind == BreadthKind.FitContent ? t.FitPx : double.PositiveInfinity;
    }

    /// <summary>11.5.1 Distributing Extra Space Across Spanned Tracks.</summary>
    private void Distribute(List<SizingItem> group, Func<SizingItem, double> contribution, bool toBase, Func<Track, bool> affected, Func<Track, bool>? preferred, bool weighted = false)
    {
        foreach (Track t in tracks)
        {
            t.Planned = 0;
        }

        var touched = new HashSet<Track>();
        foreach (SizingItem item in group)
        {
            List<Track> spanned = Spanned(item);
            List<Track> targets = spanned.Where(affected).ToList();
            if (targets.Count == 0)
            {
                continue;
            }

            touched.UnionWith(targets);

            // Find the space to distribute.
            double space = Math.Max(0, contribution(item) - spanned.Sum(t => AffectedSize(t, toBase)) - GapsBetween(item.Start, item.End));
            if (space <= Epsilon)
            {
                continue;
            }

            var increase = spanned.ToDictionary(t => t, _ => 0.0);
            if (weighted)
            {
                DistributeByFlex(targets, increase, space);
            }
            else
            {
                // Distribute space up to limits.
                space = Grow(targets, increase, space, t => LimitOf(t, toBase), toBase);

                // Distribute space to non-affected tracks.
                List<Track> others = spanned.Where(t => !affected(t)).ToList();
                if (space > Epsilon && others.Count > 0)
                {
                    space = Grow(others, increase, space, t => LimitOf(t, toBase), toBase);
                }

                // Distribute space beyond limits.
                if (space > Epsilon)
                {
                    List<Track> beyond = preferred is null ? targets : targets.Where(preferred).ToList();
                    if (beyond.Count == 0)
                    {
                        beyond = targets;
                    }

                    Grow(beyond, increase, space, t => t.MaxKind == BreadthKind.FitContent ? t.FitPx : double.PositiveInfinity, toBase);
                }
            }

            foreach (Track t in spanned.Where(t => increase[t] > t.Planned))
            {
                t.Planned = increase[t];
            }
        }

        // Update the tracks' affected sizes by adding in the planned increase.
        // An infinite growth limit of an affected track becomes the base size plus the planned increase, even when that is zero.
        foreach (Track t in touched)
        {
            if (toBase)
            {
                t.Base += t.Planned;
            }
            else
            {
                t.Limit = double.IsPositiveInfinity(t.Limit) ? t.Base + t.Planned : t.Limit + t.Planned;
            }
        }
    }

    /// <summary>Distributes space equally, freezing tracks as they reach their limit; returns the space that was not distributed.</summary>
    private static double Grow(List<Track> list, Dictionary<Track, double> increase, double space, Func<Track, double> limit, bool toBase)
    {
        List<Track> active = [.. list];
        while (space > Epsilon && active.Count > 0)
        {
            double room = active.Min(t => Math.Max(0, limit(t) - (AffectedSize(t, toBase) + increase[t])));
            double step = Math.Min(room, space / active.Count);
            foreach (Track t in active)
            {
                increase[t] += step;
            }

            space -= step * active.Count;
            active.RemoveAll(t => limit(t) - (AffectedSize(t, toBase) + increase[t]) <= Epsilon);
        }

        return Math.Max(0, space);
    }

    /// <summary>11.5 step 4: distribute by the ratio of the flex factors (a sum below one takes only that share by ratio, the rest equally).</summary>
    private static void DistributeByFlex(List<Track> targets, Dictionary<Track, double> increase, double space)
    {
        double sum = targets.Sum(t => t.Fr);
        double byRatio = Math.Min(sum, 1);
        foreach (Track t in targets)
        {
            double ratio = sum > 0 ? t.Fr / sum : 1.0 / targets.Count;
            increase[t] += (space * byRatio * ratio) + (space * (1 - byRatio) / targets.Count);
        }
    }

    // ---- 11.6 Maximize Tracks -----------------------------------------------------------------------------------------

    private void MaximizeTracks()
    {
        if (mode == SizingMode.MinContent)
        {
            return;
        }

        if (mode == SizingMode.Definite)
        {
            double free = available - tracks.Sum(t => t.Base) - GapTotal;
            if (free > Epsilon)
            {
                var increase = tracks.ToDictionary(t => t, _ => 0.0);
                Grow(tracks, increase, free, t => t.Limit, true);
                foreach (Track t in tracks)
                {
                    t.Base += increase[t];
                }
            }

            return;
        }

        // The free space is infinite: every track grows to its growth limit.
        foreach (Track t in tracks.Where(t => !double.IsPositiveInfinity(t.Limit)))
        {
            t.Base = t.Limit;
        }
    }

    // ---- 11.7 Expand Flexible Tracks ----------------------------------------------------------------------------------

    private void ExpandFlexibleTracks()
    {
        List<Track> flexible = tracks.Where(t => t.IsFlex).ToList();
        if (flexible.Count == 0)
        {
            return;
        }

        double fraction;
        if (mode == SizingMode.MinContent)
        {
            fraction = 0;
        }
        else if (mode == SizingMode.Definite)
        {
            double free = available - tracks.Sum(t => t.Base) - GapTotal;
            fraction = Math.Abs(free) <= Epsilon ? 0 : FindFrSize(tracks, GapTotal, available);
        }
        else
        {
            fraction = flexible.Max(t => t.Fr > 1 ? t.Base / t.Fr : t.Base);
            foreach (SizingItem item in items.Where(CrossesFlex))
            {
                fraction = Math.Max(fraction, FindFrSize(Spanned(item), GapsBetween(item.Start, item.End), item.MaxContent));
            }
        }

        foreach (Track t in flexible.Where(t => fraction * t.Fr > t.Base))
        {
            t.Base = fraction * t.Fr;
            t.Limit = t.Base;
        }
    }

    /// <summary>11.7.1 Find the Size of an fr.</summary>
    private static double FindFrSize(IEnumerable<Track> set, double gapSpace, double spaceToFill)
    {
        List<Track> all = [.. set];
        List<Track> flexible = all.Where(t => t.IsFlex).ToList();
        double leftover = spaceToFill - gapSpace - all.Where(t => !t.IsFlex).Sum(t => t.Base);
        while (true)
        {
            double sum = Math.Max(1, flexible.Sum(t => t.Fr));
            double size = leftover / sum;
            List<Track> violating = flexible.Where(t => (size * t.Fr) < t.Base - Epsilon).ToList();
            if (violating.Count == 0)
            {
                return size;
            }

            foreach (Track t in violating)
            {
                leftover -= t.Base;
                flexible.Remove(t);
            }
        }
    }

    // ---- 11.8 Stretch auto Tracks -------------------------------------------------------------------------------------

    /// <summary>Divides the free space of a container of <paramref name="size"/> equally among the tracks with an auto maximum.</summary>
    /// <param name="size">The inner size of the container in this axis.</param>
    public void StretchAutoTracks(double size)
    {
        double free = size - tracks.Sum(t => t.Base) - GapTotal;
        List<Track> autos = tracks.Where(t => t.MaxKind == BreadthKind.Auto && !t.Collapsed).ToList();
        if (free > Epsilon && autos.Count > 0)
        {
            foreach (Track t in autos)
            {
                t.Base += free / autos.Count;
            }
        }
    }
}
