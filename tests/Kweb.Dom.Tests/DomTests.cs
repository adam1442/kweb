using Kweb.Syntax;
using Kweb.Syntax.Html;

namespace Kweb.Dom.Tests;

public sealed class DomTests
{
    private static Document Load(string html) => DomBuilder.FromSyntax(HtmlParser.Parse(SourceText.From(html)).Root).Document;

    private static Element Div()
    {
        var d = new Document();
        return d.AppendChild(d.CreateElement("DIV"));
    }

    [Fact]
    public void Mutation_methods_keep_order()
    {
        Element div = Div();
        div.Append("b", "d");
        div.Prepend("a");
        Node d = div.LastChild!;
        d.Before("c");
        d.After("e", "f");
        d.ReplaceWith("D", div.FirstChild!);
        Assert.Equal("bcDaef", div.TextContent);
        div.ReplaceChildren("z");
        Assert.Equal("z", div.InnerHtml);
    }

    [Fact]
    public void Invalid_insertions_throw()
    {
        var d = new Document();
        Element root = d.AppendChild(d.CreateElement("html"));
        Element child = root.AppendChild(d.CreateElement("p"));
        Assert.Equal("HierarchyRequestError", Assert.Throws<DomException>(() => child.AppendChild(root)).Name);
        Assert.Equal("HierarchyRequestError", Assert.Throws<DomException>(() => d.AppendChild(d.CreateElement("x"))).Name);
        Assert.Equal("HierarchyRequestError", Assert.Throws<DomException>(() => d.AppendChild(d.CreateTextNode("t"))).Name);
        Assert.Equal("HierarchyRequestError", Assert.Throws<DomException>(() => d.AppendChild(d.CreateDocumentType("html"))).Name);
        Assert.Equal("HierarchyRequestError", Assert.Throws<DomException>(() => root.AppendChild(d.CreateDocumentType("html"))).Name);
        Assert.Equal("NotFoundError", Assert.Throws<DomException>(() => child.RemoveChild(root)).Name);
        Assert.Equal("InvalidCharacterError", Assert.Throws<DomException>(() => d.CreateElement("a b")).Name);
        d.InsertBefore(d.CreateDocumentType("html"), root);
        d.ReplaceChild(d.CreateElement("html"), root);
        Assert.Equal(2, d.ChildNodeCount);
    }

    [Fact]
    public void Attributes_follow_html_case_rules()
    {
        Element e = Div();
        e.SetAttribute("Data-FooBar", "V");
        Assert.Equal("V", e.GetAttribute("DATA-foobar"));
        Assert.Equal("data-foobar", e.Attributes[0].Name);
        Assert.Equal("DIV", e.TagName);
        Element svg = e.NodeDocument.CreateElementNS(HtmlNamespace.Svg, "svg");
        svg.SetAttribute("viewBox", "0");
        Assert.Null(svg.GetAttribute("viewbox"));
        Assert.True(e.ToggleAttribute("hidden"));
        Assert.False(e.ToggleAttribute("hidden"));
    }

    [Fact]
    public void Class_list_dataset_and_style()
    {
        Element e = Div();
        e.ClassName = " a  b a ";
        Assert.Equal(["a", "b"], e.ClassList);
        e.ClassList.Add("c");
        Assert.True(e.ClassList.Replace("a", "z"));
        Assert.False(e.ClassList.Toggle("b"));
        Assert.Equal("z c", e.ClassName);
        Assert.Equal("InvalidCharacterError", Assert.Throws<DomException>(() => e.ClassList.Add("x y")).Name);
        e.Dataset["fooBar"] = "1";
        Assert.Equal("1", e.GetAttribute("data-foo-bar"));
        Assert.Equal(["fooBar"], e.Dataset.Keys);
        Assert.Equal("SyntaxError", Assert.Throws<DomException>(() => e.Dataset["a-b"] = "1").Name);
        e.Dataset["fooBar"] = null;
        Assert.Null(e.Dataset["fooBar"]);
        e.Style.CssText = "color: red";
        Assert.Equal("color: red", e.GetAttribute("style"));
    }

    [Fact]
    public void Tab_index_language_and_direction()
    {
        Document d = Load("<input id=i><div id=a tabindex=' 3x'></div><div id=b></div><p lang=fa xml:lang=en><bdi id=c>שלום</bdi></p>");
        Assert.Equal(0, d.GetElementById("i")!.TabIndex);
        Assert.Equal(3, d.GetElementById("a")!.TabIndex);
        Assert.Equal(-1, d.GetElementById("b")!.TabIndex);
        Assert.Equal("fa", d.GetElementById("c")!.Language);
        Assert.Equal(TextDirectionality.Rtl, d.GetElementById("c")!.Directionality);
    }

    [Fact]
    public void Clone_contains_and_tree_order()
    {
        Document d = Load("<div id=a><p>x</p><template><i></i></template></div><div id=b></div>");
        Element a = d.GetElementById("a")!;
        Element b = d.GetElementById("b")!;
        var copy = (Element)a.CloneNode(deep: true);
        Assert.Equal(a.OuterHtml, copy.OuterHtml);
        Assert.False(copy.IsConnected);
        Assert.Empty(((Element)a.CloneNode()).ChildNodes);
        Assert.True(d.Contains(a.FirstChild));
        Assert.False(a.Contains(b));
        Assert.Equal(DocumentPositions.Following, a.CompareDocumentPosition(b));
        Assert.Equal(DocumentPositions.Preceding, b.CompareDocumentPosition(a));
        Assert.Equal(DocumentPositions.Contains | DocumentPositions.Preceding, a.FirstChild!.CompareDocumentPosition(a));
        Assert.True((a.CompareDocumentPosition(copy) & DocumentPositions.Disconnected) != 0);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void Id_index_stays_consistent_under_random_operations(int seed)
    {
        var random = new RandomDom(seed);
        Document d = random.Tree(20);
        var detached = new List<Element>();
        for (int step = 0; step < 600; step++)
        {
            List<Element> all = d.DescendantElements().ToList();
            Element target = random.Pick(all);
            switch (random.Next(5))
            {
                case 0 when target != d.DocumentElement:
                    target.Remove();
                    detached.Add(target);
                    break;
                case 1 when detached.Count > 0:
                    Element back = random.Pick(detached);
                    detached.Remove(back);
                    target.InsertBefore(back, target.FirstChild);
                    break;
                case 2:
                    target.RemoveAttribute("id");
                    break;
                case 3 when detached.Count > 0:
                    random.Pick(detached).Id = "x";
                    break;
                default:
                    target.Id = random.Pick<string>(["x", "y", "z"]);
                    break;
            }

            foreach (string id in new[] { "x", "y", "z" })
            {
                Assert.Same(d.DescendantElements().FirstOrDefault(e => e.Id == id), d.GetElementById(id));
            }
        }
    }

    [Theory]
    [InlineData("<p class=\"a\">x &amp; &lt;y&gt;&nbsp;</p>")]
    [InlineData("<ul><li>1<li>2</ul><br><img src=a alt='<\"'>")]
    [InlineData("<style>a>b{}</style><textarea>&lt;/x</textarea><!--c--><template><td>t</td></template>")]
    [InlineData("<svg viewBox='0 0 1 1' xlink:href=a xml:lang=en><path d=M0></path></svg><table><tr><td></table>")]
    public void Inner_html_round_trips_and_agrees_with_the_syntax_serializer(string markup)
    {
        Element body = Load("<!DOCTYPE html><body></body>").Body!;
        body.InnerHtml = markup;
        string once = body.InnerHtml;
        body.InnerHtml = once;
        Assert.Equal(once, body.InnerHtml);
        ParseResult parsed = HtmlParser.ParseFragment(SourceText.From(markup), new FragmentContext("body"));
        if (!markup.Contains("<template", StringComparison.Ordinal))
        {
            Assert.Equal(HtmlSerializer.Serialize(parsed.Root), once);
        }
    }

    [Fact]
    public void Outer_html_replaces_the_element_and_uses_the_parent_context()
    {
        Document d = Load("<!DOCTYPE html><table><tbody><tr id=r></tr></tbody></table>");
        d.GetElementById("r")!.OuterHtml = "<tr><td>a</td></tr><tr></tr>";
        Assert.Equal("<tr><td>a</td></tr><tr></tr>", d.QuerySelector("tbody")!.InnerHtml);
        Assert.Equal("NoModificationAllowedError", Assert.Throws<DomException>(() => d.DocumentElement!.OuterHtml = "x").Name);
    }

    [Fact]
    public void Source_map_links_elements_and_spans_both_ways()
    {
        const string Html = "<!DOCTYPE html><div>\n  <span>hi</span></div>";
        DomBuildResult result = DomBuilder.FromSyntax(HtmlParser.Parse(SourceText.From(Html)).Root);
        Element span = result.Document.QuerySelector("span")!;
        Assert.True(result.SourceMap.TryGetSource(span, out NodeSource source));
        Assert.Equal("<span>hi</span>", Html.Substring(source.Span.Start, source.Span.Length));
        Assert.Same(span, result.SourceMap.FindElement(Html.IndexOf("hi", StringComparison.Ordinal)));
        Assert.True(result.SourceMap.TryGetSource(result.Document.Body!, out NodeSource body));
        Assert.True(body.IsImplied);
    }

    [Fact]
    public void Builder_api_builds_from_code()
    {
        var builder = new DomBuilder();
        DomBuildResult result = builder.Open("html").Open("body").Open("p", new TextSpan(3, 4)).Attribute("id", "p").Text("t").Close().Close().Close().Build();
        Assert.Equal("<html><body><p id=\"p\">t</p></body></html>", result.Document.DocumentElement!.OuterHtml);
        Assert.Same(result.Document.GetElementById("p"), result.SourceMap.FindElement(4));
        Assert.Throws<InvalidOperationException>(() => new DomBuilder().Open("a").Build());
        Assert.Throws<InvalidOperationException>(() => new DomBuilder().Close());
    }

    [Fact]
    public void Deep_trees_do_not_overflow_the_stack()
    {
        var d = new Document();
        Element leaf = d.AppendChild(d.CreateElement("div"));
        for (int i = 0; i < 3000; i++)
        {
            leaf = leaf.AppendChild(d.CreateElement("div"));
        }

        leaf.Append("x");
        Element root = d.DocumentElement!;
        Assert.Equal("x", root.TextContent);
        Assert.Equal(root.OuterHtml, ((Element)root.CloneNode(true)).OuterHtml);
        Assert.NotNull(root.QuerySelector("div div > div:empty, div:not(:has(div))"));
    }

    [Fact]
    public void Hostile_nesting_builds_and_matches_in_linear_time()
    {
        const int Depth = 100_000;
        long start = TimeProvider.System.GetTimestamp();
        Document d = Load(string.Concat(Enumerable.Repeat("<div>", Depth)) + "<p id=deep>x</p>");
        var index = new Selectors.RuleIndex<int>();
        index.Add(Kweb.Syntax.Css.CssSelectors.Parse("section div, div > p, body p")!, 0);
        int matched = 0;
        index.MatchTree(d, (_, m) => matched += m.Count);
        Assert.Equal(2, matched);
        Element deep = d.GetElementById("deep")!;
        Assert.True(deep.IsConnected);
        d.Body!.FirstChild!.Remove();
        Assert.False(deep.IsConnected);
        Assert.Null(d.GetElementById("deep"));
        Assert.True(TimeProvider.System.GetElapsedTime(start) < TimeSpan.FromSeconds(30), "Expected linear behaviour.");
    }

    [Fact]
    public void Mutations_are_delivered_in_one_batch()
    {
        var d = new Document();
        var observer = new Observer();
        int pending = 0;
        d.MutationsPending += (_, _) => pending++;
        d.AddObserver(observer);
        Element e = d.AppendChild(d.CreateElement("p"));
        e.SetAttribute("a", "1");
        e.SetAttribute("a", "2");
        Text text = e.AppendChild(d.CreateTextNode("t"));
        text.Data = "u";
        e.SetState(ElementState.Hover, true);
        Assert.Empty(observer.Batches);
        d.FlushMutations();
        Assert.Equal(1, pending);
        IReadOnlyList<DomMutation> batch = Assert.Single(observer.Batches);
        Assert.Equal(
            [DomMutationKind.ChildList, DomMutationKind.Attributes, DomMutationKind.Attributes, DomMutationKind.ChildList, DomMutationKind.CharacterData, DomMutationKind.State],
            batch.Select(m => m.Kind));
        Assert.Equal("1", batch[2].OldValue);
        Assert.Equal("t", batch[4].OldValue);
    }

    private sealed class Observer : IDomObserver
    {
        public List<IReadOnlyList<DomMutation>> Batches { get; } = [];

        public void OnMutations(IReadOnlyList<DomMutation> mutations) => Batches.Add(mutations);
    }
}
