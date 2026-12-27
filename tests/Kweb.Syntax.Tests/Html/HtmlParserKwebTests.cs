using System.Collections.Immutable;
using Kweb.Syntax.Html;

namespace Kweb.Syntax.Tests.Html;

/// <summary>kweb-specific behaviour on top of the html5lib corpus: custom elements, binding braces, raw text, spans, diagnostics.</summary>
public class HtmlParserKwebTests
{
    private static ParseResult Parse(string text) => HtmlParser.Parse(SourceText.From(text));

    private static ElementSyntax Find(HtmlSyntaxNode root, string name)
    {
        var work = new Stack<HtmlSyntaxNode>();
        work.Push(root);
        while (work.Count > 0)
        {
            HtmlSyntaxNode n = work.Pop();
            if (n is ElementSyntax e && e.Name == name)
            {
                return e;
            }

            foreach (HtmlSyntaxNode c in n.Children)
            {
                work.Push(c);
            }
        }

        throw new InvalidOperationException("element not found: " + name);
    }

    [Fact]
    public void Custom_element_names_are_ordinary_html_elements()
    {
        ParseResult r = Parse("<!DOCTYPE html><my-widget data-x=\"1\"><x-inner>t</x-inner></my-widget>");
        ElementSyntax widget = Find(r.Root, "my-widget");
        Assert.Equal(HtmlNamespace.Html, widget.Namespace);
        Assert.Equal("1", widget.GetAttribute("data-x")!.Value);
        Assert.Equal("x-inner", Assert.IsType<ElementSyntax>(Assert.Single(widget.Children)).Name);
        Assert.Empty(r.Diagnostics);
    }

    [Fact]
    public void Brace_expressions_in_text_and_attributes_are_preserved_byte_exact()
    {
        const string Source = "<p class=\"{Css.Primary}\" onclick={Save} title='{a && b}'>{Model.Name} and {a && b} {x ? \"y\" : 'z'}</p>";
        ParseResult r = Parse(Source);
        ElementSyntax p = Find(r.Root, "p");
        Assert.Equal("{Css.Primary}", p.GetAttribute("class")!.Value);
        Assert.Equal("{Save}", p.GetAttribute("onclick")!.Value);
        Assert.Equal("{a && b}", p.GetAttribute("title")!.Value);
        foreach (AttributeSyntax a in p.Attributes)
        {
            Assert.Equal(a.Value, Source[a.ValueSpan!.Value.Start..a.ValueSpan.Value.End]);
        }

        var text = Assert.IsType<TextSyntax>(Assert.Single(p.Children));
        Assert.Equal("{Model.Name} and {a && b} {x ? \"y\" : 'z'}", text.Text);
        Assert.Equal(text.Text, Source[text.Span.Start..text.Span.End]);
    }

    [Fact]
    public void Script_and_style_are_raw_text_elements()
    {
        const string Script = "if (a < b && c) { s = \"</div><p>\"; }";
        ParseResult r = Parse("<script>" + Script + "</script><style>a > b { color: red }</style>");
        ElementSyntax script = Find(r.Root, "script");
        Assert.Equal(Script, Assert.IsType<TextSyntax>(Assert.Single(script.Children)).Text);
        ElementSyntax style = Find(r.Root, "style");
        Assert.Equal("a > b { color: red }", Assert.IsType<TextSyntax>(Assert.Single(style.Children)).Text);
    }

    [Fact]
    public void Spans_cover_names_attributes_and_end_tags()
    {
        const string Source = "<div id=\"a\" hidden>x</div>";
        ElementSyntax div = Find(Parse(Source).Root, "div");
        Assert.Equal("div", Source[div.NameSpan.Start..div.NameSpan.End]);
        Assert.Equal("<div id=\"a\" hidden>", Source[div.StartTagSpan.Start..div.StartTagSpan.End]);
        Assert.Equal("</div>", Source[div.EndTagSpan!.Value.Start..div.EndTagSpan.Value.End]);
        AttributeSyntax id = div.GetAttribute("id")!;
        Assert.Equal("id", Source[id.NameSpan.Start..id.NameSpan.End]);
        Assert.Equal("a", Source[id.ValueSpan!.Value.Start..id.ValueSpan.Value.End]);
        Assert.Null(div.GetAttribute("hidden")!.ValueSpan);
        Assert.False(div.IsImplied);
        Assert.False(div.HasImpliedEndTag);
        Assert.Equal(new TextSpan(0, Source.Length), div.Span);
    }

    [Fact]
    public void Implied_elements_and_end_tags_are_flagged()
    {
        ParseResult r = Parse("<p>a<p>b");
        Assert.True(Find(r.Root, "html").IsImplied);
        Assert.True(Find(r.Root, "head").IsImplied);
        Assert.True(Find(r.Root, "body").IsImplied);
        ElementSyntax first = Find(r.Root, "p");
        Assert.False(first.IsImplied);
        Assert.True(first.HasImpliedEndTag);
        Assert.Null(first.EndTagSpan);
    }

    [Fact]
    public void Void_elements_do_not_report_an_implied_end_tag()
    {
        ElementSyntax br = Find(Parse("<p>a<br>b").Root, "br");
        Assert.Null(br.EndTagSpan);
        Assert.False(br.HasImpliedEndTag);
    }

    [Fact]
    public void Unmatched_end_tag_is_reported_with_its_span()
    {
        const string Source = "<div></span></div>";
        ParseResult r = Parse(Source);
        Diagnostic d = Assert.Single(r.Diagnostics, static x => x.Id == "KWEB1203");
        Assert.Equal("</span>", Source[d.Span.Start..d.Span.End]);
        Assert.Equal(DiagnosticSeverity.Warning, d.Severity);
    }

    [Fact]
    public void Missing_doctype_is_an_information_diagnostic_and_quirks_mode()
    {
        ParseResult r = Parse("<p>x");
        Assert.Equal(HtmlQuirksMode.Quirks, r.Root.QuirksMode);
        Assert.Contains(r.Diagnostics, static d => d.Id == "KWEB1201" && d.Severity == DiagnosticSeverity.Information);
        Assert.Equal(HtmlQuirksMode.NoQuirks, Parse("<!DOCTYPE html><p>x").Root.QuirksMode);
    }

    [Fact]
    public void Fragment_parsing_uses_the_context_element()
    {
        ParseResult r = HtmlParser.ParseFragment(SourceText.From("<li>a<li>b"), new FragmentContext("ul"));
        Assert.True(r.Root.IsFragment);
        Assert.Equal(2, r.Root.Children.Length);
        Assert.All(r.Root.Children, static c => Assert.Equal("li", Assert.IsType<ElementSyntax>(c).Name));
        ParseResult cells = HtmlParser.ParseFragment(SourceText.From("<td>1</td><td>2</td>"), new FragmentContext("tr"));
        Assert.Equal(2, cells.Root.Children.Length);
    }

    [Fact]
    public void Input_with_nul_surrogates_and_crlf_never_throws_and_normalises_newlines()
    {
        ParseResult r = Parse("<p>a\r\nb\rc\0d\uD800e</p>");
        ElementSyntax p = Find(r.Root, "p");
        Assert.Equal("a\nb\nc" + "d\uD800e", Assert.IsType<TextSyntax>(Assert.Single(p.Children)).Text);
        Assert.Contains(r.Diagnostics, static d => d.Id == "KWEB1143");
    }

    [Fact]
    public void Parse_can_run_without_diagnostics()
    {
        ParseResult r = HtmlParser.Parse(SourceText.From("<div></span>"), new HtmlParseOptions { ReportDiagnostics = false });
        Assert.Empty(r.Diagnostics);
    }

    [Fact]
    public void Diagnostic_ids_are_unique_and_valid()
    {
        var ids = HtmlParseErrors.All.Select(static d => d.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
        Assert.All(ids, static id => Assert.True(DiagnosticDescriptor.IsValidId(id)));
    }

    [Fact]
    public void Serializer_escapes_text_and_attributes_and_keeps_raw_text()
    {
        ParseResult r = Parse("<p title='a\"b&amp;c'>1 &lt; 2 &amp; 3\u00A0x</p><br><script>a<b</script>");
        string html = HtmlSerializer.Serialize(Find(r.Root, "body"));
        Assert.Equal("<p title=\"a&quot;b&amp;c\">1 &lt; 2 &amp; 3&nbsp;x</p><br><script>a<b</script>", html);
    }

    [Fact]
    public void Tree_dump_uses_the_html5lib_format()
    {
        string dump = HtmlTreeDump.Dump(Parse("<!DOCTYPE html><p a=1>x<!--c--><svg><circle/></svg><template><i>t").Root);
        Assert.Equal(
            "| <!DOCTYPE html>\n| <html>\n|   <head>\n|   <body>\n|     <p>\n|       a=\"1\"\n|       \"x\"\n|       <!-- c -->\n|       <svg svg>\n|         <svg circle>\n|       <template>\n|         content\n|           <i>\n|             \"t\"",
            dump);
    }

    [Fact]
    public void Children_arrays_are_immutable_snapshots()
    {
        ParseResult r = Parse("<ul><li>1<li>2</ul>");
        ImmutableArray<HtmlSyntaxNode> kids = Find(r.Root, "ul").Children;
        Assert.Equal(2, kids.Length);
    }
}
