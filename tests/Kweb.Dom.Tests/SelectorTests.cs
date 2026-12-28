using Kweb.Dom.Selectors;
using Kweb.Syntax;
using Kweb.Syntax.Css;
using Kweb.Syntax.Html;

namespace Kweb.Dom.Tests;

public sealed class SelectorTests
{
    private const string Page = """
        <!DOCTYPE html><html lang=en><body>
        <div id=main class="box Big"><h1>t</h1><p id=p1>one</p><p id=p2 data-x="Ab cd"></p><span id=s1></span><p id=p3> </p><!--c--></div>
        <form><fieldset disabled><legend><input id=in-legend></legend><input id=in-set type=checkbox checked></fieldset>
        <input id=free required><textarea id=area readonly></textarea><select><optgroup disabled><option id=opt selected></option></optgroup></select></form>
        <a id=link href=#>l</a><a id=nolink></a><my-widget id=custom></my-widget>
        <div id=rtl dir=rtl><b id=inherit></b></div><div id=auto dir=auto><b>سلام</b></div>
        <details id=det open></details><section id=fa lang=fa-Arab-IR><i id=fai></i></section>
        <div id=editable contenteditable><u id=ed></u><u id=noted contenteditable=false></u></div>
        </body></html>
        """;

    private static Document Load(string html) => DomBuilder.FromSyntax(HtmlParser.Parse(SourceText.From(html)).Root).Document;

    private static string Ids(string selector) => string.Join(' ', Load(Page).QuerySelectorAll(selector).Select(e => e.Id.Length > 0 ? e.Id : e.LocalName));

    [Theory]
    [InlineData("#main > p", "p1 p2 p3")]
    [InlineData("DIV#main P:first-of-type", "p1")]
    [InlineData("#main p:last-of-type", "p3")]
    [InlineData("#main span:only-of-type", "s1")]
    [InlineData("#main p:only-of-type", "")]
    [InlineData("#main > :first-child", "h1")]
    [InlineData("#main > :last-child", "p3")]
    [InlineData("#det:only-child", "")]
    [InlineData(":root", "html")]
    [InlineData("#main > :empty", "p2 s1")]
    [InlineData("#main > :nth-child(2n+1)", "h1 p2 p3")]
    [InlineData("#main > :nth-last-child(-n+2)", "s1 p3")]
    [InlineData("#main > p:nth-of-type(2)", "p2")]
    [InlineData("#main > p:nth-last-of-type(1)", "p3")]
    [InlineData("#main > :nth-child(2 of p)", "p2")]
    [InlineData("#main > :is(h1, p:nth-bogus, span)", "h1 s1")]
    [InlineData("#main > :where(h1, ::bogus)", "h1")]
    [InlineData("#main > :not(p, h1)", "s1")]
    [InlineData("div:has(> h1)", "main")]
    [InlineData("div:has(> b)", "rtl auto")]
    [InlineData("p:has(+ span)", "p2")]
    [InlineData("p:has(~ span)", "p1 p2")]
    [InlineData("h1:has(~ span + p)", "h1")]
    [InlineData("div:has(p:not(:has(*)):empty)", "main")]
    [InlineData("body:has(div > b):has(input) > a", "link nolink")]
    [InlineData("#main:not(:has(em))", "main")]
    [InlineData("h1 ~ p + span", "s1")]
    [InlineData(".box.Big", "main")]
    [InlineData(".big", "")]
    [InlineData("[data-x]", "p2")]
    [InlineData("[DATA-X='Ab cd']", "p2")]
    [InlineData("[data-x='ab cd']", "")]
    [InlineData("[data-x='ab CD' i]", "p2")]
    [InlineData("[data-x~=cd]", "p2")]
    [InlineData("[type=CHECKBOX]", "in-set")]
    [InlineData("[type=CHECKBOX s]", "")]
    [InlineData("a:link", "link")]
    [InlineData("a:any-link, a:visited", "link")]
    [InlineData(":disabled", "fieldset in-set optgroup opt")]
    [InlineData("input:enabled", "in-legend free")]
    [InlineData(":checked", "in-set opt")]
    [InlineData(":required", "free")]
    [InlineData("input:optional", "in-legend in-set")]
    [InlineData("textarea:read-only", "area")]
    [InlineData("#free:read-write, #editable u:read-write", "free ed")]
    [InlineData(":defined#custom", "")]
    [InlineData("#custom:not(:defined)", "custom")]
    [InlineData("#link:defined", "link")]
    [InlineData(":open", "det")]
    [InlineData("#fa:lang(fa)", "fa")]
    [InlineData("#fai:lang('*-IR')", "fai")]
    [InlineData("#fai:lang(en, fa-IR)", "fai")]
    [InlineData("#fai:lang(en)", "")]
    [InlineData("#inherit:dir(rtl)", "inherit")]
    [InlineData("#inherit:dir(ltr)", "")]
    [InlineData("#auto:dir(rtl)", "auto")]
    [InlineData(":scope > body > a", "link nolink")]
    [InlineData("p::before", "")]
    [InlineData(":hover, :active, :focus, :fullscreen", "")]
    public void QuerySelectorAll_matches(string selector, string expected) => Assert.Equal(expected, Ids(selector));

    [Fact]
    public void Invalid_selector_throws_syntax_error() =>
        Assert.Equal("SyntaxError", Assert.Throws<DomException>(() => Load(Page).QuerySelector("p:nope")).Name);

    [Fact]
    public void Scope_and_closest_are_relative_to_the_element()
    {
        Document d = Load(Page);
        Element main = d.GetElementById("main")!;
        Assert.Equal(3, main.QuerySelectorAll(":scope > p").Count);
        Assert.Equal(3, main.QuerySelectorAll("body p").Count);
        Assert.Same(main, d.GetElementById("p1")!.Closest("div"));
        Assert.Same(main, main.Closest(":scope"));
        Assert.Null(main.Closest("table"));
        Assert.True(main.Matches("body > .box"));
    }

    [Fact]
    public void State_flags_and_focus_are_visible_to_the_matcher()
    {
        Document d = Load(Page);
        Element p = d.GetElementById("p1")!;
        p.SetState(ElementState.Hover | ElementState.Focus | ElementState.FocusVisible, true);
        Assert.True(p.Matches(":hover:focus:focus-visible:focus-within"));
        Assert.True(d.Body!.Matches(":focus-within:not(:focus)"));
        d.GetElementById("p2")!.SetState(ElementState.Focus, true);
        Assert.False(p.Matches(":focus"));
        d.GetElementById("p2")!.Remove();
        Assert.Null(d.FocusedElement);
        Assert.False(d.Body!.Matches(":focus-within"));
        Element box = d.GetElementById("in-set")!;
        box.SetChecked(false);
        Assert.False(box.Matches(":checked"));
    }

    [Fact]
    public void Quirks_mode_matches_ids_and_classes_case_insensitively()
    {
        Document d = Load("<div id=Ab class=Cd></div>");
        Assert.NotNull(d.QuerySelector("#ab.cd"));
        Assert.Null(Load("<!DOCTYPE html><div id=Ab></div>").QuerySelector("#ab"));
    }

    [Fact]
    public void Foreign_names_are_case_sensitive()
    {
        Document d = Load("<svg viewBox='0 0 1 1'><foreignObject></foreignObject></svg>");
        Assert.NotNull(d.QuerySelector("svg[viewBox] > foreignObject"));
        Assert.Null(d.QuerySelector("svg[viewbox]"));
        Assert.Null(d.QuerySelector("foreignobject"));
    }

    [Fact]
    public void Rule_index_resolves_nesting_specificity_and_pseudo_elements()
    {
        Document d = Load("<div class=a><p class=b></p></div>");
        CssSelectorList parent = CssSelectors.Parse(".a")!;
        var index = new RuleIndex<string>();
        index.Add(CssSelectors.Parse("> .b", context: CssSelectorContext.Nested)!, "child", parent);
        index.Add(CssSelectors.Parse(".b", context: CssSelectorContext.Nested)!, "implicit", parent);
        index.Add(CssSelectors.Parse("& .b", context: CssSelectorContext.Nested)!, "explicit", parent);
        index.Add(CssSelectors.Parse("p::after")!, "after");
        var matches = new List<RuleMatch<string>>();
        index.Match(d.QuerySelector("p")!, matches);
        Assert.Equal(["child", "implicit", "explicit", "after"], matches.Select(m => m.Data));
        Assert.Equal(new CssSpecificity(0, 2, 0), matches[1].Specificity);
        Assert.Equal("after", matches[3].PseudoElement);
        matches.Clear();
        index.Match(d.QuerySelector("div")!, matches);
        Assert.Empty(matches);
    }
}
