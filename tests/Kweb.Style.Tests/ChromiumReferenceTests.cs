using System.Text.Json;
using Kweb.Dom;
using Xunit;
using static Kweb.Style.Tests.Util;

namespace Kweb.Style.Tests;

/// <summary>
/// Compares computed styles of the style conformance cases with values captured from Chromium by the CI capture job
/// (chromium/*.json, never edited by hand). Differences must be listed, with a reason, in chromium/known-differences.txt;
/// a listed difference that disappears fails too.
/// </summary>
public class ChromiumReferenceTests
{
    private static readonly string Directory_ = Path.Combine(RepoRoot(), "tests", "Kweb.Style.Tests", "chromium");

    public static TheoryData<string> Cases() => [.. System.IO.Directory.GetFiles(Directory_, "style.*.json").Select(f => Path.GetFileNameWithoutExtension(f)!).Order(StringComparer.Ordinal)];

    [Theory]
    [MemberData(nameof(Cases))]
    public void Computed_values_match_chromium(string id)
    {
        string html = File.ReadAllText(Path.Combine(RepoRoot(), "tests", "conformance", "cases", "style", id["style.".Length..] + ".html"));
        Document d = Kweb.Dom.DomBuilder.FromSyntax(Kweb.Syntax.Html.HtmlParser.Parse(Kweb.Syntax.SourceText.From(html)).Root).Document;
        var engine = new StyleEngine(d, new StyleEngineOptions { UserAgentStyleSheet = false, Lengths = new LengthContext { ViewportWidth = 400, ViewportHeight = 300 } });
        using var reference = JsonDocument.Parse(File.ReadAllText(Path.Combine(Directory_, id + ".json")));
        var elements = d.QuerySelectorAll("[data-p]").ToList();
        var expected = reference.RootElement.GetProperty("elements").EnumerateArray().ToList();
        Assert.Equal(expected.Count, elements.Count);

        var differences = new SortedDictionary<string, string>(StringComparer.Ordinal);
        int compared = 0;
        for (int i = 0; i < elements.Count; i++)
        {
            foreach (JsonProperty p in expected[i].EnumerateObject())
            {
                compared++;
                string actual = engine.GetResolvedValue(elements[i], p.Name);
                if (actual != p.Value.GetString())
                {
                    differences[$"{id} {i} {p.Name}"] = $"chromium '{p.Value.GetString()}' kweb '{actual}'  [{elements[i].GetAttribute("style") ?? elements[i].GetAttribute("id")}]";
                }
            }
        }

        var known = File.ReadAllLines(Path.Combine(Directory_, "known-differences.txt"))
            .Where(l => l.StartsWith(id + " ", StringComparison.Ordinal)).Select(l => l.Split('#')[0].Trim()).ToHashSet(StringComparer.Ordinal);
        var unexpected = differences.Where(x => !known.Contains(x.Key)).Select(x => x.Key + ": " + x.Value).ToList();
        var stale = known.Except(differences.Keys).ToList();
        Assert.True(unexpected.Count == 0 && stale.Count == 0,
            $"DIFF {id}: {unexpected.Count} of {compared} values differ, {stale.Count} stale\n" + string.Join("\n", unexpected.Concat(stale.Select(s => "STALE " + s))));
    }
}
