using System.Collections.Immutable;

namespace Kweb.Syntax.Html;

/// <summary>
/// Error-tolerant HTML parser implementing the WHATWG HTML parsing algorithm (scripting disabled, see ADR-0017).
/// Parsing never throws; every problem is reported as a diagnostic and the tree is repaired the way browsers repair it.
/// </summary>
public static class HtmlParser
{
    /// <summary>Parses a complete document.</summary>
    /// <param name="text">The source text.</param>
    /// <param name="options">Options, or <see langword="null"/> for the defaults.</param>
    /// <returns>The syntax tree and diagnostics.</returns>
    public static ParseResult Parse(SourceText text, HtmlParseOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Run(text, null, options ?? HtmlParseOptions.Default);
    }

    /// <summary>Parses a fragment as the <c>innerHTML</c> setter of <paramref name="context"/> would.</summary>
    /// <param name="text">The fragment source.</param>
    /// <param name="context">The context element.</param>
    /// <param name="options">Options, or <see langword="null"/> for the defaults.</param>
    /// <returns>A result whose root is a fragment document holding the parsed nodes.</returns>
    public static ParseResult ParseFragment(SourceText text, FragmentContext context, HtmlParseOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(context);
        return Run(text, context, options ?? HtmlParseOptions.Default);
    }

    /// <summary>True for the HTML void elements (no content, no end tag).</summary>
    /// <param name="name">The lower-case local name.</param>
    /// <returns>Whether the element is void.</returns>
    public static bool IsVoidElement(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return name is "area" or "base" or "basefont" or "bgsound" or "br" or "col" or "embed" or "frame" or "hr" or "img" or "input" or "keygen"
            or "link" or "meta" or "param" or "source" or "track" or "wbr";
    }

    private static ParseResult Run(SourceText text, FragmentContext? context, HtmlParseOptions options)
    {
        var log = new HtmlErrorLog(options.ReportDiagnostics);
        var builder = new HtmlTreeBuilder(text.ToString(), log, context);
        HtmlDocumentSyntax root = builder.Run();
        return new ParseResult(root, ToDiagnostics(log));
    }

    internal static ImmutableArray<Diagnostic> ToDiagnostics(HtmlErrorLog log)
    {
        if (log.Items.Count == 0)
        {
            return ImmutableArray<Diagnostic>.Empty;
        }

        var bag = new DiagnosticBag();
        foreach ((HtmlParseError error, TextSpan span) in log.Items)
        {
            bag.Add(Diagnostic.Create(HtmlParseErrors.Descriptor(error), span));
        }

        return bag.ToImmutable();
    }
}
