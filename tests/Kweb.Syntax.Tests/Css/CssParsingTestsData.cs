using System.Text.Json;
using Kweb.Syntax.Css;

namespace Kweb.Syntax.Tests.Css;

/// <summary>Data-driven suites over the css-parsing-tests corpus (CC0, pinned commit, see tools/fetch-testdata.sh).</summary>
public class CssParsingTestsData
{
    private static readonly string[] Files =
    [
        "component_value_list.json", "one_component_value.json", "declaration_list.json", "blocks_contents.json",
        "one_declaration.json", "one_rule.json", "rule_list.json", "stylesheet.json",
    ];

    public static TheoryData<string, int> AllCases => CssParsingFixtures.Cases(Files);

    [Theory]
    [MemberData(nameof(AllCases))]
    public void Corpus_case_matches(string file, int index)
    {
        var (_, input, expected) = CssParsingFixtures.Pairs(file).First(p => p.Index == index);
        string text = input.GetString()!;
        string want = CssParsingFixtures.Canon(expected);
        string got = Run(file, text);
        string key = $"{file}#{index}";
        if (CssParsingFixtures.Exclusions.TryGetValue(key, out string? reason))
        {
            Assert.True(got != want, $"Stale exclusion {key} ({reason}): the case now passes; remove it from css-parsing.txt.");
            return;
        }

        Assert.Equal(want, got);
    }

    [Fact]
    public void An_plus_b_corpus_matches()
    {
        int checkedCases = 0;
        foreach (var (index, input, expected) in CssParsingFixtures.Pairs("An+B.json"))
        {
            string text = input.GetString()!;
            string want = CssParsingFixtures.Canon(expected);
            string got = CssMicrosyntax.TryParseAnPlusB(text, out CssAnPlusB r) ? $"[{r.A},{r.B}]" : "null";
            string key = $"An+B.json#{index}";
            if (CssParsingFixtures.Exclusions.TryGetValue(key, out string? reason))
            {
                Assert.True(got != want, $"Stale exclusion {key} ({reason})");
            }
            else
            {
                Assert.True(want == got, $"{key} input {text}: expected {want} got {got}");
            }

            checkedCases++;
        }

        Assert.True(checkedCases >= 30, $"only {checkedCases} An+B cases");
    }

    [Fact]
    public void Stylesheet_bytes_corpus_matches()
    {
        int checkedCases = 0;
        foreach (var (index, input, expected) in CssParsingFixtures.Pairs("stylesheet_bytes.json"))
        {
            byte[] bytes = input.GetProperty("css_bytes").GetString()!.Select(c => (byte)c).ToArray();
            string? protocol = input.TryGetProperty("protocol_encoding", out JsonElement p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
            string? env = input.TryGetProperty("environment_encoding", out JsonElement e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;
            var (text, encoding) = CssEncoding.Decode(bytes, protocol, env);
            string got = "[" + CssParsingFixtures.DumpItems(CssSyntaxParser.ParseStylesheet(text), text) + "," + CssParsingFixtures.Str(encoding) + "]";
            string want = CssParsingFixtures.Canon(expected);
            string key = $"stylesheet_bytes.json#{index}";
            if (CssParsingFixtures.Exclusions.TryGetValue(key, out string? reason))
            {
                Assert.True(got != want, $"Stale exclusion {key} ({reason})");
            }
            else
            {
                Assert.True(want == got, $"{key}: expected {want} got {got}");
            }

            checkedCases++;
        }

        Assert.True(checkedCases >= 25, $"only {checkedCases} byte cases");
    }

    [Fact]
    public void Corpus_is_not_vacuous()
    {
        int total = Files.Sum(f => CssParsingFixtures.Pairs(f).Count());
        Assert.True(total >= 140, $"only {total} cases found");
    }

    private static string Run(string file, string text)
    {
        switch (file)
        {
            case "component_value_list.json":
                return CssParsingFixtures.DumpList(CssSyntaxParser.ParseComponentValueList(text), text);
            case "one_component_value.json":
                {
                    var r = CssSyntaxParser.ParseComponentValue(text);
                    return r.Error == CssParseError.None ? CssParsingFixtures.Dump(r.Value!, text) : Error(r.Error);
                }

            case "declaration_list.json":
                return CssParsingFixtures.DumpItems(CssSyntaxParser.ParseDeclarationList(text), text);
            case "blocks_contents.json":
                return CssParsingFixtures.DumpItems(CssSyntaxParser.ParseBlockContents(text), text);
            case "one_declaration.json":
                {
                    var r = CssSyntaxParser.ParseDeclaration(text);
                    return r.Error == CssParseError.None ? CssParsingFixtures.DumpItem(r.Value!, text) : Error(r.Error);
                }

            case "one_rule.json":
                {
                    var r = CssSyntaxParser.ParseRule(text);
                    return r.Error == CssParseError.None ? CssParsingFixtures.DumpItem(r.Value!, text) : Error(r.Error);
                }

            case "rule_list.json":
                return CssParsingFixtures.DumpItems(CssSyntaxParser.ParseRuleList(text), text);
            case "stylesheet.json":
                return CssParsingFixtures.DumpItems(CssSyntaxParser.ParseStylesheet(text), text);
            default:
                throw new InvalidOperationException(file);
        }
    }

    private static string Error(CssParseError e) => e switch
    {
        CssParseError.Empty => "[\"error\",\"empty\"]",
        CssParseError.ExtraInput => "[\"error\",\"extra-input\"]",
        _ => "[\"error\",\"invalid\"]",
    };

}
