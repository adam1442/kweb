using Kweb.Dom;
using Xunit;
using static Kweb.Style.Tests.Util;

namespace Kweb.Style.Tests;

public class UaAndPseudoTests
{
    private static (Document Doc, StyleEngine Engine) Ua(string body, string css = "", StyleEngineOptions? options = null) => Load(body, css, options ?? new StyleEngineOptions());

    [Fact]
    public void The_user_agent_sheet_produces_no_diagnostics()
    {
        (_, StyleEngine e) = Ua("<p>x</p>");
        e.Recalc();
        Assert.Empty(e.Diagnostics);
    }

    [Theory]
    [InlineData("body", "margin-top", "8px")]
    [InlineData("h1", "font-size", "32px")]
    [InlineData("h1", "margin-top", "21.44px")]
    [InlineData("h2", "font-size", "24px")]
    [InlineData("h6", "font-size", "10.72px")]
    [InlineData("p", "margin-bottom", "16px")]
    [InlineData("ul", "padding-left", "40px")]
    [InlineData("ul", "list-style-type", "disc")]
    [InlineData("ol", "list-style-type", "decimal")]
    [InlineData("li", "display", "list-item")]
    [InlineData("div", "display", "block")]
    [InlineData("span", "display", "inline")]
    [InlineData("strong", "font-weight", "700")]
    [InlineData("em", "font-style", "italic")]
    [InlineData("a", "color", "rgb(0, 0, 238)")]
    [InlineData("table", "display", "table")]
    [InlineData("blockquote", "margin-left", "40px")]
    [InlineData("pre", "white-space", "pre")]
    [InlineData("button", "display", "inline-block")]
    [InlineData("script", "display", "none")]
    [InlineData("hr", "border-top-style", "inset")]
    [InlineData("mark", "background-color", "rgb(255, 255, 0)")]
    public void Defaults_of_elements(string tag, string property, string expected)
    {
        (Document d, StyleEngine e) = Ua($"<{tag} id=t href=\"#x\">x</{tag}>");
        Assert.Equal(expected, e.GetResolvedValue(d.GetElementById("t")!, property));
    }

    [Fact]
    public void Table_cells_have_padding_and_table_display()
    {
        (Document d, StyleEngine e) = Ua("<table><tr><td id=t>x</td><th id=h>y</th></tr></table>");
        Assert.Equal("1px", e.GetResolvedValue(d.GetElementById("t")!, "padding-top"));
        Assert.Equal("table-cell", e.GetResolvedValue(d.GetElementById("t")!, "display"));
        Assert.Equal("center", e.GetResolvedValue(d.GetElementById("h")!, "text-align"));
        Assert.Equal("700", e.GetResolvedValue(d.GetElementById("h")!, "font-weight"));
    }

    [Fact]
    public void Nested_lists_change_the_marker_and_head_content_is_hidden()
    {
        (Document d, StyleEngine e) = Ua("<ul><li><ul id=a><li><ul id=b><li></li></ul></li></ul></li></ul>");
        Assert.Equal("circle", e.GetResolvedValue(d.GetElementById("a")!, "list-style-type"));
        Assert.Equal("square", e.GetResolvedValue(d.GetElementById("b")!, "list-style-type"));
        Assert.Equal("none", e.GetResolvedValue(d.QuerySelector("head")!, "display"));
    }

    [Fact]
    public void Author_rules_beat_the_user_agent_sheet() =>
        Assert.Equal("0px", Ua("<p id=t></p>", "p { margin: 0 }") is var (d, e) ? e.GetResolvedValue(d.GetElementById("t")!, "margin-top") : string.Empty);

    [Fact]
    public void Hover_changes_recalculate_only_the_affected_elements_and_agree_with_a_fresh_engine()
    {
        string body = "<div id=a>a</div>" + string.Concat(Enumerable.Range(0, 60).Select(i => $"<p>{i}</p>"));
        (Document d, StyleEngine e) = Ua(body, "#a:hover { color: red } #a:hover + p { color: blue }");
        e.Recalc();
        Element a = d.GetElementById("a")!;
        a.SetState(ElementState.Hover, true);
        e.Recalc();
        Assert.True(e.LastRecalcCount < 5, $"recalculated {e.LastRecalcCount}");
        Assert.Equal("rgb(255, 0, 0)", e.GetResolvedValue(a, "color"));
        Assert.Equal("rgb(0, 0, 255)", e.GetResolvedValue(d.QuerySelector("#a + p")!, "color"));

        var fresh = new StyleEngine(d, new StyleEngineOptions());
        fresh.Add("#a:hover { color: red } #a:hover + p { color: blue }");
        foreach (Element el in d.DescendantElements())
        {
            Assert.Equal(fresh.GetResolvedValue(el, "color"), e.GetResolvedValue(el, "color"));
        }

        a.SetState(ElementState.Hover, false);
        Assert.Equal("rgb(0, 0, 0)", e.GetResolvedValue(a, "color"));
    }

    [Fact]
    public void Focus_within_and_checked_states_drive_styles()
    {
        (Document d, StyleEngine e) = Ua("<div id=w><input id=i type=checkbox></div><span id=s></span>", "#w:focus-within { color: green } #i:checked + * { color: blue }");
        Element w = d.GetElementById("w")!;
        Element i = d.GetElementById("i")!;
        Assert.Equal("rgb(0, 0, 0)", e.GetResolvedValue(w, "color"));
        i.SetState(ElementState.Focus, true);
        Assert.Equal("rgb(0, 128, 0)", e.GetResolvedValue(w, "color"));
        i.SetChecked(true);
        Assert.Equal("rgb(0, 128, 0)", e.GetResolvedValue(w, "color"));
    }

    [Fact]
    public void Pseudo_element_styles_are_resolved_and_inherit_from_the_element()
    {
        (Document d, StyleEngine e) = Ua("<p id=t>x</p>", "p { color: green } p::before { content: 'a'; font-weight: bold } p::after { content: none }");
        Element t = d.GetElementById("t")!;
        ComputedStyle before = e.GetPseudoStyle(t, PseudoElementKind.Before)!;
        Assert.Equal("rgb(0, 128, 0)", before.GetPropertyValue("color"));
        Assert.Equal("700", before.GetPropertyValue("font-weight"));
        Assert.NotNull(e.GetGeneratedBox(t, PseudoElementKind.Before));
        Assert.Null(e.GetGeneratedBox(t, PseudoElementKind.After));
        Assert.Null(e.GetPseudoStyle(t, PseudoElementKind.Selection));
        Assert.Equal("a", Assert.IsType<GeneratedText>(Assert.Single(e.GetGeneratedBox(t, PseudoElementKind.Before)!.Parts)).Text);
    }

    [Fact]
    public void Single_colon_legacy_pseudo_elements_and_selection_are_styled()
    {
        (Document d, StyleEngine e) = Ua("<p id=t>x</p>", "p:before { content: 'L' } p::selection { color: red } p::placeholder { color: blue }");
        Element t = d.GetElementById("t")!;
        Assert.NotNull(e.GetGeneratedBox(t, PseudoElementKind.Before));
        Assert.Equal("rgb(255, 0, 0)", e.GetPseudoStyle(t, PseudoElementKind.Selection)!.GetPropertyValue("color"));
        Assert.Equal("rgb(0, 0, 255)", e.GetPseudoStyle(t, PseudoElementKind.Placeholder)!.GetPropertyValue("color"));
    }

    private static string Text(StyleEngine e, Element el, PseudoElementKind kind) =>
        string.Concat(e.GetGeneratedBox(el, kind)!.Parts.OfType<GeneratedText>().Select(p => p.Text));

    [Fact]
    public void Content_resolves_attr_strings_and_alt_text()
    {
        (Document d, StyleEngine e) = Ua("<p id=t data-x='X'>x</p>", "p::before { content: 'a' attr(data-x) 'b' / 'alt text' }");
        GeneratedBox box = e.GetGeneratedBox(d.GetElementById("t")!, PseudoElementKind.Before) ?? throw new InvalidOperationException(string.Join("|", e.Diagnostics.Select(x => x.Message)) + " content=" + e.GetPseudoStyle(d.GetElementById("t")!, PseudoElementKind.Before)?.GetPropertyValue("content"));
        Assert.Equal("aXb", string.Concat(box.Parts.OfType<GeneratedText>().Select(p => p.Text)));
        Assert.Equal("alt text", box.AltText);
    }

    [Fact]
    public void Counters_number_sections_as_in_css_lists_3()
    {
        (Document d, StyleEngine e) = Ua("<h1 id=a></h1><h2 id=b></h2><h2 id=c></h2><h1 id=d></h1><h2 id=f></h2>",
            "body { counter-reset: section } h1 { counter-reset: subsection } h1::before { counter-increment: section; content: 'Section ' counter(section) '. ' }" +
            "h2::before { counter-increment: subsection; content: counter(section) '.' counter(subsection) ' ' }");
        string[] expected = ["Section 1. ", "1.1 ", "1.2 ", "Section 2. ", "2.1 "];
        string[] ids = ["a", "b", "c", "d", "f"];
        for (int i = 0; i < ids.Length; i++)
        {
            Assert.Equal(expected[i], Text(e, d.GetElementById(ids[i])!, PseudoElementKind.Before));
        }
    }

    [Fact]
    public void Nested_counters_use_counters_function()
    {
        (Document d, StyleEngine e) = Ua("<ol><li id=a>x<ol><li id=b>y</li><li id=c>z</li></ol></li><li id=f>w</li></ol>",
            "ol { counter-reset: item } li { display: block; counter-increment: item } li::before { content: counters(item, '.') ' ' }");
        Assert.Equal("1 ", Text(e, d.GetElementById("a")!, PseudoElementKind.Before));
        Assert.Equal("1.1 ", Text(e, d.GetElementById("b")!, PseudoElementKind.Before));
        Assert.Equal("1.2 ", Text(e, d.GetElementById("c")!, PseudoElementKind.Before));
        Assert.Equal("2 ", Text(e, d.GetElementById("f")!, PseudoElementKind.Before));
    }

    [Fact]
    public void Counter_set_and_style_argument_and_display_none()
    {
        (Document d, StyleEngine e) = Ua("<div id=a></div><div style='display:none'><div id=hidden></div></div><div id=b></div><div id=c></div>",
            "div { counter-increment: n } #c { counter-set: n 9 } div::before { content: counter(n, upper-roman) }");
        Assert.Equal("I", Text(e, d.GetElementById("a")!, PseudoElementKind.Before));
        Assert.Equal("II", Text(e, d.GetElementById("b")!, PseudoElementKind.Before));
        Assert.Equal("IX", Text(e, d.GetElementById("c")!, PseudoElementKind.Before));
        Assert.Null(e.GetGeneratedBox(d.GetElementById("hidden")!, PseudoElementKind.Before));
    }

    private static string Marker(StyleEngine e, Element li) => string.Concat(e.GetGeneratedBox(li, PseudoElementKind.Marker)!.Parts.OfType<GeneratedText>().Select(p => p.Text));

    [Fact]
    public void Ordered_list_markers_follow_start_reversed_and_value()
    {
        (Document d, StyleEngine e) = Ua("<ol id=o><li>a<li>b<li value=10>c<li>d</ol><ol start=5><li>a<li>b</ol><ol reversed><li>a<li>b<li>c</ol><ol reversed start=5><li>a<li>b</ol>");
        string[] markers = [.. d.QuerySelectorAll("li").Select(l => Marker(e, l))];
        Assert.Equal(["1. ", "2. ", "10. ", "11. ", "5. ", "6. ", "3. ", "2. ", "1. ", "5. ", "4. "], markers);
    }

    [Fact]
    public void Bullets_and_nested_ordered_lists()
    {
        (Document d, StyleEngine e) = Ua("<ul><li id=a>a<ul><li id=b>b<ol><li id=c>c</ol></ul></ul>");
        Assert.Equal("\u2022 ", Marker(e, d.GetElementById("a")!));
        Assert.Equal("\u25E6 ", Marker(e, d.GetElementById("b")!));
        Assert.Equal("1. ", Marker(e, d.GetElementById("c")!));
        Assert.Null(Ua("<ul style='list-style-type: none'><li id=a>a</ul>") is var (d2, e2) ? e2.GetGeneratedBox(d2.GetElementById("a")!, PseudoElementKind.Marker) : null);
    }

    [Fact]
    public void Quotes_nest()
    {
        (Document d, StyleEngine e) = Ua("<q id=o>a<q id=i>b</q></q>");
        Assert.Equal("\u201C", Text(e, d.GetElementById("o")!, PseudoElementKind.Before));
        Assert.Equal("\u2018", Text(e, d.GetElementById("i")!, PseudoElementKind.Before));
        Assert.Equal("\u2019", Text(e, d.GetElementById("i")!, PseudoElementKind.After));
        Assert.Equal("\u201D", Text(e, d.GetElementById("o")!, PseudoElementKind.After));
    }

    [Fact]
    public void Generated_content_follows_dom_changes()
    {
        (Document d, StyleEngine e) = Ua("<ol id=o><li id=a>a</ol>");
        Assert.Equal("1. ", Marker(e, d.GetElementById("a")!));
        d.GetElementById("o")!.SetAttribute("start", "7");
        Assert.Equal("7. ", Marker(e, d.GetElementById("a")!));
    }

    [Fact]
    public void Counter_rules_register_and_apply()
    {
        (Document d, StyleEngine e) = Ua("<ol><li id=a>a<li id=b>b</ol>", "@counter-style paren { system: extends decimal; suffix: ') ' } li { list-style-type: paren }");
        Assert.Equal("1) ", Marker(e, d.GetElementById("a")!));
        Assert.Equal("2) ", Marker(e, d.GetElementById("b")!));
    }

    [Fact]
    public void Font_face_keyframes_and_property_rules_are_registered()
    {
        (_, StyleEngine e) = Ua("<p></p>", "@font-face { font-family: X; src: url(x.woff2) } @keyframes k { from { opacity: 0 } to { opacity: 1 } } @property --a { syntax: '<number>'; inherits: false; initial-value: 0 }");
        e.Recalc();
        Assert.Single(e.Registered.FontFaces);
        Assert.True(e.Registered.Keyframes.ContainsKey("k"));
        Assert.Empty(e.Diagnostics);
    }

    private sealed class Loader : IStyleResourceLoader
    {
        public string? LoadStyleSheet(string url, string? baseUrl) => url == "a.kcss" ? "#t { color: green }" : null;
    }

    [Fact]
    public void Imports_load_through_the_resource_loader_with_conditions_and_layers()
    {
        var o = new StyleEngineOptions { UserAgentStyleSheet = false, Loader = new Loader(), Media = new Kweb.Style.Media.MediaEnvironment() };
        (Document d, StyleEngine e) = Load("<p id=t></p>", "@import 'a.kcss' layer(base) (min-width: 100px); @import 'a.kcss' print; @import 'missing.css'; #t { color: blue }", o);
        Assert.Equal("rgb(0, 0, 255)", e.GetResolvedValue(d.GetElementById("t")!, "color"));
        Assert.Contains(e.Diagnostics, x => x.Code == "KWEB2107");

        (Document d2, StyleEngine e2) = Load("<p id=t></p>", "@import 'a.kcss' layer(base); #t { color: blue }", o);
        Assert.Equal("rgb(0, 0, 255)", e2.GetResolvedValue(d2.GetElementById("t")!, "color"));
        (Document d3, StyleEngine e3) = Load("<p id=t></p>", "@import 'a.kcss'; #t { color: blue }", o);
        Assert.Equal("rgb(0, 0, 255)", e3.GetResolvedValue(d3.GetElementById("t")!, "color"));
        (Document d4, StyleEngine e4) = Load("<p id=t></p>", "@import 'a.kcss' print;", o);
        Assert.Equal("rgb(0, 0, 0)", e4.GetResolvedValue(d4.GetElementById("t")!, "color"));
        (Document d5, StyleEngine e5) = Load("<p id=t></p>", "@import 'a.kcss';", o);
        Assert.Equal("rgb(0, 128, 0)", e5.GetResolvedValue(d5.GetElementById("t")!, "color"));
    }

    private sealed class Containers(bool? answer) : IContainerQueryEvaluator
    {
        public bool? Evaluate(Element subject, Kweb.Syntax.Css.CssContainerQuery query) => answer;
    }

    [Theory]
    [InlineData(true, "rgb(0, 128, 0)")]
    [InlineData(false, "rgb(0, 0, 0)")]
    [InlineData(null, "rgb(0, 0, 0)")]
    public void Container_rules_depend_on_the_layout_answer(bool? answer, string expected)
    {
        (Document d, StyleEngine e) = Load("<div id=c><p id=t></p></div>", "#c { container-type: inline-size } @container (min-width: 10px) { #t { color: green } }",
            new StyleEngineOptions { UserAgentStyleSheet = false, ContainerQueries = new Containers(answer) });
        Assert.Equal(expected, e.GetResolvedValue(d.GetElementById("t")!, "color"));
    }

    [Theory]
    [InlineData("selector(a:hover)", true)]
    [InlineData("selector(a::before)", true)]
    [InlineData("selector(:is(a, b) > c)", true)]
    [InlineData("selector(:fullscreen)", false)]
    [InlineData("selector(:modal)", false)]
    [InlineData("selector(:is(a, :popover-open))", false)]
    [InlineData("selector(::-webkit-scrollbar)", false)]
    [InlineData("selector(:not-a-pseudo)", false)]
    [InlineData("not selector(:fullscreen)", true)]
    [InlineData("font-tech(color-COLRv1)", false)]
    [InlineData("(display: flex) and (color: red)", true)]
    [InlineData("(display: bogus)", false)]
    [InlineData("(no-such-property: 1)", false)]
    public void Supports_reflects_the_kweb_registry(string condition, bool expected)
    {
        (Document d, StyleEngine e) = Load("<p id=t></p>", $"@supports {condition} {{ #t {{ --r: yes }} }}");
        Assert.Equal(expected ? "yes" : string.Empty, e.GetResolvedValue(d.GetElementById("t")!, "--r"));
    }

    [Fact]
    public void Supports_is_false_for_every_property_the_registry_does_not_support_and_true_for_supported_ones()
    {
        PropertyDefinition[] all = [.. PropertyRegistry.All.Where(p => !p.Name.StartsWith("--", StringComparison.Ordinal))];
        string css = string.Concat(all.Select((p, i) => $"@supports ({p.Name}: initial) {{ #t {{ --p{i}: y }} }}"));
        (Document d, StyleEngine e) = Load("<p id=t></p>", css);
        Element t = d.GetElementById("t")!;
        var mismatches = new List<string>();
        for (int i = 0; i < all.Length; i++)
        {
            bool applied = e.GetResolvedValue(t, $"--p{i}") == "y";
            // Vendor-prefixed aliases resolve to their supported property; `all` is implemented by the cascade itself.
            bool expected = all[i].Name == "all" || PropertyRegistry.Find(all[i].Name)?.Supported == true;
            if (applied != expected)
            {
                mismatches.Add(all[i].Name + " supported=" + all[i].Supported);
            }
        }

        Assert.True(mismatches.Count == 0, string.Join(", ", mismatches));
        Assert.Contains(all, p => !p.Supported && PropertyRegistry.Find(p.Name)?.Supported != true);
        Assert.Contains(all, p => p.Supported);
    }

    [Fact]
    public void Every_unsupported_matrix_property_is_unsupported_in_supports()
    {
        // features.json lists every property; those absent from the registry's supported set must answer false.
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "docs", "support-matrix", "features.json")));
        string[] names = [.. json.RootElement.GetProperty("features").EnumerateArray().Where(f => f.GetProperty("kind").GetString() == "css-property").Select(f => f.GetProperty("name").GetString()!)];
        Assert.True(names.Length > 700);
        string css = string.Concat(names.Select((n, i) => $"@supports ({n}: initial) {{ #t {{ --f{i}: y }} }}"));
        (Document d, StyleEngine e) = Load("<p id=t></p>", css);
        Element t = d.GetElementById("t")!;
        for (int i = 0; i < names.Length; i++)
        {
            PropertyDefinition? p = PropertyRegistry.Find(names[i]);
            bool expected = names[i] == "all" || p is { Supported: true };
            Assert.True(expected == (e.GetResolvedValue(t, $"--f{i}") == "y"), names[i] + " expected " + expected);
        }
    }

    [Fact]
    public void Default_matches_checked_attribute_selected_option_and_first_submit_button()
    {
        (Document d, StyleEngine e) = Ua("<form><input id=a type=checkbox checked><input id=b type=checkbox><select><option id=o1>x<option id=o2 selected>y</select>" +
            "<button id=s1>go</button><button id=s2 type=submit>go</button><button id=r type=reset>r</button></form>", ":default { --d: 1 }");
        string[] expectedDefault = ["a", "o2", "s1"];
        foreach (string id in new[] { "a", "b", "o1", "o2", "s1", "s2", "r" })
        {
            Assert.Equal(expectedDefault.Contains(id), e.GetResolvedValue(d.GetElementById(id)!, "--d") == "1");
        }
    }
}
