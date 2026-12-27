using System.Collections.Immutable;
using Kweb.Syntax.Css;

namespace Kweb.Syntax.Tests.Css;

public class CssStylesheetTests
{
    private static CssStylesheetSyntax P(string css) => CssStylesheetParser.Parse(css);

    private static string[] Ids(CssStylesheetSyntax s) => s.Diagnostics.Select(d => d.Id).ToArray();

    [Fact]
    public void Style_rule_keeps_declarations_values_and_important()
    {
        var s = P("a, b > c { color: red; margin: 0 auto !IMPORTANT; --x:  { a: b } ; }");
        var r = Assert.IsType<CssStyleRuleSyntax>(Assert.Single(s.Rules));
        Assert.Equal("a, b > c", r.Selectors.ToString());
        var d = r.Declarations.ToArray();
        Assert.Equal(3, d.Length);
        Assert.Equal("color", d[0].Name);
        Assert.Equal("red", CssSerializer.SerializeValues(d[0].Value));
        Assert.True(d[1].Important);
        Assert.Equal("0 auto", CssSerializer.SerializeValues(d[1].Value));
        Assert.True(d[2].IsCustomProperty);
        Assert.Equal("{ a: b }", d[2].OriginalValueText);
        Assert.Empty(s.Diagnostics);
    }

    [Fact]
    public void Typed_value_hook_runs_the_supplied_parser()
    {
        var r = Assert.IsType<CssStyleRuleSyntax>(Assert.Single(P("a{width: 12px}").Rules));
        Assert.True(r.Declarations.Single().TryParseValue(new PxParser(), null, out double px));
        Assert.Equal(12, px);
    }

    private sealed class PxParser : ICssValueParser<double>
    {
        public bool TryParse(ImmutableArray<CssComponentValue> value, DiagnosticBag? diagnostics, out double result)
        {
            result = 0;
            if (value is [CssToken { Kind: CssTokenKind.Dimension } t] && t.Value == "px")
            {
                result = t.Number;
                return true;
            }

            return false;
        }
    }

    [Fact]
    public void Nesting_examples_from_css_nesting_1()
    {
        var s = P(".foo { color: red; & .bar { color: blue; } a { x: y } &:hover { } > .c { } + .d { } color: green; .e & { } }");
        var r = Assert.IsType<CssStyleRuleSyntax>(Assert.Single(s.Rules));
        string[] nested = r.NestedRules.Cast<CssStyleRuleSyntax>().Select(n => n.Selectors.ToString()).ToArray();
        Assert.Equal(["& .bar", "& a", "&:hover", "& > .c", "& + .d", ".e &"], nested);
        Assert.IsType<CssDeclarationSyntax>(r.Items[0]);
        Assert.IsType<CssStyleRuleSyntax>(r.Items[1]);
        Assert.Equal("green", CssSerializer.SerializeValues(((CssDeclarationSyntax)r.Items[^2]).Value));
        Assert.Empty(s.Diagnostics);
    }

    [Fact]
    public void Nested_group_rules_hold_declarations_and_rules()
    {
        var s = P(".foo { color: red; @media (min-width: 1px) { color: blue; & b { x: y } } @supports (a: b) { c: d } @container (width > 1px) { e: f } @layer l { g: h } @scope (.x) { i: j } @starting-style { k: l } }");
        var r = Assert.IsType<CssStyleRuleSyntax>(Assert.Single(s.Rules));
        var groups = r.NestedRules.Cast<CssGroupRuleSyntax>().ToArray();
        Assert.Equal(6, groups.Length);
        Assert.IsType<CssMediaRuleSyntax>(groups[0]);
        Assert.Single(groups[0].Declarations);
        Assert.Single(groups[0].Rules);
        Assert.All(groups.Skip(1), g => Assert.Single(g.Declarations));
        Assert.Empty(s.Diagnostics);
    }

    [Fact]
    public void Top_level_group_rules_drop_declarations_and_keep_rules()
    {
        var s = P("@media screen { a { b: c } color: red; }");
        var m = Assert.IsType<CssMediaRuleSyntax>(Assert.Single(s.Rules));
        Assert.Single(m.Rules);
        Assert.Empty(m.Declarations);
    }

    [Fact]
    public void Layer_forms_scope_and_container_are_typed()
    {
        var s = P("@layer a, b.c; @layer { x { y: z } } @layer base { } @container card (min-width: 400px) { p { q: r } } @scope (.a) to (> .b) { :scope { c: d } > p { e: f } }");
        var rules = s.Rules;
        var stmt = Assert.IsType<CssLayerRuleSyntax>(rules[0]);
        Assert.True(stmt.IsStatement);
        Assert.Equal(2, stmt.Names.Length);
        Assert.Equal(["b", "c"], stmt.Names[1]);
        Assert.Empty(Assert.IsType<CssLayerRuleSyntax>(rules[1]).Names);
        Assert.Equal(["base"], Assert.IsType<CssLayerRuleSyntax>(rules[2]).Names[0]);
        var c = Assert.IsType<CssContainerRuleSyntax>(rules[3]);
        Assert.Equal("card", c.Query.Name);
        Assert.Equal(CssConditionKind.Feature, c.Query.Condition!.Kind);
        var sc = Assert.IsType<CssScopeRuleSyntax>(rules[4]);
        Assert.Equal(".a", sc.Start!.ToString());
        Assert.Equal("> .b", sc.End!.ToString());
        Assert.Equal([":scope", "> p"], sc.Rules.Cast<CssStyleRuleSyntax>().Select(x => x.Selectors.ToString()).OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.Empty(s.Diagnostics);
    }

    [Fact]
    public void Import_namespace_charset_and_ordering()
    {
        var s = P("@charset \"utf-8\";\n@import url(a.css) layer(x.y) supports(display: grid) screen and (min-width: 1px);\n@import 'b.css' layer;\n@namespace svg url(http://www.w3.org/2000/svg);\n@namespace \"http://www.w3.org/1999/xhtml\";\na{b:c}\n@import 'late.css';");
        var cs = Assert.IsType<CssCharsetRuleSyntax>(s.Rules[0]);
        Assert.Equal("utf-8", cs.Encoding);
        var i1 = Assert.IsType<CssImportRuleSyntax>(s.Rules[1]);
        Assert.Equal("a.css", i1.Url);
        Assert.True(i1.HasLayer);
        Assert.Equal(["x", "y"], i1.LayerName);
        Assert.Equal(CssConditionKind.Declaration, i1.Supports!.Kind);
        Assert.Equal("screen", i1.Media[0].MediaType);
        var i2 = Assert.IsType<CssImportRuleSyntax>(s.Rules[2]);
        Assert.True(i2.HasLayer);
        Assert.Empty(i2.LayerName);
        var n1 = Assert.IsType<CssNamespaceRuleSyntax>(s.Rules[3]);
        Assert.Equal("svg", n1.Prefix);
        Assert.Null(Assert.IsType<CssNamespaceRuleSyntax>(s.Rules[4]).Prefix);
        Assert.Equal(6, s.Rules.Length);
        Assert.Contains("KWEB1347", Ids(s));
        Assert.IsType<CssStyleRuleSyntax>(s.Rules[5]);
    }

    [Fact]
    public void Charset_is_only_recognised_at_the_very_start()
    {
        Assert.Contains("KWEB1350", Ids(P(" @charset \"utf-8\"; a{b:c}")));
        Assert.Contains("KWEB1350", Ids(P("@charset 'utf-8'; a{b:c}")));
        Assert.Contains("KWEB1350", Ids(P("a{b:c} @charset \"utf-8\";")));
        Assert.Empty(Ids(P("@charset \"utf-8\"; a{b:c}")));
    }

    [Fact]
    public void Declaration_block_rules_keyframes_and_page()
    {
        var s = P("@font-face { font-family: X; src: url(x.woff2) format('woff2'); unicode-range: U+0-7F, U+4?? }\n@property --x { syntax: '<length>'; inherits: false; initial-value: 0px }\n@keyframes spin { from { a: b } 50%, 75% { c: d } to { e: f } bad { g: h } }\n@page :first { margin: 1cm; @top-left { content: 'x' } }");
        var ff = Assert.IsType<CssDeclarationBlockRuleSyntax>(s.Rules[0]);
        Assert.Equal(3, ff.Declarations.Count());
        Assert.True(CssMicrosyntax.TryParseUnicodeRangeList(ff.Declarations.Last().Value.AsSpan(), out var ranges));
        Assert.Equal([new CssUnicodeRange(0, 0x7F), new CssUnicodeRange(0x400, 0x4FF)], ranges);
        var prop = Assert.IsType<CssDeclarationBlockRuleSyntax>(s.Rules[1]);
        Assert.Equal("--x", prop.PropertyName);
        var kf = Assert.IsType<CssKeyframesRuleSyntax>(s.Rules[2]);
        Assert.Equal("spin", kf.AnimationName);
        Assert.Equal(3, kf.Keyframes.Length);
        Assert.Equal([50.0, 75.0], kf.Keyframes[1].Offsets);
        Assert.Contains("KWEB1345", Ids(s));
        var page = Assert.IsType<CssDeclarationBlockRuleSyntax>(s.Rules[3]);
        Assert.Equal(CssDeclarationBlockKind.Page, page.Kind);
        Assert.Contains(page.Items, i => i is CssUnknownAtRuleSyntax { Name: "top-left" });
    }

    [Fact]
    public void Unknown_at_rules_are_preserved_with_a_diagnostic()
    {
        var s = P("@foo bar (baz) { a { b: c } } @qux;");
        var u = Assert.IsType<CssUnknownAtRuleSyntax>(s.Rules[0]);
        Assert.Equal("foo", u.Name);
        Assert.NotNull(u.Block);
        Assert.IsType<CssUnknownAtRuleSyntax>(s.Rules[1]);
        Assert.Equal(["KWEB1340", "KWEB1340"], Ids(s));
    }

    [Theory]
    [InlineData("a:unknown { b: c } d { e: f }", 1, "KWEB1320")]
    [InlineData("a { b: c", 1, "KWEB1310")]
    [InlineData("a { b: \"unclosed", 1, "KWEB1301")]
    [InlineData("a { b: url(x y) } c { d: e }", 2, "KWEB1303")]
    [InlineData("} a { b: c }", 0, "KWEB1320")]
    [InlineData("@media screen; a { b: c }", 1, "KWEB1348")]
    [InlineData("@import 'a.css' { } b { c: d }", 1, "KWEB1349")]
    [InlineData("color: red; a { b: c } d { e: f }", 1, "KWEB1320")]
    [InlineData("a, :bad { b: c } e { f: g }", 1, "KWEB1320")]
    [InlineData("@supports (a:b) and (c:d) or (e:f) { x { y: z } } w { v: u }", 1, "KWEB1343")]
    [InlineData("@layer a b { } @layer ; c { d: e }", 1, "KWEB1346")]
    [InlineData("<!-- a { b: c } -->", 1, null)]
    public void Recovery_keeps_following_rules_and_reports(string css, int expectedRules, string? diagnostic)
    {
        var s = P(css);
        Assert.Equal(expectedRules, s.Rules.Length);
        if (diagnostic is not null)
        {
            Assert.Contains(diagnostic, Ids(s));
        }
    }

    [Fact]
    public void Declarations_hook_for_style_attributes()
    {
        var bag = new DiagnosticBag();
        var d = CssStylesheetParser.ParseDeclarations("color: red; bogus; margin: 1px !important", bag);
        Assert.Equal(["color", "margin"], d.Select(x => x.Name).ToArray());
        Assert.True(d[1].Important);
    }

    [Fact]
    public void Bytes_entry_point_applies_charset_detection()
    {
        byte[] bytes = [.. "@charset \"ISO-8859-5\"; a { content: \""u8, 0xE9, .. "\" }"u8];
        var s = CssStylesheetParser.ParseBytes(bytes, null, null);
        var r = Assert.IsType<CssStyleRuleSyntax>(s.Rules[1]);
        Assert.Equal("\"щ\"", CssSerializer.SerializeValues(r.Declarations.Single().Value));
    }

    [Fact]
    public void Serializer_minimal_and_pretty()
    {
        var s = P("a ,b{color:red;margin:0 !important}@media (min-width:1px){.x>.y{z:1}}@font-face{font-family:q}.n{c:d;&:hover{e:f}g:h}");
        Assert.Equal("a, b{color:red;margin:0!important}@media (min-width:1px){.x > .y{z:1}}@font-face{font-family:q}.n{c:d;&:hover{e:f}g:h}", CssSerializer.Serialize(s, CssSerializationStyle.Minimal));
        string pretty = CssSerializer.Serialize(s, CssSerializationStyle.Pretty);
        Assert.StartsWith("a, b {\n  color: red;\n  margin: 0 !important;\n}\n", pretty, StringComparison.Ordinal);
        Assert.Equal(pretty, CssSerializer.Serialize(P(pretty), CssSerializationStyle.Pretty));
    }

    [Fact]
    public void Visitor_walks_the_tree()
    {
        var s = P("a{b:c;d{e:f}} @media x{g{h:i}} @keyframes k{from{j:k}}");
        var v = new CountingVisitor();
        v.Visit(s);
        Assert.Equal(4, v.Declarations);
        Assert.Equal(3, v.StyleRules);
    }

    private sealed class CountingVisitor : CssSyntaxVisitor
    {
        public int Declarations { get; private set; }

        public int StyleRules { get; private set; }

        public override void VisitDeclaration(CssDeclarationSyntax node) => Declarations++;

        public override void VisitStyleRule(CssStyleRuleSyntax node)
        {
            StyleRules++;
            base.VisitStyleRule(node);
        }
    }

    [Fact]
    public void Edge_cases_in_strings_and_escapes()
    {
        var s = P("a { content: \"x\\\r\ny\\0 z\u0000\uD800\"; b: c }");
        var r = Assert.IsType<CssStyleRuleSyntax>(Assert.Single(s.Rules));
        var tok = (CssToken)r.Declarations.First().Value[0];
        Assert.Equal("xy\uFFFDz\uFFFD\uFFFD", tok.Value);
        Assert.Equal(2, r.Declarations.Count());
        string round = CssSerializer.Serialize(s, CssSerializationStyle.Minimal);
        Assert.Equal(round, CssSerializer.Serialize(P(round), CssSerializationStyle.Minimal));
    }
}

public class CssConditionTests
{
    private static ImmutableArray<CssMediaQuery> M(string s) => CssConditions.ParseMediaQueryList(s, null);

    [Fact]
    public void Media_queries_parse_types_conditions_and_ranges()
    {
        var q = M("screen and (min-width: 100px), not print, only all, (400px <= width <= 700px), (width >= 600px), (color), (a: b) or (c: d), ");
        Assert.Equal(8, q.Length);
        Assert.Equal("screen", q[0].MediaType);
        Assert.Equal(CssConditionKind.Feature, q[0].Condition!.Kind);
        Assert.Equal(CssMediaQualifier.Not, q[1].Qualifier);
        Assert.Equal(CssMediaQualifier.Only, q[2].Qualifier);
        Assert.Equal(CssFeatureForm.Range, q[3].Condition!.Form);
        Assert.Equal("width", q[3].Condition!.Name);
        Assert.Equal(CssFeatureForm.Range, q[4].Condition!.Form);
        Assert.Equal(CssFeatureForm.Boolean, q[5].Condition!.Form);
        Assert.Equal(CssConditionKind.Or, q[6].Condition!.Kind);
        Assert.True(q[7].IsNotAll);
    }

    [Theory]
    [InlineData("screen and")]
    [InlineData("foo bar")]
    [InlineData("(a: b) and (c: d) or (e: f)")]
    [InlineData("screen or print")]
    [InlineData("not")]
        [InlineData("and (a: b)")]
    public void Invalid_media_queries_become_not_all(string text)
    {
        var bag = new DiagnosticBag();
        var q = CssConditions.ParseMediaQueryList(text, bag);
        Assert.Single(q);
        Assert.True(q[0].IsNotAll);
        Assert.Contains(bag.ToImmutable(), d => d.Id == "KWEB1342");
    }

    [Fact]
    public void Unparseable_parenthesized_content_is_general_enclosed_not_invalid()
    {
        var q = M("(width > 1px < 2px)");
        Assert.False(q[0].IsNotAll);
        Assert.Equal(CssConditionKind.GeneralEnclosed, q[0].Condition!.Kind);
    }

    [Fact]
    public void Empty_media_query_list_is_valid_and_matches_all() => Assert.Empty(M("  "));

    [Fact]
    public void Supports_conditions()
    {
        var c = CssConditions.ParseSupportsCondition("(display: grid) and (not (color: red)) and selector(a > b) and font-tech(color-COLRv1)", null);
        Assert.NotNull(c);
        Assert.Equal(CssConditionKind.And, c.Kind);
        Assert.Equal(CssConditionKind.Declaration, c.Children[0].Kind);
        Assert.Equal(CssConditionKind.Not, c.Children[1].Kind);
        Assert.Equal(CssConditionKind.Selector, c.Children[2].Kind);
        Assert.NotNull(c.Children[2].Selectors);
        Assert.Equal(CssConditionKind.GeneralEnclosed, c.Children[3].Kind);
        Assert.NotNull(CssConditions.ParseSupportsCondition("not (a: b)", null));
        Assert.Null(CssConditions.ParseSupportsCondition("a: b", null));
        Assert.Null(CssConditions.ParseSupportsCondition("(a: b) and (c: d) or (e: f)", null));
        Assert.Null(CssConditions.ParseSupportsCondition("", null));
    }

    [Fact]
    public void Container_queries()
    {
        var q = CssConditions.ParseContainerQuery("sidebar style(--x: 1) and (width > 1px)", null);
        Assert.NotNull(q);
        Assert.Equal("sidebar", q.Name);
        Assert.Equal(CssConditionKind.And, q.Condition!.Kind);
        Assert.Equal(CssConditionKind.Style, q.Condition.Children[0].Kind);
        var scroll = CssConditions.ParseContainerQuery("scroll-state(stuck: top)", null);
        Assert.Equal(CssConditionKind.ScrollState, scroll!.Condition!.Kind);
        Assert.Equal("card", CssConditions.ParseContainerQuery("card", null)!.Name);
        Assert.Null(CssConditions.ParseContainerQuery("", null));
        Assert.Null(CssConditions.ParseContainerQuery("(a: b) or", null));
    }

    [Fact]
    public void Keyframe_selectors_and_layer_names()
    {
        double[] ok = [.. CssConditions.ParseKeyframeSelectors(CssSyntaxParser.ParseComponentValueList("FROM, 12.5%, to"))];
        Assert.Equal([0, 12.5, 100], ok);
        Assert.True(CssConditions.ParseKeyframeSelectors(CssSyntaxParser.ParseComponentValueList("101%")).IsDefault);
        Assert.True(CssConditions.ParseKeyframeSelectors(CssSyntaxParser.ParseComponentValueList("from to")).IsDefault);
        Assert.True(CssConditions.ParseKeyframeSelectors(CssSyntaxParser.ParseComponentValueList("10")).IsDefault);
        var names = CssConditions.ParseLayerNames(CssSyntaxParser.ParseComponentValueList("a.b.c, d"));
        Assert.Equal(["a", "b", "c"], names[0]);
        Assert.True(CssConditions.ParseLayerNames(CssSyntaxParser.ParseComponentValueList("a. b")).IsDefault);
        Assert.True(CssConditions.ParseLayerNames(CssSyntaxParser.ParseComponentValueList("a,")).IsDefault);
        Assert.True(CssConditions.ParseLayerNames(CssSyntaxParser.ParseComponentValueList(".a")).IsDefault);
    }

    [Theory]
    [InlineData("U+0025-00FF", 0x25, 0xFF, true)]
    [InlineData("u+4??", 0x400, 0x4FF, true)]
    [InlineData("U+26", 0x26, 0x26, true)]
    [InlineData("U+??????", 0, 0xFFFFFF, false)]
    [InlineData("U+10FFFF", 0x10FFFF, 0x10FFFF, true)]
    [InlineData("U+110000", 0x110000, 0x110000, false)]
    [InlineData("U+FF-00", 0xFF, 0, false)]
    [InlineData("U+", 0, 0, false)]
    [InlineData("U+0-1 U+2", 0, 0, false)]
    public void Unicode_range(string text, int start, int end, bool valid)
    {
        bool ok = CssMicrosyntax.TryParseUnicodeRangeList(text, out var list);
        Assert.Equal(valid, ok);
        if (valid)
        {
            Assert.Equal(new CssUnicodeRange(start, end), list[0]);
        }
    }

    [Theory]
    [InlineData("2n+1", 2, 1)]
    [InlineData("-n+3", -1, 3)]
    [InlineData("n", 1, 0)]
    [InlineData("+n - 3", 1, -3)]
    [InlineData("2n- 1", 2, -1)]
    [InlineData("-N-2", -1, -2)]
    [InlineData("7", 0, 7)]
    public void An_plus_b_examples(string text, int a, int b)
    {
        Assert.True(CssMicrosyntax.TryParseAnPlusB(text, out var r));
        Assert.Equal(new CssAnPlusB(a, b), r);
    }

    [Theory]
    [InlineData("2n + 1", "2n+1")]
    [InlineData("even", "2n")]
    [InlineData("-1n+1", "-n+1")]
    [InlineData("0n+5", "5")]
    [InlineData("3n-4", "3n-4")]
    public void An_plus_b_serialization(string text, string expected)
    {
        Assert.True(CssMicrosyntax.TryParseAnPlusB(text, out var r));
        Assert.Equal(expected, r.ToString());
    }
}
