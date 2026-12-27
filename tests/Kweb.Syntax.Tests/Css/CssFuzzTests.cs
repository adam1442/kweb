using System.Diagnostics;
using System.Globalization;
using System.Text;
using Kweb.Syntax.Css;

namespace Kweb.Syntax.Tests.Css;

/// <summary>Random CSS soup: no exceptions, valid spans, serialization fixpoint, linear time.</summary>
public class CssFuzzTests
{
    private static readonly string[] Pieces =
    [
        "a", "div", ".c", "#i", "&", "{", "}", "(", ")", "[", "]", ";", ":", "::", ",", ">", "+", "~", "||", "|", "*", "=", "~=", "|=", "!", "!important", " ", "\n", "\r\n", "\r", "\f", "\t", "\0",
        "/*", "*/", "/**/", "'", "\"", "\\", "\\0 ", "\\\n", "url(", "url(a)", "url( 'x' )", "var(--a)", "calc(1px + 2%)", "1px", "-1.5e3", "+.5", "10%", "1e", "U+0-7F", "u+4??", "--x", "-", "--", "_", "é", "😀", "\uD800", "\uDC00",
        "<!--", "-->", "@media", "@import", "@supports", "@layer", "@keyframes", "@container", "@scope", "@page", "@font-face", "@property", "@namespace", "@charset \"utf-8\";", "@starting-style", "@foo", "@",
        "screen", "and", "or", "not", "only", "(min-width: 1px)", "(width >= 1px)", "(a: b)", "from", "to", "50%", "selector(", ":is(", ":not(", ":where(", ":has(", ":nth-child(2n+1 of", ":nth-child(", ":lang(en)", "::before", "::part(x)", ":hover", ":bogus", "[a=b]", "[a=b i]", "color: red", "x: y;",
    ];

    private static int Iterations => int.TryParse(Environment.GetEnvironmentVariable("KWEB_FUZZ_ITERATIONS"), CultureInfo.InvariantCulture, out int n) ? n : 100_000;

    private static string Random(System.Random rng)
    {
        int n = rng.Next(1, 24);
        var sb = new StringBuilder();
        for (int i = 0; i < n; i++)
        {
            sb.Append(Pieces[rng.Next(Pieces.Length)]);
        }

        return sb.ToString();
    }

    [Fact]
    public void Random_soup_never_throws_and_spans_are_valid()
    {
        var rng = new System.Random(20260101);
        for (int iter = 0; iter < Iterations; iter++)
        {
            string css = Random(rng);
            try
            {
                CheckTokens(css);
                var sheet = CssStylesheetParser.Parse(css);
                foreach (Diagnostic d in sheet.Diagnostics)
                {
                    Assert.True(d.Span.Start >= 0 && d.Span.End <= css.Length, $"diagnostic span {d.Span} out of range");
                }

                CheckRules(sheet.Rules.Cast<CssSyntaxNode>(), new TextSpan(0, css.Length), css.Length);
            }
            catch (Exception ex) when (ex is not Xunit.Sdk.XunitException)
            {
                throw new InvalidOperationException($"input #{iter}: {CssParsingFixtures.Str(css)}", ex);
            }
            catch (Xunit.Sdk.XunitException ex)
            {
                throw new InvalidOperationException($"input #{iter}: {CssParsingFixtures.Str(css)}: {ex.Message}", ex);
            }
        }
    }

    [Fact]
    public void Serialization_reaches_a_fixpoint()
    {
        var rng = new System.Random(77);
        int n = Math.Min(Iterations, 40_000);
        var failures = new List<string>();
        for (int iter = 0; iter < n && failures.Count < 6; iter++)
        {
            string css = Random(rng);
            foreach (var style in new[] { CssSerializationStyle.Minimal, CssSerializationStyle.Pretty })
            {
                string s1 = CssSerializer.Serialize(CssStylesheetParser.Parse(css), style);
                string s2 = CssSerializer.Serialize(CssStylesheetParser.Parse(s1), style);
                if (s1 != s2)
                {
                    failures.Add($"input {CssParsingFixtures.Str(css)} ({style}):\n s1={CssParsingFixtures.Str(s1)}\n s2={CssParsingFixtures.Str(s2)}");
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [Fact]
    public void Component_values_survive_a_serialization_round_trip()
    {
        var rng = new System.Random(99);
        int n = Math.Min(Iterations, 40_000);
        var failures = new List<string>();
        for (int iter = 0; iter < n && failures.Count < 6; iter++)
        {
            string css = Random(rng);
            string s1 = CssSerializer.SerializeValues(CssSyntaxParser.ParseComponentValueList(css));
            string s2 = CssSerializer.SerializeValues(CssSyntaxParser.ParseComponentValueList(s1));
            if (s1 != s2)
            {
                failures.Add($"input {CssParsingFixtures.Str(css)}:\n s1={CssParsingFixtures.Str(s1)}\n s2={CssParsingFixtures.Str(s2)}");
            }
        }

        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [Theory]
    [InlineData("(", 200_000)]
    [InlineData("a{", 100_000)]
    [InlineData("@media screen{", 50_000)]
    [InlineData("a:is(", 50_000)]
    [InlineData("/*", 100_000)]
    [InlineData("\"\\", 100_000)]
    [InlineData("url(", 100_000)]
    [InlineData("a{b:c;", 100_000)]
    [InlineData("a,", 200_000)]
    [InlineData("@layer a;", 100_000)]
    [InlineData("&{", 50_000)]
    public void Hostile_repetition_is_fast_and_does_not_overflow_the_stack(string unit, int count)
    {
        string css = string.Concat(Enumerable.Repeat(unit, count));
        var sw = Stopwatch.StartNew();
        var sheet = CssStylesheetParser.Parse(css);
        string min = CssSerializer.Serialize(sheet, CssSerializationStyle.Minimal);
        sw.Stop();
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(10), $"{unit} x {count}: {sw.Elapsed}");
        Assert.NotNull(min);
    }

    [Fact]
    public void Parse_time_is_roughly_linear()
    {
        static double Time(int copies)
        {
            string css = string.Concat(Enumerable.Repeat("a.b > c:hover, d { color: red; margin: 1px 2px; &:is(e, f) { x: calc(1px + 2px) } }\n@media (min-width: 1px) { g { h: i } }\n", copies));
            _ = CssStylesheetParser.Parse(css[..200]);
            double best = double.MaxValue;
            for (int k = 0; k < 3; k++)
            {
                var sw = Stopwatch.StartNew();
                _ = CssStylesheetParser.Parse(css);
                best = Math.Min(best, sw.Elapsed.TotalMilliseconds);
            }

            return best;
        }

        double small = Time(2_000);
        double large = Time(16_000);
        Assert.True(large < small * 8 * 3 + 50, $"2k copies {small:F1} ms, 16k copies {large:F1} ms: not linear");
    }

    [Fact]
    public void Two_megabyte_stylesheet_benchmark()
    {
        var sb = new StringBuilder();
        int i = 0;
        while (sb.Length < 2_000_000)
        {
            sb.Append(CultureInfo.InvariantCulture, $".card-{i} > .title:not(.x, #y)::before, a[href^=\"http\"]:hover {{ color: rgb(1 2 3 / 50%); margin: 0 auto; background: url(img/{i}.png) no-repeat; --v-{i}: {{ a: b }}; &:is(.e, .f) > p {{ width: calc(100% - {i}px) }} }}\n@media (min-width: {i}px) and (orientation: landscape) {{ .m-{i} {{ display: grid; grid-template-columns: repeat(auto-fill, minmax(10px, 1fr)) }} }}\n");
            i++;
        }

        string css = sb.ToString();
        _ = CssStylesheetParser.Parse(css[..5000]);
        double tok = double.MaxValue;
        double parse = double.MaxValue;
        for (int k = 0; k < 5; k++)
        {
            var sw = Stopwatch.StartNew();
            var t = CssTokenizer.Tokenize(css);
            tok = Math.Min(tok, sw.Elapsed.TotalMilliseconds);
            sw.Restart();
            var sheet = CssStylesheetParser.Parse(css);
            parse = Math.Min(parse, sw.Elapsed.TotalMilliseconds);
            Assert.True(sheet.Rules.Length > 1000 && t.Length > 10000);
        }

        string line = string.Create(CultureInfo.InvariantCulture, $"css 2MB: chars={css.Length} tokenize_min_ms={tok:F1} parse_min_ms={parse:F1}");
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "css-perf.txt"), line + "\n");
        Assert.True(parse < 5000, line);
    }

    private static void CheckTokens(string css)
    {
        int last = 0;
        foreach (CssToken t in CssTokenizer.Tokenize(css))
        {
            Assert.True(t.Span.Start >= last && t.Span.End <= css.Length && t.Span.Length > 0, $"token {t} span {t.Span}");
            last = t.Span.End;
        }
    }

    private static void CheckRules(IEnumerable<CssSyntaxNode> nodes, TextSpan parent, int length)
    {
        int last = parent.Start;
        foreach (CssSyntaxNode n in nodes)
        {
            Assert.True(n.Span.Start >= last && n.Span.End <= parent.End && n.Span.End <= length, $"{n.GetType().Name} span {n.Span} not inside {parent} after {last}");
            last = n.Span.End;
            IEnumerable<CssSyntaxNode>? children = n switch
            {
                CssStyleRuleSyntax s => s.Items,
                CssGroupRuleSyntax g => g.Items,
                CssDeclarationBlockRuleSyntax b => b.Items,
                CssKeyframesRuleSyntax k => k.Keyframes,
                CssKeyframeRuleSyntax kf => kf.Items,
                _ => null,
            };
            if (children is not null)
            {
                CheckRules(children, n.Span, length);
            }
        }
    }
}
