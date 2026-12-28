using Kweb.Dom;
using Kweb.Style;
using Kweb.Syntax;
using Kweb.Syntax.Html;

namespace Kweb.Style.Tests;

internal static class Util
{
    public static string RepoRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            if (File.Exists(Path.Combine(d.FullName, "kweb.slnx")))
            {
                return d.FullName;
            }
        }

        throw new DirectoryNotFoundException("kweb.slnx not found above the test binaries");
    }

    public static (Document Document, StyleEngine Engine) Load(string body, string css = "", StyleEngineOptions? options = null)
    {
        Document d = DomBuilder.FromSyntax(HtmlParser.Parse(SourceText.From($"<!DOCTYPE html><html><head></head><body>{body}</body></html>")).Root).Document;
        var engine = new StyleEngine(d, options ?? new StyleEngineOptions { UserAgentStyleSheet = false });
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
