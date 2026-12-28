using System.Runtime.CompilerServices;
using Kweb.Dom;
using Kweb.Style;
using Kweb.Syntax;
using Kweb.Syntax.Html;

namespace Kweb.Style.Tests;

internal static class Util
{
    public static string RepoRoot([CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", ".."));

    public static (Document Document, StyleEngine Engine) Load(string body, string css = "", StyleEngineOptions? options = null)
    {
        Document d = DomBuilder.FromSyntax(HtmlParser.Parse(SourceText.From($"<!DOCTYPE html><html><head></head><body>{body}</body></html>")).Root).Document;
        var engine = new StyleEngine(d, options);
        if (css.Length > 0)
        {
            engine.Add(css);
        }

        return (d, engine);
    }

    /// <summary>Resolved value of a property on #t, styled by <paramref name="css"/> inside a #p parent.</summary>
    public static string Get(string css, string property, string body = "<div id=p><div id=t></div></div>")
    {
        (Document d, StyleEngine e) = Load(body, css);
        return e.GetResolvedValue(d.GetElementById("t")!, property);
    }

    /// <summary>Computed value of one declaration block on #t.</summary>
    public static string One(string declarations, string property) => Get("#t {" + declarations + "}", property);
}
