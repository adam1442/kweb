#pragma warning disable CA1308 // CSS keywords are ASCII; lower-casing is the normalisation the specifications prescribe.
using System.Collections.Immutable;
using Kweb.Dom;
using Kweb.Syntax.Css;

namespace Kweb.Style;

/// <summary>The pseudo-elements kweb resolves styles for.</summary>
public enum PseudoElementKind
{
    /// <summary><c>::before</c>.</summary>
    Before,

    /// <summary><c>::after</c>.</summary>
    After,

    /// <summary><c>::marker</c>.</summary>
    Marker,

    /// <summary><c>::first-line</c>.</summary>
    FirstLine,

    /// <summary><c>::first-letter</c>.</summary>
    FirstLetter,

    /// <summary><c>::placeholder</c>.</summary>
    Placeholder,

    /// <summary><c>::selection</c>.</summary>
    Selection,

    /// <summary><c>::backdrop</c>.</summary>
    Backdrop,

    /// <summary><c>::file-selector-button</c>.</summary>
    FileSelectorButton,
}

/// <summary>Names of pseudo-elements.</summary>
public static class PseudoElementNames
{
    /// <summary>The lower-case name without colons, as stored in selectors.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>E.g. <c>before</c>.</returns>
    public static string Of(PseudoElementKind kind) => kind switch
    {
        PseudoElementKind.Before => "before",
        PseudoElementKind.After => "after",
        PseudoElementKind.Marker => "marker",
        PseudoElementKind.FirstLine => "first-line",
        PseudoElementKind.FirstLetter => "first-letter",
        PseudoElementKind.Placeholder => "placeholder",
        PseudoElementKind.Selection => "selection",
        PseudoElementKind.Backdrop => "backdrop",
        _ => "file-selector-button",
    };

    /// <summary>Parses a name written with or without colons (<c>::before</c>, <c>:after</c>, <c>placeholder</c>).</summary>
    /// <param name="text">The text.</param>
    /// <param name="kind">The result.</param>
    /// <returns>True for a supported pseudo-element.</returns>
    public static bool TryParse(string text, out PseudoElementKind kind)
    {
        ArgumentNullException.ThrowIfNull(text);
        string name = text.TrimStart(':').ToLowerInvariant();
        foreach (PseudoElementKind k in Enum.GetValues<PseudoElementKind>())
        {
            if (Of(k) == name)
            {
                kind = k;
                return true;
            }
        }

        kind = PseudoElementKind.Before;
        return false;
    }
}

/// <summary>A piece of generated content after counters, attributes and quotes were resolved.</summary>
public abstract record GeneratedPart;

/// <summary>Generated text.</summary>
/// <param name="Text">The text.</param>
public sealed record GeneratedText(string Text) : GeneratedPart;

/// <summary>A generated image.</summary>
/// <param name="Url">The URL as written.</param>
public sealed record GeneratedImage(string Url) : GeneratedPart;

/// <summary>
/// The hand-off to layout for a generated box (<c>::before</c>, <c>::after</c>, <c>::marker</c>): the style of the pseudo-element
/// and its content with counters resolved. Layout builds an anonymous inline/block box from it.
/// </summary>
/// <param name="Originating">The element the pseudo-element belongs to.</param>
/// <param name="Kind">Which pseudo-element.</param>
/// <param name="Style">The computed style of the pseudo-element.</param>
/// <param name="Parts">The resolved content.</param>
/// <param name="AltText">The text after <c>/</c> in <c>content</c>, if any.</param>
public sealed record GeneratedBox(Element Originating, PseudoElementKind Kind, ComputedStyle Style, IReadOnlyList<GeneratedPart> Parts, string? AltText);

/// <summary>Rules the cascade registers for other subsystems: fonts, animations, counter styles.</summary>
public sealed class RegisteredRules
{
    /// <summary>The <c>@font-face</c> rules in cascade order.</summary>
    public IReadOnlyList<CssDeclarationBlockRuleSyntax> FontFaces => _fontFaces;

    private readonly List<CssDeclarationBlockRuleSyntax> _fontFaces = [];

    internal void AddFontFace(CssDeclarationBlockRuleSyntax rule) => _fontFaces.Add(rule);

    /// <summary>The <c>@keyframes</c> rules by name; later rules win.</summary>
    public Dictionary<string, CssKeyframesRuleSyntax> Keyframes { get; } = new(StringComparer.Ordinal);

    /// <summary>Predefined and author counter styles.</summary>
    public CounterStyleSet CounterStyles { get; } = new();

    internal void AddCounterStyle(string source, Action<string, string> report)
    {
        if (!CounterStyles.Add(source))
        {
            report("KWEB2108", "Invalid @counter-style rule; it was skipped.");
        }
    }
}

internal static class UserAgent
{
    public static string Text { get; } = Load();

    private static string Load()
    {
        using Stream? stream = typeof(UserAgent).Assembly.GetManifestResourceStream("Kweb.Style.ua.html.css");
        using var reader = new StreamReader(stream ?? throw new InvalidOperationException("html.css is not embedded"));
        return reader.ReadToEnd();
    }
}

internal static class SelectorSupport
{
    private static readonly HashSet<string> PseudoClasses = new(StringComparer.Ordinal)
    {
        "root", "scope", "empty", "first-child", "last-child", "only-child", "first-of-type", "last-of-type", "only-of-type", "defined",
        "link", "any-link", "visited", "disabled", "enabled", "checked", "required", "optional", "read-only", "read-write", "open",
        "indeterminate", "hover", "active", "focus", "focus-visible", "focus-within", "valid", "invalid", "user-valid", "user-invalid",
        "in-range", "out-of-range", "placeholder-shown", "target", "default", "is", "where", "not", "has", "nth-child", "nth-last-child",
        "nth-of-type", "nth-last-of-type", "lang", "dir", "matches", "-webkit-any", "-webkit-any-link",
    };

    private static readonly HashSet<string> PseudoElements = new(StringComparer.Ordinal)
    {
        "before", "after", "marker", "first-line", "first-letter", "placeholder", "selection", "backdrop", "file-selector-button",
    };

    /// <summary>Whether every part of the selector list is something kweb implements (<c>@supports selector()</c>).</summary>
    public static bool Supports(CssSelectorList list) => !list.Selectors.IsDefaultOrEmpty && list.Selectors.All(Supports);

    private static bool Supports(CssComplexSelector s) =>
        !s.Combinators.Contains(CssCombinator.Column) && s.Compounds.All(c => c.Parts.All(Supports));

    private static bool Supports(CssSimpleSelector part) => part switch
    {
        CssPseudoClassSelector pc => PseudoClasses.Contains(pc.Name.ToLowerInvariant()) && (pc.Selectors?.Selectors.All(Supports) ?? true),
        CssPseudoElementSelector pe => !pe.IsFunctional && PseudoElements.Contains(pe.Name.ToLowerInvariant().TrimStart(':')),
        _ => true,
    };
}
