using System.Text.RegularExpressions;
using Kweb.Avalonia.Text;
using Kweb.Dom;
using Kweb.Style;
using Kweb.Style.Media;
using Kweb.Syntax;
using Kweb.Syntax.Css;
using Kweb.Syntax.Html;

namespace Kweb.Avalonia;

/// <summary>A parsed document with its style engine. Use from the UI thread.</summary>
public sealed partial class KwebDocument
{
    private KwebDocument(Document document, Uri? baseUri)
    {
        Document = document;
        Styles = new StyleEngine(document, new StyleEngineOptions
        {
            Loader = new FileLoader(baseUri),
            Media = new MediaEnvironment(),
            FontMetrics = (family, weight, italic) => new ShaperFontMetrics(TextShaper, family, weight, italic),
        });
        // ex, ch and cap units depend on the fonts, which may be added after styles were first computed.
        TextShaper.FacesChanged += (_, _) => Styles.InvalidateFontMetrics();
        LinkStyleSheets(baseUri);
        Styles.Recalc();
        LoadFontFaces(baseUri);
    }

    /// <summary>Shaping and fonts of this document: system fonts plus its local <c>@font-face</c> files.</summary>
    public AvaloniaTextShaper TextShaper { get; } = new();

    /// <summary>Raised after <see cref="Invalidate"/> or a state change made through this class.</summary>
    public event EventHandler? Changed;

    /// <summary>The DOM.</summary>
    public Document Document { get; }

    /// <summary>The style engine of the document.</summary>
    public StyleEngine Styles { get; }

    /// <summary>Parses markup.</summary>
    /// <param name="html">Markup.</param>
    /// <param name="baseUri">Base for relative style sheet links; only local files are loaded.</param>
    /// <returns>The document.</returns>
    public static KwebDocument Parse(string html, Uri? baseUri = null)
    {
        ArgumentNullException.ThrowIfNull(html);
        return new KwebDocument(DomBuilder.FromSyntax(HtmlParser.Parse(SourceText.From(html)).Root).Document, baseUri);
    }

    /// <summary>Loads a local file.</summary>
    /// <param name="path">Path of the markup file.</param>
    /// <returns>The document.</returns>
    public static KwebDocument Load(string path)
    {
        string full = Path.GetFullPath(path);
        return Parse(File.ReadAllText(full), new Uri(full));
    }

    /// <summary>Tells hosts that the DOM changed and must be laid out again.</summary>
    public void Invalidate() => Changed?.Invoke(this, EventArgs.Empty);

    /// <summary>Sets the hover state of an element and its ancestors.</summary>
    /// <param name="element">The hovered element.</param>
    /// <param name="value">Whether it is hovered.</param>
    public void SetHover(Element element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);
        for (Element? e = element; e is not null; e = e.ParentElement)
        {
            e.SetState(ElementState.Hover, value);
        }

        Invalidate();
    }

    /// <summary>Sets or clears focus on an element.</summary>
    /// <param name="element">The element.</param>
    /// <param name="value">Whether it has focus.</param>
    public void SetFocus(Element element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetState(ElementState.Focus, value);
        Invalidate();
    }

    // Only local url() sources are loaded here; remote fonts and font loading states arrive with prompt 18.
    private void LoadFontFaces(Uri? baseUri)
    {
        foreach (CssDeclarationBlockRuleSyntax rule in Styles.Registered.FontFaces)
        {
            var values = rule.Declarations.ToDictionary(d => d.NormalizedName, d => CssSerializer.SerializeValues(d.Value).Trim(), StringComparer.Ordinal);
            if (baseUri is null || !values.TryGetValue("font-family", out string? family) || !values.TryGetValue("src", out string? src))
            {
                continue;
            }

            foreach (Match match in Url().Matches(src))
            {
                if (Uri.TryCreate(baseUri, match.Groups[1].Value, out Uri? target) && target.IsFile && File.Exists(target.LocalPath))
                {
                    string weight = values.GetValueOrDefault("font-weight", "400").Split(' ')[0];
                    TextShaper.AddFace(
                        family.Trim('"', '\''),
                        target.LocalPath,
                        weight == "bold" ? 700 : int.TryParse(weight, out int w) ? w : 400,
                        values.GetValueOrDefault("font-style", "normal") != "normal");
                    break;
                }
            }
        }
    }

    [GeneratedRegex("url\\(\\s*[\"']?([^\"')]+)[\"']?\\s*\\)")]
    private static partial Regex Url();

    // Linked sheets are inserted as <style> elements after their <link> so that the cascade order is kept.
    private void LinkStyleSheets(Uri? baseUri)
    {
        var loader = new FileLoader(baseUri);
        foreach (Element link in Document.QuerySelectorAll("link[rel~=stylesheet][href]").ToList())
        {
            if (link.ParentNode is { } parent && loader.LoadStyleSheet(link.GetAttribute("href")!, null) is { } css)
            {
                Element style = Document.CreateElement("style");
                style.TextContent = css;
                parent.InsertBefore(style, link.NextSibling);
            }
        }
    }

    private sealed class FileLoader(Uri? baseUri) : IStyleResourceLoader
    {
        public string? LoadStyleSheet(string url, string? baseUrl)
        {
            Uri? root = baseUrl is not null && Uri.TryCreate(baseUrl, UriKind.Absolute, out Uri? parsed) ? parsed : baseUri;
            if (root is null || !Uri.TryCreate(root, url, out Uri? target) || !target.IsFile || !File.Exists(target.LocalPath))
            {
                return null;
            }

            return File.ReadAllText(target.LocalPath);
        }
    }
}
