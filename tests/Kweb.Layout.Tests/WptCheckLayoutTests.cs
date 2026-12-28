using System.Globalization;
using System.Text.RegularExpressions;
using Kweb.Dom;
using Kweb.Layout.Dump;

namespace Kweb.Layout.Tests;

/// <summary>Runs the vendored WPT check-layout tests with the semantics of <c>resources/check-layout-th.js</c>.</summary>
public sealed partial class WptCheckLayoutTests
{
    private static string Root => Path.Combine(AppContext.BaseDirectory, "Wpt");

    public static TheoryData<string> Files() => [.. Directory.GetFiles(Root, "*.html").Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal)];

    [GeneratedRegex(@"checkLayout\(\s*(['""])(.*?)\1")]
    private static partial Regex Selector();

    [Theory]
    [MemberData(nameof(Files))]
    public void Check_layout(string file)
    {
        var lay = new Lay(File.ReadAllText(Path.Combine(Root, file)));
        var failures = new List<string>();
        int assertions = 0;
        MatchCollection calls = Selector().Matches(File.ReadAllText(Path.Combine(Root, file)));
        Assert.NotEmpty(calls);
        foreach (Element root in calls.SelectMany(c => lay.Document.QuerySelectorAll(c.Groups[2].Value)))
        {
            foreach (Element e in root.DescendantElements().Prepend(root))
            {
                Check(lay.Geometry, e, failures, ref assertions);
            }
        }

        Assert.True(failures.Count == 0, string.Join('\n', failures));
        Assert.True(assertions > 0, "no annotation was checked");
    }

    private static void Check(ElementGeometry g, Element e, List<string> failures, ref int assertions)
    {
        BoxMetrics offset = g.Offset(e), client = g.Client(e);
        LayoutSize scroll = g.ScrollSizeRaw(e);
        LayoutRect bounds = g.BoundingRect(e);
        foreach ((string name, double actual) in new (string, double)[]
        {
            ("data-expected-width", offset.Width), ("data-expected-height", offset.Height),
            ("data-offset-x", offset.Left), ("data-offset-y", offset.Top),
            ("data-expected-client-width", client.Width), ("data-expected-client-height", client.Height),
            ("data-expected-scroll-width", scroll.Width.Round()), ("data-expected-scroll-height", scroll.Height.Round()),
            ("data-expected-bounding-client-rect-width", bounds.Width.ToDouble()), ("data-expected-bounding-client-rect-height", bounds.Height.ToDouble()),
            ("data-total-x", client.Left + offset.Left), ("data-total-y", client.Top + offset.Top),
        })
        {
            if (e.GetAttribute(name) is { } text)
            {
                assertions++;
                if (Math.Abs(actual - double.Parse(text, CultureInfo.InvariantCulture)) >= 1)
                {
                    failures.Add($"{e.LocalName}.{e.GetAttribute("class")} {name}: expected {text}, got {actual}");
                }
            }
        }

        foreach (string property in (string[])["display", "padding-top", "padding-bottom", "padding-left", "padding-right", "margin-top", "margin-bottom", "margin-left", "margin-right"])
        {
            if (e.GetAttribute("data-expected-" + property) is { } expected)
            {
                assertions++;
                string actual = g.ResolvedValue(e, property);
                if (actual != (property == "display" || expected.EndsWith("px", StringComparison.Ordinal) ? expected : expected + "px"))
                {
                    failures.Add($"{e.LocalName}.{e.GetAttribute("class")} {property}: expected {expected}, got {actual}");
                }
            }
        }
    }
}
