using System.Text.RegularExpressions;
using Kweb.Dom;
using Xunit;
using static Kweb.Style.Tests.Util;

namespace Kweb.Style.Tests;

/// <summary>Runs the table-driven web-platform-tests of css/css-cascade vendored (unmodified) in wpt/.</summary>
public partial class WptCascadeTests
{
    [GeneratedRegex(@"title: '([^']*)',\s*style: `([^`]*)`")]
    private static partial Regex Case();

    public static TheoryData<string, string, string> Cases()
    {
        var data = new TheoryData<string, string, string>();
        foreach (string file in new[] { "layer-basic.html", "layer-important.html" })
        {
            foreach (Match m in Case().Matches(File.ReadAllText(Path.Combine(RepoRoot(), "tests", "Kweb.Style.Tests", "wpt", file))))
            {
                data.Add(file, m.Groups[1].Value, m.Groups[2].Value);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Target_is_green(string file, string title, string style)
    {
        var (d, e) = Load("<target class=first></target><target class=second></target>", style);
        foreach (Element target in d.QuerySelectorAll("target"))
        {
            Assert.True(e.GetResolvedValue(target, "color") == "rgb(0, 128, 0)", $"{file}: {title}");
        }
    }

    [GeneratedRegex(@"title: '([^']*)',\s*style: '([^']*)',\s*inlineStyle: '([^']*)'")]
    private static partial Regex InlineCase();

    [Fact]
    public void Layered_rules_against_the_style_attribute()
    {
        MatchCollection cases = InlineCase().Matches(File.ReadAllText(Path.Combine(RepoRoot(), "tests", "Kweb.Style.Tests", "wpt", "layer-vs-inline-style.html")));
        Assert.Equal(4, cases.Count);
        foreach (Match m in cases)
        {
            var (d, e) = Load($"<div id=target style='{m.Groups[3].Value}'></div>", m.Groups[2].Value);
            Assert.True(e.GetResolvedValue(d.GetElementById("target")!, "background-color") == "rgb(0, 128, 0)", m.Groups[1].Value);
        }
    }

    [Fact]
    public void All_vendored_cases_are_found() => Assert.True(Cases().Count >= 30);
}
