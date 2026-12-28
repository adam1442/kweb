using Kweb.Dom;
using Kweb.Style.Media;
using Kweb.Syntax.Css;
using Xunit;
using static Kweb.Style.Tests.Util;

namespace Kweb.Style.Tests;

public class StateAndContainerTests
{
    private static Document Parse(string html) => DomBuilder.FromSyntax(Kweb.Syntax.Html.HtmlParser.Parse(Kweb.Syntax.SourceText.From(html)).Root).Document;

    private sealed class Sizes : IContainerQueryEvaluator
    {
        public Dictionary<string, double> Widths { get; } = new(StringComparer.Ordinal) { ["a"] = 200, ["b"] = 400 };

        public bool? Evaluate(Element subject, CssContainerQuery query) => null;

        public (double? Width, double? Height) GetContainerSize(Element subject) =>
            subject.ParentElement?.Id is { } id && Widths.TryGetValue(id, out double w) ? (w, null) : (null, null);
    }

    [Fact]
    public void Container_units_use_the_container_of_each_element()
    {
        Document d = Parse("<style>p{width:50cqw}</style><div id=a><p id=x></p></div><div id=b><p id=y></p></div><p id=z></p>");
        var sizes = new Sizes();
        var engine = new StyleEngine(d, new StyleEngineOptions { ContainerQueries = sizes, Media = new MediaEnvironment { Width = 600, Height = 300 } });
        string Width(string id) => engine.GetResolvedValue(d.QuerySelector("#" + id)!, "width");
        Assert.Equal("100px", Width("x"));
        Assert.Equal("200px", Width("y"));
        Assert.Equal("300px", Width("z"));

        sizes.Widths["a"] = 80;
        engine.InvalidateContainerQueries(d.QuerySelector("#a")!);
        Assert.Equal("40px", Width("x"));
        Assert.Equal("200px", Width("y"));
    }

    [Theory]
    [InlineData("font-tech(color-COLRv1)")]
    [InlineData("font-format(woff2)")]
    public void Supports_answers_false_for_font_features_that_no_prompt_has_implemented(string condition)
    {
        Document d = Parse("<style>@supports " + condition + " { p { color: red } } @supports not " + condition + " { p { color: green } }</style><p></p>");
        Assert.Equal("rgb(0, 128, 0)", new StyleEngine(d).GetResolvedValue(d.QuerySelector("p")!, "color"));
    }

    // The state of one radio button decides :indeterminate on the other buttons of its group.
    [Fact]
    public void Checking_one_radio_updates_indeterminate_on_the_rest_of_the_group()
    {
        Document d = Parse("<style>input:indeterminate + p { color: red }</style><form><div><input type=radio name=g><p></p></div><div><span><input type=radio name=g id=second></span></div></form>");
        var engine = new StyleEngine(d);
        Element p = d.QuerySelector("p")!;
        Element second = d.QuerySelector("#second")!;
        Assert.Equal("rgb(255, 0, 0)", engine.GetResolvedValue(p, "color"));
        second.SetChecked(true);
        Assert.Equal("rgb(0, 0, 0)", engine.GetResolvedValue(p, "color"));
        second.SetChecked(false);
        Assert.Equal("rgb(255, 0, 0)", engine.GetResolvedValue(p, "color"));
        second.SetAttribute("checked", "");
        second.SetChecked(true);
        Assert.Equal("rgb(0, 0, 0)", engine.GetResolvedValue(p, "color"));
        second.SetAttribute("name", "other");
        Assert.Equal("rgb(255, 0, 0)", engine.GetResolvedValue(p, "color"));
    }

    private const string OracleSheet = """
        body { counter-reset: c }
        p { counter-increment: c }
        p::before { content: counter(c) }
        p:hover { color: red } p:hover::before { content: "h" counter(c); color: blue }
        div:hover p { letter-spacing: 1px } div:focus-within { color: green } p:focus + p { word-spacing: 2px }
        :active ~ p { font-weight: bold } p:target { counter-increment: c 10 } div:has(> p:checked, > input:checked) p { font-style: italic }
        input:checked + p::after { content: "on" } input:indeterminate + p { text-indent: 3px }
        p:invalid { display: none } li:hover::marker { color: red }
        """;

    private const string OracleBody =
        "<div><p></p><input type=checkbox><p></p><p></p></div><div><input type=radio name=r><p></p><input type=radio name=r><p></p></div><ul><li>a<li>b</ul>";

    // The oracle: after any sequence of state changes, the incremental engine agrees with a fresh engine on the same document.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Random_state_changes_agree_with_a_fresh_engine(int seed)
    {
        Document d = Parse("<style>" + OracleSheet + "</style>" + OracleBody);
        var incremental = new StyleEngine(d);
        List<Element> elements = [.. d.QuerySelectorAll("body *")];
        ElementState[] states = [ElementState.Hover, ElementState.Active, ElementState.Focus, ElementState.Target, ElementState.Invalid, ElementState.Indeterminate];
#pragma warning disable CA5394 // A seeded generator makes the failing sequence reproducible.
        var random = new Random(seed);
        for (int step = 0; step < 150; step++)
        {
            Element e = elements[random.Next(elements.Count)];
            ElementState state = states[random.Next(states.Length)];
            if (random.Next(5) == 0 && e.LocalName == "input")
            {
                e.SetChecked(random.Next(2) == 0);
            }
            else
            {
                e.SetState(state, random.Next(2) == 0);
            }
#pragma warning restore CA5394

            var fresh = new StyleEngine(d);
            foreach (Element x in elements)
            {
                Assert.Equal(Describe(fresh, x), Describe(incremental, x));
            }
        }
    }

    private static string Describe(StyleEngine engine, Element element)
    {
        string[] names = ["color", "display", "letter-spacing", "word-spacing", "font-weight", "font-style", "text-indent"];
        string values = string.Join('|', names.Select(n => engine.GetResolvedValue(element, n)));
        foreach (PseudoElementKind kind in (PseudoElementKind[])[PseudoElementKind.Before, PseudoElementKind.After, PseudoElementKind.Marker])
        {
            GeneratedBox? box = engine.GetGeneratedBox(element, kind);
            values += $"|{kind}:{string.Concat(box?.Parts.OfType<GeneratedText>().Select(p => p.Text) ?? [])}:{box?.Style.GetPropertyValue("color")}";
        }

        return values;
    }
}
