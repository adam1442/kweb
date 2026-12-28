using System.Text.Json;
using System.Text.RegularExpressions;
using Kweb.Dom;
using Kweb.Style.Media;
using Xunit;
using static Kweb.Style.Tests.Util;

namespace Kweb.Style.Tests;

/// <summary>
/// Compares kweb's computed values for the UA, selector-state and conditional cases with the values captured from Chromium
/// (tests/conformance/expected-chromium, written by tools/extract-chromium-styles.py from the CI artifact, never edited by hand).
/// Every difference must be listed with its reason in tests/conformance/expected-chromium/known-differences.txt; stale entries fail too.
/// </summary>
public partial class UaChromiumReferenceTests
{
    private static readonly string Expected = Path.Combine(RepoRoot(), "tests", "conformance", "expected-chromium");

    public static TheoryData<string> Cases() => [.. Directory.GetFiles(Expected, "*.json").Select(f => Path.GetFileNameWithoutExtension(f)!).Order(StringComparer.Ordinal)];

    [GeneratedRegex("<script type=\"application/json\" id=\"kweb-case\">(.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex CaseScript();

    private static string CaseFile(string id)
    {
        int dot = id.IndexOf('.', StringComparison.Ordinal);
        string folder = id[..dot];
        string name = id[(dot + 1)..];
        string dir = Path.Combine(RepoRoot(), "tests", "conformance", "cases", folder);
        string withSuffix = Path.Combine(dir, name + ".case.html");
        return File.Exists(withSuffix) ? withSuffix : Path.Combine(dir, name + ".html");
    }

    // The host contract for :hover and :active (Selectors 4, section 9): the element and all its ancestors carry the flag.
    private static void SetOnChain(Element element, ElementState state)
    {
        for (Element? e = element; e is not null; e = e.ParentElement)
        {
            e.SetState(state, true);
        }
    }

    // Generated text and pseudo-element styles (cases with "generated": true).
    private static int CompareGenerated(string id, StyleEngine engine, List<Element> elements, JsonElement generated, SortedDictionary<string, string> differences)
    {
        int compared = 0;
        int i = 0;
        foreach (JsonElement entry in generated.EnumerateArray())
        {
            Element element = elements[i];
            foreach (PseudoElementKind kind in (PseudoElementKind[])[PseudoElementKind.Before, PseudoElementKind.After, PseudoElementKind.Marker])
            {
                string name = PseudoElementNames.Of(kind);
                string expected = entry.GetProperty("text").TryGetProperty(name, out JsonElement e) ? e.GetString()! : string.Empty;
                string actual = string.Concat(engine.GetGeneratedBox(element, kind)?.Parts.OfType<GeneratedText>().Select(p => p.Text) ?? []);
                compared++;
                if (actual != expected)
                {
                    differences[$"{id} {i} ::{name}"] = $"chromium '{expected}' kweb '{actual}'";
                }
            }

            foreach (JsonProperty pseudo in entry.GetProperty("styles").EnumerateObject())
            {
                Assert.True(PseudoElementNames.TryParse(pseudo.Name, out PseudoElementKind kind));
                if (engine.GetPseudoStyle(element, kind) is not { } style)
                {
                    continue;
                }

                foreach (JsonProperty p in pseudo.Value.EnumerateObject())
                {
                    // display does not apply to ::marker (CSS Lists 3, section 3.1); Chromium reports an internal layout value.
                    if (kind == PseudoElementKind.Marker && p.Name == "display")
                    {
                        continue;
                    }

                    compared++;
                    string actual = style.GetPropertyValue(p.Name);
                    if (actual != p.Value.GetString())
                    {
                        differences[$"{id} {i} {pseudo.Name}/{p.Name}"] = $"chromium '{p.Value.GetString()}' kweb '{actual}'";
                    }
                }
            }

            i++;
        }

        return compared;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Computed_values_match_chromium(string id)
    {
        string html = File.ReadAllText(CaseFile(id));
        using JsonDocument meta = JsonDocument.Parse(CaseScript().Match(html).Groups[1].Value);
        Document d = DomBuilder.FromSyntax(Kweb.Syntax.Html.HtmlParser.Parse(Kweb.Syntax.SourceText.From(html)).Root).Document;
        var engine = new StyleEngine(d, new StyleEngineOptions { Media = new MediaEnvironment { Width = 400, Height = 300 } });
        if (meta.RootElement.TryGetProperty("actions", out JsonElement actions))
        {
            foreach (JsonElement a in actions.EnumerateArray())
            {
                Element target = d.QuerySelector(a.GetProperty("selector").GetString()!)!;
                switch (a.GetProperty("type").GetString())
                {
                    case "hover":
                        SetOnChain(target, ElementState.Hover);
                        break;
                    case "focus":
                        target.SetState(ElementState.Focus, true);
                        target.SetState(ElementState.FocusVisible, target.GetAttribute("type") is null or "text");
                        break;
                    case "click":
                        // The pointer moves to the element, the element takes focus (without :focus-visible) and a checkbox toggles.
                        SetOnChain(target, ElementState.Hover);
                        target.SetState(ElementState.Focus, true);
                        if (target.GetAttribute("type") == "checkbox")
                        {
                            target.SetChecked(!target.HasAttribute("checked"));
                        }

                        // Following a fragment link makes its destination the :target.
                        if (target.LocalName == "a" && target.GetAttribute("href") is ['#', .. var fragment])
                        {
                            d.QuerySelector("#" + fragment)?.SetState(ElementState.Target, true);
                        }

                        break;
                    case "mousedown":
                        SetOnChain(target, ElementState.Hover | ElementState.Active);
                        target.SetState(ElementState.Focus, true);
                        break;
                    default:
                        throw new InvalidOperationException("unsupported action in test runner");
                }
            }
        }

        var elements = meta.RootElement.GetProperty("probes").EnumerateArray().SelectMany(p => d.QuerySelectorAll(p.GetString()!)).ToList();
        using JsonDocument reference = JsonDocument.Parse(File.ReadAllText(Path.Combine(Expected, id + ".json")));
        List<JsonElement> expected = [.. reference.RootElement.GetProperty("elements").EnumerateArray()];
        Assert.Equal(expected.Count, elements.Count);

        string[] styles = [.. meta.RootElement.GetProperty("styles").EnumerateArray().Select(x => x.GetString()!)];
        var differences = new SortedDictionary<string, string>(StringComparer.Ordinal);
        int compared = 0;
        for (int i = 0; i < elements.Count; i++)
        {
            foreach (JsonProperty p in expected[i].EnumerateObject())
            {
                // Chromium answers "" for elements outside the flat tree (<source>, <track> below a media element): nothing to compare.
                if (!styles.Contains(p.Name) || p.Value.GetString()!.Length == 0)
                {
                    continue;
                }

                compared++;
                string actual = engine.GetResolvedValue(elements[i], p.Name);

                // Margins that are `auto` resolve to used pixel values only after layout (prompt 08); compared there.
                if (actual == "auto" && p.Name.StartsWith("margin-", StringComparison.Ordinal))
                {
                    continue;
                }

                if (actual != p.Value.GetString())
                {
                    differences[$"{id} {i} {p.Name}"] = $"chromium '{p.Value.GetString()}' kweb '{actual}'";
                }
            }
        }

        if (reference.RootElement.TryGetProperty("generated", out JsonElement generated))
        {
            compared += CompareGenerated(id, engine, elements, generated, differences);
        }

        var known = File.ReadAllLines(Path.Combine(Expected, "known-differences.txt"))
            .Where(l => l.StartsWith(id + " ", StringComparison.Ordinal)).Select(l => l.Split('#')[0].Trim()).ToHashSet(StringComparer.Ordinal);
        var unexpected = differences.Where(x => !known.Contains(x.Key)).Select(x => x.Key + ": " + x.Value).ToList();
        var stale = known.Except(differences.Keys).ToList();
        Assert.True(unexpected.Count == 0 && stale.Count == 0,
            $"DIFF {id}: {unexpected.Count} of {compared} values differ, {stale.Count} stale\n" + string.Join("\n", unexpected.Concat(stale.Select(s => "STALE " + s))));
    }
}
