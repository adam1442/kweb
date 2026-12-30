using System.Globalization;
using System.Text;
using Xunit;

namespace Kweb.Layout.Tests.Flex;

/// <summary>
/// Randomised flex containers laid out by kweb and by the independent <see cref="NaiveFlex"/> implementation of the
/// specification; every item box has to agree. The seed is fixed so a failure names a reproducible case.
/// </summary>
public sealed class DifferentialFlexTests
{
    private static readonly string[] Directions = ["row", "row-reverse", "column", "column-reverse"];
    private static readonly string[] Wraps = ["nowrap", "wrap", "wrap-reverse"];
    private static readonly string[] Justify = ["flex-start", "flex-end", "center", "space-between", "space-around", "space-evenly"];
    private static readonly string[] AlignItems = ["stretch", "flex-start", "flex-end", "center"];
    private static readonly string[] AlignContent = ["stretch", "flex-start", "flex-end", "center", "space-between", "space-around", "space-evenly"];

    private static double Number(string text) => double.Parse(text, CultureInfo.InvariantCulture);

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private static string Px(double value) => value.ToString(CultureInfo.InvariantCulture) + "px";

    private sealed record Case(string Html, NaiveFlex.Container Container, List<NaiveFlex.Item> Items, string Description);

    private static Case Generate(Random random, int number)
    {
        string direction = Directions[random.Next(Directions.Length)];
        bool row = direction.StartsWith("row", StringComparison.Ordinal);
        string wrap = Wraps[random.Next(Wraps.Length)];
        double columnGap = random.Next(3) == 0 ? random.Next(1, 12) : 0, rowGap = random.Next(3) == 0 ? random.Next(1, 12) : 0;
        double mainSize = random.Next(120, 360), crossSize = random.Next(110, 260);
        bool autoHeight = row && random.Next(4) == 0;
        var container = new NaiveFlex.Container(row, direction.EndsWith("reverse", StringComparison.Ordinal), wrap, Justify[random.Next(Justify.Length)],
            AlignItems[random.Next(AlignItems.Length)], AlignContent[random.Next(AlignContent.Length)], columnGap, rowGap,
            row ? mainSize : crossSize, row ? (autoHeight ? null : crossSize) : mainSize);

        var items = new List<NaiveFlex.Item>();
        var html = new StringBuilder();
        int count = random.Next(1, 8);
        for (int i = 0; i < count; i++)
        {
            double? basis = random.Next(3) == 0 ? null : random.Next(0, 110);
            double? main = random.Next(3) == 0 ? null : random.Next(10, 100);
            double? cross = random.Next(2) == 0 ? null : random.Next(5, 60);
            double? min = random.Next(4) == 0 ? random.Next(0, 70) : null, max = random.Next(5) == 0 ? random.Next(15, 130) : null;
            double grow = random.Next(0, 4) * (random.Next(4) == 0 ? 0.5 : 1), shrink = random.Next(0, 4) * (random.Next(4) == 0 ? 0.5 : 1);
            double[] margin = [random.Next(0, 7), random.Next(0, 7), random.Next(0, 7), random.Next(0, 7)];
            double[] padding = [random.Next(0, 6), random.Next(0, 6), random.Next(0, 6), random.Next(0, 6)];
            double border = random.Next(0, 3);
            int order = random.Next(3) == 0 ? random.Next(-1, 3) : 0;
            var item = new NaiveFlex.Item(i, order, grow, shrink, basis, row ? main : cross, row ? cross : main, min, max,
                margin[3], margin[0], margin[1], margin[2], padding[1] + padding[3] + 2 * border, padding[0] + padding[2] + 2 * border);
            items.Add(item);
            var style = new StringBuilder(Inv($"order:{order};margin:{Px(margin[0])} {Px(margin[1])} {Px(margin[2])} {Px(margin[3])};padding:{Px(padding[0])} {Px(padding[1])} {Px(padding[2])} {Px(padding[3])};border:{Px(border)} solid;"));
            style.Append(Inv($"flex-grow:{grow.ToString(CultureInfo.InvariantCulture)};flex-shrink:{shrink.ToString(CultureInfo.InvariantCulture)};flex-basis:{(basis is { } b ? Px(b) : "auto")};"));
            if (item.Width is { } w)
            {
                style.Append(Inv($"width:{Px(w)};"));
            }

            if (item.Height is { } h)
            {
                style.Append(Inv($"height:{Px(h)};"));
            }

            if (min is { } mn)
            {
                style.Append(row ? $"min-width:{Px(mn)};" : $"min-height:{Px(mn)};");
            }

            if (max is { } mx)
            {
                style.Append(row ? $"max-width:{Px(mx)};" : $"max-height:{Px(mx)};");
            }

            html.Append(Inv($"<div class=i id=i{i} style=\"{style}\"></div>"));
        }

        string css = $"display:flex;flex-direction:{direction};flex-wrap:{wrap};justify-content:{container.Justify};align-items:{container.AlignItems};align-content:{container.AlignContent};"
            + $"column-gap:{Px(columnGap)};row-gap:{Px(rowGap)};width:{Px(container.Width)};" + (container.Height is { } height ? $"height:{Px(height)};" : string.Empty) + "padding:3px;border:2px solid";
        string page = $"<!doctype html><style>body{{margin:0}} .i{{box-sizing:border-box}}</style><div id=c style=\"{css}\">{html}</div>";
        return new Case(page, container, items, $"#{number}: {css}\n{html}");
    }

    [Fact]
    public void KwebMatchesTheNaiveImplementationOfTheSpecification()
    {
        var random = new Random(20241211);
        int compared = 0, skipped = 0;
        var failures = new List<string>();
        for (int n = 0; n < 600 && failures.Count < 5; n++)
        {
            Case c = Generate(random, n);
            if (NaiveFlex.Layout(c.Container, c.Items) is not { } expected)
            {
                skipped++;
                continue;
            }

            var lay = new Lay(c.Html);
            compared++;
            // The content box starts behind the 2px border and the 3px padding of the container.
            for (int i = 0; i < c.Items.Count; i++)
            {
                double[] actual = [.. lay.Box("i" + i).Split(' ').Select(Number)];
                NaiveFlex.Rect e = expected.Items[i];
                double[] want = [e.X + 5, e.Y + 5, e.Width, e.Height];
                if (actual.Zip(want, (a, w) => Math.Abs(a - w)).Any(d => d > 0.1))
                {
                    failures.Add($"{c.Description}\n  item {i}: kweb [{string.Join(' ', actual)}] naive [{string.Join(' ', want)}]");
                    break;
                }
            }

            if (c.Container.Height is null && failures.Count == 0)
            {
                double height = Number(lay.Box("c").Split(' ')[3]);
                Assert.True(Math.Abs(height - (expected.InnerHeight + 10)) <= 0.1, $"{c.Description}\n  container height {height}, naive {expected.InnerHeight + 10}");
            }
        }

        Assert.True(failures.Count == 0, string.Join("\n\n", failures));
        Assert.True(compared >= 450, $"only {compared} cases compared, {skipped} skipped");
    }
}
