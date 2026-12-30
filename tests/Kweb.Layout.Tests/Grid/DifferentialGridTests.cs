using System.Globalization;
using System.Text;
using Xunit;

namespace Kweb.Layout.Tests.Grid;

/// <summary>
/// Differential test of the column track sizing (css-grid-1 11.4 to 11.8) against an independent reference: the reference finds the
/// size of an <c>fr</c> by bisection on "the tracks fit" instead of the iterative freezing of 11.7.1, and works on closed forms for the
/// other steps, for containers of fixed, flexible, minmax(length, flex) and auto tracks with one item per track.
/// </summary>
public sealed class DifferentialGridTests
{
    private enum Kind
    {
        Fixed,
        Fr,
        MinmaxFr,
        Auto,
    }

    private sealed record Track(Kind Kind, double Length, int Fr, double? ItemWidth);

    private static double[] Reference(List<Track> tracks, double available, double gap)
    {
        double free = available - (gap * (tracks.Count - 1));
        double[] width = new double[tracks.Count];
        for (int i = 0; i < tracks.Count; i++)
        {
            Track t = tracks[i];
            width[i] = t.Kind switch
            {
                Kind.Fixed => t.Length,
                Kind.MinmaxFr => t.Length,
                _ => t.ItemWidth ?? 0,
            };
        }

        int[] fr = [.. tracks.Select(t => t.Kind is Kind.Fr or Kind.MinmaxFr ? t.Fr : 0)];
        if (fr.Any(f => f > 0))
        {
            double Used(double f) => Enumerable.Range(0, tracks.Count).Sum(i => fr[i] > 0 ? Math.Max(width[i], f * fr[i]) : width[i]);
            double lo = 0, hi = Math.Max(1, free);
            if (Used(0) > free)
            {
                hi = 0;
            }
            else
            {
                for (int step = 0; step < 100; step++)
                {
                    double mid = (lo + hi) / 2;
                    if (Used(mid) <= free)
                    {
                        lo = mid;
                    }
                    else
                    {
                        hi = mid;
                    }
                }

                hi = lo;
            }

            for (int i = 0; i < tracks.Count; i++)
            {
                if (fr[i] > 0)
                {
                    width[i] = Math.Max(width[i], hi * fr[i]);
                }
            }
        }

        // 11.8: the free space left over is shared by the tracks whose maximum is auto.
        double left = free - width.Sum();
        int[] autos = [.. Enumerable.Range(0, tracks.Count).Where(i => tracks[i].Kind == Kind.Auto)];
        if (left > 0 && autos.Length > 0)
        {
            foreach (int i in autos)
            {
                width[i] += left / autos.Length;
            }
        }

        return width;
    }

    [Fact]
    public void ColumnSizesMatchTheReferenceOnRandomGrids()
    {
        var random = new Random(12);
        int compared = 0;
        for (int iteration = 0; iteration < 250; iteration++)
        {
            int count = random.Next(1, 7);
            var tracks = new List<Track>();
            for (int i = 0; i < count; i++)
            {
                var kind = (Kind)random.Next(4);
                double? item = random.Next(3) == 0 ? null : random.Next(10, 140);
                tracks.Add(new Track(kind, random.Next(10, 120), random.Next(1, 4), item));
            }


            double available = random.Next(150, 700), gap = random.Next(0, 4) * 5;
            string template = string.Join(' ', tracks.Select(t => t.Kind switch
            {
                Kind.Fixed => FormattableString.Invariant($"{t.Length}px"),
                Kind.Fr => FormattableString.Invariant($"{t.Fr}fr"),
                Kind.MinmaxFr => FormattableString.Invariant($"minmax({t.Length}px, {t.Fr}fr)"),
                _ => "auto",
            }));
            var items = new StringBuilder();
            for (int i = 0; i < count; i++)
            {
                string width = tracks[i].ItemWidth is { } w ? FormattableString.Invariant($"width:{w}px;") : string.Empty;
                items.Append(FormattableString.Invariant($"<div id=i{i} style=\"height:10px;{width}grid-column:{i + 1}\"></div>"));
            }

            string page = FormattableString.Invariant($"<!doctype html><style>body{{margin:0}}</style><div id=c style=\"display:grid;width:{available}px;column-gap:{gap}px;grid-template-columns:{template}\">{items}</div>");
            var lay = new Lay(page);
            double[] expected = Reference(tracks, available, gap);
            double at = 0;
            for (int i = 0; i < count; i++)
            {
                string[] box = lay.Box("i" + i).Split(' ');
                Assert.True(Math.Abs(double.Parse(box[0], CultureInfo.InvariantCulture) - at) < 0.1, $"iteration {iteration} track {i} x: {string.Join(' ', box)} expected {at} for {template} in {available} gap {gap}; {page}; got {string.Join(" | ", Enumerable.Range(0, count).Select(k => lay.Box("i" + k)))}");
                if (tracks[i].ItemWidth is null)
                {
                    Assert.True(Math.Abs(double.Parse(box[2], CultureInfo.InvariantCulture) - expected[i]) < 0.1, $"iteration {iteration} track {i} width: {box[2]} expected {expected[i]} for {template} in {available} gap {gap}");
                }

                at += expected[i] + gap;
                compared++;
            }
        }

        Assert.True(compared > 500, $"only {compared} tracks compared");
    }
}
