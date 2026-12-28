using System.Diagnostics;
using System.Globalization;
using System.Text;
using Kweb.Dom;
using Kweb.Style;
using Kweb.Syntax;
using Kweb.Syntax.Html;

// Full and incremental style recalc of 10 000 elements against 2 000 rules (docs/PERF.md).
var random = new Random(1);
var css = new StringBuilder(":root{--gap:4px} ");
for (int i = 0; i < 2000; i++)
{
    css.Append(CultureInfo.InvariantCulture, $"{(i % 4) switch { 0 => $".c{i % 300}", 1 => $"div .c{i % 300}", 2 => $".c{i % 300} > p", _ => $"#i{i}" }} {{ margin: {i % 9}px var(--gap); color: rgb({i % 255}, 0, 0); width: calc({i % 50}% + 1em) }}\n");
}

var html = new StringBuilder("<!DOCTYPE html><body>");
int count = 0;
while (count < 9998)
{
    html.Append(CultureInfo.InvariantCulture, $"<div class='c{random.Next(300)}'>");
    int children = random.Next(2, 9);
    for (int i = 0; i < children && count + 1 < 9998; i++, count++)
    {
        html.Append(CultureInfo.InvariantCulture, $"<p class='c{random.Next(300)}' id=i{count}></p>");
    }

    html.Append("</div>");
    count++;
}

var full = new List<double>();
var incremental = new List<double>();
int elements = 0;
for (int run = 0; run < 5; run++)
{
    Document document = DomBuilder.FromSyntax(HtmlParser.Parse(SourceText.From(html.ToString())).Root).Document;
    var engine = new StyleEngine(document);
    engine.Add(css.ToString());
    var watch = Stopwatch.StartNew();
    engine.Recalc();
    full.Add(watch.Elapsed.TotalMilliseconds);
    elements = engine.LastRecalcCount;
    document.GetElementById("i5000")!.SetAttribute("class", "c7");
    watch.Restart();
    engine.Recalc();
    incremental.Add(watch.Elapsed.TotalMilliseconds);
}

full.Sort();
incremental.Sort();
Console.WriteLine($"elements {elements}, rules 2001: full recalc median {full[2]:F1} ms (min {full[0]:F1}), one class change median {incremental[2]:F2} ms");
