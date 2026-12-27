using System.Collections.Immutable;

namespace Kweb.Syntax.Html;

/// <summary>Options for <see cref="HtmlParser"/>. All options have safe defaults; the parser never throws.</summary>
public sealed class HtmlParseOptions
{
    /// <summary>The default options.</summary>
    public static HtmlParseOptions Default { get; } = new();

    /// <summary>
    /// When true (default) the diagnostics list is filled. Disable it for the fastest possible parse when only the tree is needed.
    /// </summary>
    public bool ReportDiagnostics { get; init; } = true;
}

/// <summary>The context element of a fragment parse (the element whose <c>innerHTML</c> is set).</summary>
public sealed class FragmentContext
{
    /// <summary>Creates a context for an element with the given local name.</summary>
    public FragmentContext(string localName, HtmlNamespace ns = HtmlNamespace.Html, bool isHtmlIntegrationPoint = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(localName);
        LocalName = localName;
        Namespace = ns;
        IsHtmlIntegrationPoint = isHtmlIntegrationPoint;
    }

    /// <summary>The local name of the context element.</summary>
    public string LocalName { get; }

    /// <summary>The namespace of the context element.</summary>
    public HtmlNamespace Namespace { get; }

    /// <summary>Whether the context is a MathML <c>annotation-xml</c> element that is an HTML integration point.</summary>
    public bool IsHtmlIntegrationPoint { get; }
}

/// <summary>The result of a parse: the root of the syntax tree and the diagnostics sorted by source position.</summary>
public sealed class ParseResult
{
    internal ParseResult(HtmlDocumentSyntax root, ImmutableArray<Diagnostic> diagnostics)
    {
        Root = root;
        Diagnostics = diagnostics;
    }

    /// <summary>The document (or fragment) root.</summary>
    public HtmlDocumentSyntax Root { get; }

    /// <summary>The parse-error diagnostics.</summary>
    public ImmutableArray<Diagnostic> Diagnostics { get; }
}
