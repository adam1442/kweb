using Kweb.Dom;
using Kweb.Style.Media;
using Xunit;
using static Kweb.Style.Tests.Util;

namespace Kweb.Style.Tests;

public class MediaTests
{
    private static readonly MediaEnvironment Env = new() { Width = 800, Height = 600 };

    [Theory]
    [InlineData("(min-width: 600px)", true)]
    [InlineData("(min-width: 801px)", false)]
    [InlineData("(max-width: 800px)", true)]
    [InlineData("(width: 800px)", true)]
    [InlineData("(width >= 800px)", true)]
    [InlineData("(width > 800px)", false)]
    [InlineData("(600px > width)", false)]
    [InlineData("(600px < width)", true)]
    [InlineData("(400px <= width <= 800px)", true)]
    [InlineData("(400px < width < 800px)", false)]
    [InlineData("(800px >= width >= 400px)", true)]
    [InlineData("(width = 800px)", true)]
    [InlineData("(min-height: 50em)", false)]
    [InlineData("(min-width: 50em)", true)]
    [InlineData("(aspect-ratio > 1/1)", true)]
    [InlineData("(aspect-ratio: 4/3)", true)]
    [InlineData("(min-aspect-ratio: 16/9)", false)]
    [InlineData("(orientation: landscape)", true)]
    [InlineData("(orientation: portrait)", false)]
    [InlineData("(color)", true)]
    [InlineData("(monochrome)", false)]
    [InlineData("(min-color: 8)", true)]
    [InlineData("(color: 10)", false)]
    [InlineData("(resolution: 1dppx)", true)]
    [InlineData("(resolution >= 96dpi)", true)]
    [InlineData("(min-resolution: 2x)", false)]
    [InlineData("(resolution: 192dpi)", false)]
    [InlineData("(prefers-color-scheme: light)", true)]
    [InlineData("(prefers-color-scheme: dark)", false)]
    [InlineData("(prefers-reduced-motion: reduce)", false)]
    [InlineData("(prefers-reduced-motion: no-preference)", true)]
    [InlineData("(prefers-contrast: more)", false)]
    [InlineData("(forced-colors: none)", true)]
    [InlineData("(hover: hover) and (pointer: fine)", true)]
    [InlineData("(any-hover: none)", false)]
    [InlineData("(any-pointer: coarse)", false)]
    [InlineData("(update: fast)", true)]
    [InlineData("(display-mode: browser)", true)]
    [InlineData("(display-mode: standalone)", false)]
    [InlineData("(scripting: none)", true)]
    [InlineData("(color-gamut: srgb)", true)]
    [InlineData("(color-gamut: p3)", false)]
    [InlineData("screen", true)]
    [InlineData("print", false)]
    [InlineData("all", true)]
    [InlineData("tv", false)]
    [InlineData("screen and (min-width: 1px)", true)]
    [InlineData("not print", true)]
    [InlineData("not all and (monochrome)", true)]
    [InlineData("only screen", true)]
    [InlineData("print, (min-width: 100px)", true)]
    [InlineData("(min-width: 100px) and (max-width: 200px), print", false)]
    [InlineData("(min-width: 100px) or (max-width: 200px)", true)]
    [InlineData("not ((min-width: 100px) and (max-width: 200px))", true)]
    [InlineData("", true)]
    public void Evaluates(string query, bool expected) => Assert.Equal(expected, MediaQueryEvaluator.Matches(query, Env));

    [Theory]
    [InlineData("(min-width: banana)")]
    [InlineData("(min-width: -5px) and (max-width: 1px)")]
    [InlineData("(foo: bar)")]
    [InlineData("not (foo: bar)")]
    [InlineData("(min-width)")]
    [InlineData("(orientation: sideways)")]
    [InlineData("(min-prefers-color-scheme: light)")]
    [InlineData("(color: 1.5)")]
    [InlineData("(width <> 3px)")]
    [InlineData("(400px <= width >= 100px)")]
    [InlineData("(min-aspect-ratio: 1/x)")]
    [InlineData("(resolution: 2px)")]
    [InlineData("screen and")]
    [InlineData("and screen")]
    [InlineData("(min-width: 1px) and or (max-width: 1px)")]
    public void Invalid_or_unknown_queries_do_not_match(string query) => Assert.False(MediaQueryEvaluator.Matches(query, Env));

    [Fact]
    public void A_failing_query_does_not_hide_a_later_valid_one() => Assert.True(MediaQueryEvaluator.Matches("(foo: bar), (min-width: 1px)", Env));

    [Fact]
    public void Environment_values_are_consulted()
    {
        var env = new MediaEnvironment
        {
            Width = 400, Height = 900, Resolution = 2, Scheme = ColorScheme.Dark, ReducedMotion = true, Contrast = ContrastPreference.More, ForcedColors = true,
            Hover = HoverCapability.None, Pointer = PointerCapability.Coarse, AnyPointer = PointerCapability.Coarse, AnyHover = HoverCapability.None, Gamut = ColorGamut.P3, MediaType = "print",
        };
        foreach (string q in new[] { "(orientation: portrait)", "(resolution: 2dppx)", "(resolution: 192dpi)", "(prefers-color-scheme: dark)", "(prefers-reduced-motion: reduce)", "(prefers-contrast: more)",
            "(forced-colors: active)", "(hover: none)", "(pointer: coarse)", "(any-hover: none)", "(color-gamut: p3)", "(color-gamut: srgb)", "print", "(prefers-reduced-motion)", "(hover: none) and (pointer: coarse)" })
        {
            Assert.True(MediaQueryEvaluator.Matches(q, env), q);
        }

        Assert.False(MediaQueryEvaluator.Matches("screen", env));
        Assert.False(MediaQueryEvaluator.Matches("(hover)", env));
    }

    [Fact]
    public void Media_rules_follow_the_environment_and_only_dependent_changes_invalidate()
    {
        const string Css = "#t { color: black } @media (min-width: 600px) { #t { color: green } } @media (min-width: 900px) { #t { color: blue } }";
        (Document d, StyleEngine e) = Load("<div id=t></div>", Css, new StyleEngineOptions { UserAgentStyleSheet = false, Media = Env });
        Element t = d.GetElementById("t")!;
        Assert.Equal("rgb(0, 128, 0)", e.GetResolvedValue(t, "color"));

        // The theme is not mentioned by any rule: nothing is recomputed.
        Assert.False(e.SetMediaEnvironment(Env with { Scheme = ColorScheme.Dark }));
        e.Recalc();
        Assert.Equal(0, e.LastRecalcCount);

        Assert.True(e.SetMediaEnvironment(Env with { Width = 1000, Scheme = ColorScheme.Dark }));
        Assert.Equal("rgb(0, 0, 255)", e.GetResolvedValue(t, "color"));
        Assert.True(e.SetMediaEnvironment(Env with { Width = 500 }));
        Assert.Equal("rgb(0, 0, 0)", e.GetResolvedValue(t, "color"));
    }

    [Fact]
    public void Dark_scheme_rules_apply_when_the_host_reports_dark()
    {
        const string Css = "#t { color: black } @media (prefers-color-scheme: dark) { #t { color: white } }";
        (Document d, StyleEngine e) = Load("<div id=t></div>", Css, new StyleEngineOptions { UserAgentStyleSheet = false, Media = Env });
        Element t = d.GetElementById("t")!;
        Assert.Equal("rgb(0, 0, 0)", e.GetResolvedValue(t, "color"));
        Assert.True(e.SetMediaEnvironment(Env with { Scheme = ColorScheme.Dark }));
        Assert.Equal("rgb(255, 255, 255)", e.GetResolvedValue(t, "color"));
    }

    [Fact]
    public void Viewport_units_follow_the_environment()
    {
        (Document d, StyleEngine e) = Load("<div id=t style='width: 10vw'></div>", string.Empty, new StyleEngineOptions { UserAgentStyleSheet = false, Media = Env });
        Element t = d.GetElementById("t")!;
        Assert.Equal("80px", e.GetResolvedValue(t, "width"));
        e.SetMediaEnvironment(Env with { Width = 400 });
        Assert.Equal("40px", e.GetResolvedValue(t, "width"));
    }

    [Fact]
    public void Features_of_a_query_list_are_reported()
    {
        var queries = Kweb.Syntax.Css.CssConditions.ParseMediaQueryList("screen and (min-width: 1px) and (prefers-color-scheme: dark), (400px < height)", null);
        Assert.Equal(["height", "prefers-color-scheme", "type", "width"], MediaQueryEvaluator.FeaturesOf(queries).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("(min-width: 300px)", 400, 200, false, true)]
    [InlineData("(inline-size > 500px)", 400, 200, false, false)]
    [InlineData("(inline-size > 150px)", 400, 200, true, true)]
    [InlineData("(block-size = 200px)", 400, 200, false, true)]
    [InlineData("(300px < width < 500px) and (height <= 200px)", 400, 200, false, true)]
    [InlineData("(aspect-ratio > 1)", 400, 200, false, true)]
    [InlineData("(orientation: portrait)", 400, 200, false, false)]
    [InlineData("not (width < 100px)", 400, 200, false, true)]
    [InlineData("(prefers-color-scheme: light)", 400, 200, false, false)]
    [InlineData("(resolution: 1dppx)", 400, 200, false, false)]
    public void Container_size_queries(string condition, double w, double h, bool vertical, bool expected)
    {
        var rule = (Kweb.Syntax.Css.CssContainerRuleSyntax)Kweb.Syntax.Css.CssStylesheetParser.Parse("@container " + condition + " { a { color: red } }").Rules[0];
        Assert.Equal(expected, MediaQueryEvaluator.EvaluateContainer(rule.Query.Condition!, w, h, vertical) == MediaResult.True);
    }
}
