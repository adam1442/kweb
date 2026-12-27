using System.Diagnostics;
using System.Globalization;
using System.Text;
using Kweb.Syntax.Html;

namespace Kweb.Syntax.Tests.Html;

/// <summary>Property tests: random soup never throws, terminates fast, spans are valid, tokens cover the input, serialisation settles.</summary>
public class HtmlFuzzTests
{
    private static readonly string[] Pieces =
    [
        "<", ">", "</", "/>", "<!--", "-->", "--!>", "<!", "<![CDATA[", "]]>", "<?", "?>", "<!DOCTYPE", " html", " PUBLIC \"x\"", "'", "\"", "=", " ", "\n", "\r\n", "\r", "\t", "\0",
        "&", "&amp;", "&amp", "&#", "&#x", "&#65;", "&#xD800;", "&#0;", "&notit;", "&lt", ";", "{", "}", "{a && b}", "\uD800", "\uDC00", "\uFFFE", "\u0001", "é", "😀",
        "<div>", "</div>", "<p>", "</p>", "<b>", "</b>", "<i>", "</i>", "<a href=x>", "</a>", "<table>", "</table>", "<tr>", "<td>", "</td>", "<tbody>", "<caption>", "<colgroup>", "<col>",
        "<select>", "<option>", "<optgroup>", "</select>", "<template>", "</template>", "<svg>", "</svg>", "<math>", "<mi>", "<annotation-xml encoding=text/html>", "<foreignObject>", "<desc>",
        "<script>", "</script>", "<style>", "</style>", "<textarea>", "</textarea>", "<title>", "<plaintext>", "<pre>\n", "<li>", "<dd>", "<h1>", "</h1>", "<form>", "</form>", "<button>", "<nobr>",
        "<frameset>", "<frame>", "<noscript>", "<html>", "<head>", "<body>", "</body>", "</html>", "<br>", "</br>", "<img src=a>", "<input type=hidden>", "<my-element x-y='1'>", "<font color=red>",
    ];

    private static int Iterations
    {
        get
        {
            string? env = Environment.GetEnvironmentVariable("KWEB_FUZZ_ITERATIONS");
            return env is not null ? int.Parse(env, CultureInfo.InvariantCulture) : 100_000;
        }
    }

    private static string Generate(Random random)
    {
        var sb = new StringBuilder();
        int count = random.Next(0, 40);
        bool chars = random.Next(5) == 0;
        for (int i = 0; i < count; i++)
        {
            if (chars)
            {
                sb.Append((char)random.Next(0, random.Next(2) == 0 ? 128 : 0xFFFF));
            }
            else
            {
                sb.Append(Pieces[random.Next(Pieces.Length)]);
            }
        }

        return sb.ToString();
    }

    private static void CheckNesting(HtmlSyntaxNode root, int length)
    {
        var work = new Stack<HtmlSyntaxNode>();
        work.Push(root);
        var whole = new TextSpan(0, length);
        while (work.Count > 0)
        {
            HtmlSyntaxNode n = work.Pop();
            Assert.True(whole.Contains(n.Span), $"span {n.Span} outside input of length {length}");
            foreach (HtmlSyntaxNode c in n.Children)
            {
                Assert.True(n.Span.Contains(c.Span), $"child span {c.Span} not nested in {n.Span}");
                work.Push(c);
            }

            if (n is ElementSyntax e)
            {
                Assert.True(n.Span.Contains(e.StartTagSpan) && n.Span.Contains(e.NameSpan) || e.IsImplied);
                if (e.EndTagSpan is { } end)
                {
                    Assert.True(n.Span.Contains(end));
                }

                foreach (AttributeSyntax a in e.Attributes)
                {
                    Assert.True(whole.Contains(a.NameSpan) && (a.ValueSpan is null || whole.Contains(a.ValueSpan.Value)));
                    if (a.ValueSpan is { } v)
                    {
                        Assert.True(a.Span.Contains(v));
                    }
                }
            }
        }
    }

    private static void CheckTokenCoverage(string input, ParseResult result)
    {
        var log = new HtmlErrorLog(enabled: true);
        var tokenizer = new HtmlTokenizer(input, log);
        var covered = new bool[input.Length + 1];
        int previousEnd = 0;
        while (true)
        {
            HtmlToken t = tokenizer.Next();
            if (t.Kind == HtmlTokenKind.EndOfFile)
            {
                break;
            }

            Assert.True(t.Span.Start >= previousEnd, $"token spans overlap or are out of order at {t.Span} (previous end {previousEnd})");
            Assert.True(t.Span.End <= input.Length);
            previousEnd = t.Span.End;
            for (int i = t.Span.Start; i < t.Span.End; i++)
            {
                covered[i] = true;
            }
        }

        foreach ((HtmlParseError _, TextSpan span) in log.Items)
        {
            for (int i = span.Start; i < span.End; i++)
            {
                covered[i] = true;
            }
        }

        for (int i = 0; i < input.Length; i++)
        {
            Assert.True(covered[i], $"offset {i} is neither in a token nor in a reported error");
        }

        Assert.All(result.Diagnostics, d => Assert.True(new TextSpan(0, input.Length).Contains(d.Span)));
    }

    [Fact]
    public void Random_input_never_throws_has_valid_spans_and_full_token_coverage()
    {
        var random = new Random(20260101);
        var clock = Stopwatch.StartNew();
        int n = Iterations;
        for (int i = 0; i < n; i++)
        {
            string input = Generate(random);
            ParseResult result = HtmlParser.Parse(SourceText.From(input));
            CheckNesting(result.Root, input.Length);
            if (i % 4 == 0)
            {
                CheckTokenCoverage(input, result);
            }

            if (i % 16 == 0)
            {
                var context = new FragmentContext(i % 32 == 0 ? "td" : "div");
                ParseResult fragment = HtmlParser.ParseFragment(SourceText.From(input), context);
                CheckNesting(fragment.Root, input.Length);
            }
        }

        TestContext.Current.SendDiagnosticMessage($"{n} random inputs in {clock.ElapsedMilliseconds} ms");
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(120), $"fuzz run took {clock.Elapsed}");
    }

    [Fact]
    public void Serialize_then_parse_reaches_a_fixpoint_after_one_round()
    {
        var random = new Random(77);
        int checkedInputs = 0;
        var failures = new StringBuilder();
        for (int i = 0; i < Math.Min(Iterations, 20_000); i++)
        {
            string input = Generate(random);
            if (input.Contains("plaintext", StringComparison.Ordinal) || input.Contains("<pre", StringComparison.Ordinal) || input.Contains("<textarea", StringComparison.Ordinal))
            {
                // Second documented exception: the current WHATWG serialisation no longer re-inserts the line feed that the parser drops
                // after <pre>/<textarea>/<listing>, so a leading line feed in their content disappears on every round (ADR-0020).
                // A <plaintext> element can never be closed: its serialised end tag is re-parsed as text, so the output grows by
                // design (browsers behave the same). This is the only documented exception to the fixpoint property.
                continue;
            }

            string once = HtmlSerializer.Serialize(HtmlParser.Parse(SourceText.From(input)).Root);
            string twice = HtmlSerializer.Serialize(HtmlParser.Parse(SourceText.From(once)).Root);
            string thrice = HtmlSerializer.Serialize(HtmlParser.Parse(SourceText.From(twice)).Root);
            checkedInputs++;
            if (twice != thrice && failures.Length < 4000)
            {
                failures.AppendLine(CultureInfo.InvariantCulture, $"input {input.Replace("\n", "\\n", StringComparison.Ordinal)}\n  1: {once}\n  2: {twice}\n  3: {thrice}");
            }
        }

        Assert.True(checkedInputs > 0);
        Assert.True(failures.Length == 0, failures.ToString());
    }

    [Theory]
    [InlineData("<b>", 200_000)]
    [InlineData("<a>", 200_000)]
    [InlineData("<div><p>", 50_000)]
    [InlineData("<div>", 100_000)]
    [InlineData("<div><span>", 40_000)]
    [InlineData("<ul><li>", 30_000)]
    [InlineData("<a><b>", 100_000)]
    [InlineData("<a><div>", 50_000)]
    [InlineData("<b></i>", 100_000)]
    [InlineData("<span></div>", 100_000)]
    [InlineData("<noscript><a>", 50_000)]
    [InlineData("<table><td>", 50_000)]
    [InlineData("<b><i><p></b></i>", 50_000)]
    [InlineData("&amp", 200_000)]
    [InlineData("<!--", 200_000)]
    [InlineData("<a b=", 200_000)]
    [InlineData("<svg><p>", 20_000)]
    [InlineData("<select><option>", 20_000)]
    public void Hostile_repetitions_terminate_quickly_without_stack_overflow(string unit, int repeat)
    {
        ArgumentNullException.ThrowIfNull(unit);
        var sb = new StringBuilder(unit.Length * repeat);
        for (int i = 0; i < repeat; i++)
        {
            sb.Append(unit);
        }

        string input = sb.ToString();
        var clock = Stopwatch.StartNew();
        ParseResult result = HtmlParser.Parse(SourceText.From(input));
        string html = HtmlSerializer.Serialize(result.Root);
        Assert.True(html.Length >= 0);
        CheckNesting(result.Root, input.Length);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20), $"{unit} x {repeat} took {clock.Elapsed}");
    }

    [Fact]
    public void Corpus_sizes_guard_against_a_vacuous_pass()
    {
        int tree = Html5libFixtures.TreeFiles().Sum(static f => Html5libFixtures.ParseDat(f).Count);
        Assert.True(tree > 1500, $"only {tree} tree-construction cases found");
        TestContext.Current.SendDiagnosticMessage($"tree-construction cases: {tree}, exclusions: {Html5libFixtures.Exclusions.Count}");
        Assert.True(Html5libFixtures.TokenizerFiles().Count() >= 12);
    }
}
