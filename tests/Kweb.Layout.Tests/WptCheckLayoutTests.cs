using System.Globalization;
using System.Text.Json;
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
        string html = File.ReadAllText(Path.Combine(Root, file));
        // Tests with text name the Ahem font (the importer enforces it); the others run without a shaper as before.
        var lay = new Lay(html, shaper: html.Contains("Ahem", StringComparison.Ordinal) ? new AhemTextShaper() : null);
        var failures = new List<string>();
        int assertions = 0;
        MatchCollection calls = Selector().Matches(html);
        Assert.NotEmpty(calls);
        foreach (Element root in calls.SelectMany(c => lay.Document.QuerySelectorAll(c.Groups[2].Value)))
        {
            foreach (Element e in root.DescendantElements().Prepend(root))
            {
                Check(lay.Geometry, e, failures, ref assertions);
            }
        }

        Assert.True(assertions > 0, "no annotation was checked");
        if (KnownFailures("flexbox").ContainsKey(file) || KnownFailures("grid").ContainsKey(file))
        {
            Assert.True(failures.Count > 0, $"{file} passes now: remove it from tests/wpt/css-flexbox.known-failures.json or css-grid.known-failures.json");
            return;
        }

        Assert.True(failures.Count == 0, file + "\n" + string.Join('\n', failures));
    }

    private static Dictionary<string, string> KnownFailures(string suite)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "wpt", $"css-{suite}.known-failures.json")));
        return document.RootElement.GetProperty("failures").EnumerateArray().ToDictionary(f => f.GetProperty("file").GetString()!, f => f.GetProperty("reason").GetString()!);
    }

    /// <summary>The reviewed manifest names the imported css-flexbox tests: all of them are present and at least 95 % pass.</summary>
    [Fact]
    public void Flexbox_pass_rate() => AssertPassRate("flexbox");

    /// <summary>The reviewed manifest names the imported css-grid tests: all of them are present and at least 95 % pass.</summary>
    [Fact]
    public void Grid_pass_rate() => AssertPassRate("grid");

    private static void AssertPassRate(string suite)
    {
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "wpt", $"css-{suite}.manifest.json")));
        string[] included = [.. manifest.RootElement.GetProperty("included").EnumerateArray().Select(i => i.GetProperty("file").GetString()!)];
        Dictionary<string, string> known = KnownFailures(suite);
        Assert.NotEmpty(included);
        Assert.All(included, f => Assert.True(File.Exists(Path.Combine(Root, f)), f + " is in the manifest but was not imported"));
        Assert.Empty(Directory.GetFiles(Root, $"css-{suite}_*.html").Select(Path.GetFileName).Except(included));
        Assert.All(known.Keys, f => Assert.Contains(f, included));
        double rate = 100.0 * (included.Length - known.Count) / included.Length;
        Console.WriteLine($"css-{suite} WPT check-layout tests: {included.Length - known.Count} of {included.Length} pass ({rate:F1} %), {manifest.RootElement.GetProperty("excluded").GetArrayLength()} excluded");
        Assert.True(rate >= 95.0, $"pass rate {rate:F1} % is below 95 %");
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
