using Kweb.Syntax.Css;

namespace Kweb.Syntax.Tests.Css;

public class CssSelectorTests
{
    /// <summary>Selectors Level 4 §17 examples (specificity table) plus the :is/:where/:nth-child prose examples.</summary>
    public static TheoryData<string, int, int, int> SpecificityCases => new()
    {
        { "*", 0, 0, 0 },
        { "LI", 0, 0, 1 },
        { "UL LI", 0, 0, 2 },
        { "UL OL+LI", 0, 0, 3 },
        { "H1 + *[REL=up]", 0, 1, 1 },
        { "UL OL LI.red", 0, 1, 3 },
        { "LI.red.level", 0, 2, 1 },
        { "#x34y", 1, 0, 0 },
        { "#s12:not(FOO)", 1, 0, 1 },
        { ".foo :is(.bar, #baz)", 1, 1, 0 },
        { ":is(em, #foo)", 1, 0, 0 },
        { ".qux:where(em, #foo#bar#baz)", 0, 1, 0 },
        { ":nth-child(even of li, .item)", 0, 2, 0 },
        { ":nth-child(2n+1)", 0, 1, 0 },
        { ":not(.a, #b)", 1, 0, 0 },
        { ":has(> a, .b)", 0, 1, 0 },
        { "a::before", 0, 0, 2 },
        { "a:hover::before", 0, 1, 2 },
        { ":where(#a)", 0, 0, 0 },
        { ":is()", 0, 0, 0 },
        { ":is(:unknown, .a)", 0, 1, 0 },
    };

    [Theory]
    [MemberData(nameof(SpecificityCases))]
    public void Specificity_matches_the_specification(string selector, int a, int b, int c)
    {
        var list = CssSelectors.Parse(selector);
        Assert.NotNull(list);
        Assert.Equal(new CssSpecificity(a, b, c), list.GetSpecificity());
    }

    public static TheoryData<string, string> SerializationCases => new()
    {
        { "a>b", "a > b" },
        { "a   b", "a b" },
        { "A+B~C", "A + B ~ C" },
        { "a[href]", "a[href]" },
        { "[a=b]", "[a=\"b\"]" },
        { "[a='b' i]", "[a=\"b\" i]" },
        { "[ a ~= b s ]", "[a~=\"b\" s]" },
        { "[a|=b][c^=d][e$=f][g*=h]", "[a|=\"b\"][c^=\"d\"][e$=\"f\"][g*=\"h\"]" },
        { "[ns|a]", "[ns|a]" },
        { "[*|a]", "[*|a]" },
        { "[|a]", "[|a]" },
        { "*|*", "*|*" },
        { "svg|a", "svg|a" },
        { "|a", "|a" },
        { "ns|*", "ns|*" },
        { ".a.b#c", ".a.b#c" },
        { ":is(a,b)", ":is(a, b)" },
        { ":NOT(.a)", ":not(.a)" },
        { ":nth-child(2N+1 of .a,b)", ":nth-child(2n+1 of .a, b)" },
        { ":nth-child( odd )", ":nth-child(2n+1)" },
        { ":nth-last-of-type(-n+3)", ":nth-last-of-type(-n+3)" },
        { "a::BEFORE", "a::before" },
        { "a:before", "a::before" },
        { "::selection", "::selection" },
        { "a:hover::before", "a:hover::before" },
        { "a::before:hover", "a::before:hover" },
        { ":has(> img)", ":has(> img)" },
        { ":has(a,+ b)", ":has(a, + b)" },
        { ":is()", ":is()" },
        { ".a:is(:bad, .b)", ".a:is(.b)" },
        { ":is(::before)", ":is()" },
        { ":is(a b", ":is(a b)" },
        { ":lang(en,\"de\")", ":lang(en,\"de\")" },
        { ":dir(rtl)", ":dir(rtl)" },
        { "#\\31 23", "#\\31 23" },
        { ".a\\.b", ".a\\.b" },
        { "a || b", "a || b" },
        { "a,b , c", "a, b, c" },
        { "&", "&" },
        { ".a &.b", ".a &.b" },
        { "::part(foo bar)", "::part(foo bar)" },
        { "::slotted(.x)", "::slotted(.x)" },
        { ":host(.x)", ":host(.x)" },
        { "[a=\"x\\\"y\"]", "[a=\"x\\\"y\"]" },
        { "[a", "[a]" },
        { "a:not(:is(.b,#c))", "a:not(:is(.b, #c))" },
    };

    [Theory]
    [MemberData(nameof(SerializationCases))]
    public void Serialization_is_canonical_and_a_fixpoint(string input, string expected)
    {
        var list = CssSelectors.Parse(input);
        Assert.NotNull(list);
        string text = list.ToString();
        Assert.Equal(expected, text);
        var again = CssSelectors.Parse(text);
        Assert.NotNull(again);
        Assert.Equal(text, again.ToString());
    }

    public static TheoryData<string> InvalidCases => new()
    {
        string.Empty, " ", "a >", "> a", ", a", "a,", "a,,b", "a::before b", ":unknown", "::unknown", ":hover()", ":not", "a:not()", ":not(:bad)",
        ":not(a,)", "#1a", ". a", "a::before:first-child", ":not(::after)", ":has()", ":has(:bad)", ":nth-child(foo)", ":nth-child(2n+)",
        ":nth-child(2n of)", "a b >", "[a=]", "[=a]", "[a=1]", "[a b]", "[a=b c]", "[a=b i j]", "a | b", "@a", "a%", ":lang()", ":dir(up)", "::part()",
        "::highlight()", "a:", "a::", ":::before", "a !important", "{}", "a;b", ":host(a b)", "::slotted(a b)", ":nth-child(2n+1 of)", "||", "*|", "a|",
    };

    [Theory]
    [MemberData(nameof(InvalidCases))]
    public void Invalid_selectors_are_rejected_with_a_diagnostic(string input)
    {
        var bag = new DiagnosticBag();
        var list = CssSelectors.Parse(input, bag);
        Assert.Null(list);
        Assert.True(bag.Count > 0);
    }

    [Fact]
    public void Forgiving_lists_drop_invalid_items_but_keep_the_rest()
    {
        var list = CssSelectors.Parse(":is(:bad, .a, , ::before, b)");
        Assert.NotNull(list);
        var is1 = Assert.IsType<CssPseudoClassSelector>(list.Selectors[0].Compounds[0].Parts[0]);
        Assert.True(is1.Selectors!.IsForgiving);
        Assert.Equal(2, is1.Selectors.Selectors.Length);
    }

    [Fact]
    public void Unforgiving_lists_reject_the_whole_rule()
    {
        Assert.Null(CssSelectors.Parse("a, :bad, b"));
        Assert.Null(CssSelectors.Parse(":not(.a, :bad)"));
        Assert.Null(CssSelectors.Parse(":has(a, :bad)"));
    }

    [Fact]
    public void Unsupported_features_are_flagged_and_reported()
    {
        var bag = new DiagnosticBag();
        var list = CssSelectors.Parse("a || b, ::part(x), ::slotted(y), :host", bag);
        Assert.NotNull(list);
        Assert.True(list.Features.HasFlag(CssSelectorFeatures.ColumnCombinator));
        Assert.True(list.Features.HasFlag(CssSelectorFeatures.ShadowSelectors));
        var ids = bag.ToImmutable().Select(d => d.Id).ToArray();
        Assert.Contains("KWEB2001", ids);
        Assert.Contains("KWEB2002", ids);
    }

    [Fact]
    public void Namespaces_are_parsed()
    {
        var list = CssSelectors.Parse("*|a, |b, ns|*, c");
        Assert.NotNull(list);
        var t = list.Selectors.Select(s => Assert.IsType<CssTypeSelector>(s.Compounds[0].Parts[0])).ToArray();
        Assert.Equal(("*", "a"), (t[0].Namespace, t[0].LocalName));
        Assert.Equal(("", "b"), (t[1].Namespace, t[1].LocalName));
        Assert.True(t[2].IsUniversal);
        Assert.Equal("ns", t[2].Namespace);
        Assert.Null(t[3].Namespace);
    }

    public static TheoryData<string, string> NestedCases => new()
    {
        { ".b", "& .b" },
        { "> .b", "& > .b" },
        { "+ .b, ~ .c", "& + .b, & ~ .c" },
        { "& .b", "& .b" },
        { "&:hover", "&:hover" },
        { ".a &", ".a &" },
        { "a:hover", "& a:hover" },
        { ":is(&, .x) b", ":is(&, .x) b" },
    };

    [Theory]
    [MemberData(nameof(NestedCases))]
    public void Nested_selectors_serialize_with_explicit_nesting(string input, string expected)
    {
        var list = CssSelectors.Parse(input, null, CssSelectorContext.Nested);
        Assert.NotNull(list);
        Assert.Equal(expected, list.ToString());
    }

    [Fact]
    public void Nesting_selector_specificity_is_the_largest_of_the_parent_list()
    {
        // css-nesting-1 §4: "#a, b { & c { } }": & is (1,0,0), so "& c" is (1,0,1).
        var parent = CssSelectors.Parse("#a, b");
        var inner = CssSelectors.Parse("& c", null, CssSelectorContext.Nested);
        Assert.NotNull(parent);
        Assert.NotNull(inner);
        Assert.Equal(new CssSpecificity(1, 0, 1), inner.GetSpecificity(parent));
        Assert.Equal(new CssSpecificity(0, 0, 1), inner.GetSpecificity());

        var relative = CssSelectors.Parse("> .bar", null, CssSelectorContext.Nested);
        var amp = CssSelectors.Parse("& > .bar", null, CssSelectorContext.Nested);
        var foo = CssSelectors.Parse(".foo");
        Assert.NotNull(relative);
        Assert.NotNull(amp);
        Assert.Equal(amp.GetSpecificity(foo), relative.GetSpecificity(foo));
        Assert.Equal(new CssSpecificity(0, 2, 0), relative.GetSpecificity(foo));
    }

    [Fact]
    public void Spans_cover_the_source_text()
    {
        var list = CssSelectors.Parse("div.a > p");
        Assert.NotNull(list);
        Assert.Equal(new TextSpan(0, 9), list.Span);
        Assert.Equal(new TextSpan(0, 9), list.Selectors[0].Span);
        Assert.Equal(new TextSpan(0, 5), list.Selectors[0].Compounds[0].Span);
        Assert.Equal(new TextSpan(8, 1), list.Selectors[0].Compounds[1].Span);
    }

    [Theory]
    [InlineData("a", "a")]
    [InlineData("a\\", "a\uFFFD")]
    public void Escapes_decode_in_names(string input, string name)
    {
        var list = CssSelectors.Parse(input);
        Assert.NotNull(list);
        Assert.Equal(name, ((CssTypeSelector)list.Selectors[0].Compounds[0].Parts[0]).LocalName);
    }
}
