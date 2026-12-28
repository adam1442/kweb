using System.Collections.Immutable;
using System.Text;
using Kweb.Dom;
using Kweb.Syntax.Css;

namespace Kweb.Style;

/// <summary>Cascade origins, weakest first.</summary>
public enum CssOrigin
{
    /// <summary>User agent.</summary>
    UserAgent,

    /// <summary>User.</summary>
    User,

    /// <summary>Author.</summary>
    Author,
}

/// <summary>A rule of a style sheet (CSSOM <c>CSSRule</c>).</summary>
public sealed class CssRule
{
    internal CssRule(CssRuleSyntax syntax, string source)
    {
        Syntax = syntax;
        Source = source;
    }

    /// <summary>The parsed rule.</summary>
    public CssRuleSyntax Syntax { get; }

    internal string Source { get; }

    /// <summary>CSSOM serialization.</summary>
    public string CssText
    {
        get
        {
            var b = new StringBuilder();
            Write(b, Syntax);
            return b.ToString();
        }
    }

    private void Write(StringBuilder b, CssBlockItemSyntax item)
    {
        switch (item)
        {
            case CssStyleRuleSyntax r:
                b.Append(r.Selectors).Append(" { ");
                foreach (CssBlockItemSyntax i in r.Items)
                {
                    Write(b, i);
                    b.Append(' ');
                }

                b.Append('}');
                break;
            case CssDeclarationSyntax d:
                b.Append(d.NormalizedName).Append(": ").Append(Declarations.SpecifiedText(d)).Append(d.Important ? " !important;" : ";");
                break;
            case CssGroupRuleSyntax g:
                b.Append('@').Append(g.Name);
                string prelude = CssSerializer.SerializeValues(g.Prelude).Trim();
                if (prelude.Length > 0)
                {
                    b.Append(' ').Append(prelude);
                }

                if (!g.HasBlock)
                {
                    b.Append(';');
                    break;
                }

                b.Append(" {\n");
                foreach (CssBlockItemSyntax i in g.Items)
                {
                    b.Append("  ");
                    Write(b, i);
                    b.Append('\n');
                }

                b.Append('}');
                break;
            default:
                b.Append(Source.AsSpan(item.Span.Start, item.Span.Length));
                break;
        }
    }
}

/// <summary>A mutable style sheet (CSSOM <c>CSSStyleSheet</c>).</summary>
public sealed class CssStyleSheet
{
    private readonly List<CssRule> _rules = [];

    /// <summary>Parses a style sheet.</summary>
    /// <param name="text">CSS text.</param>
    /// <param name="origin">Cascade origin.</param>
    public CssStyleSheet(string text, CssOrigin origin = CssOrigin.Author)
    {
        ArgumentNullException.ThrowIfNull(text);
        Origin = origin;
        CssStylesheetSyntax syntax = CssStylesheetParser.Parse(text);
        _rules.AddRange(syntax.Rules.Select(r => new CssRule(r, text)));
    }

    internal event Action? Changed;

    /// <summary>Origin.</summary>
    public CssOrigin Origin { get; }

    /// <summary>The rules in order.</summary>
    public IReadOnlyList<CssRule> CssRules => _rules;

    /// <summary>Inserts one rule.</summary>
    /// <param name="rule">Rule text.</param>
    /// <param name="index">Position.</param>
    /// <returns>The position.</returns>
    public int InsertRule(string rule, int index = 0)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, _rules.Count);
        CssStylesheetSyntax syntax = CssStylesheetParser.Parse(rule);
        if (syntax.Rules.Length != 1)
        {
            throw new FormatException("insertRule needs exactly one valid rule.");
        }

        _rules.Insert(index, new CssRule(syntax.Rules[0], rule));
        Changed?.Invoke();
        return index;
    }

    /// <summary>Removes a rule.</summary>
    /// <param name="index">Position.</param>
    public void DeleteRule(int index)
    {
        _rules.RemoveAt(index);
        Changed?.Invoke();
    }
}

/// <summary>A declared value as the cascade sees it.</summary>
internal sealed record Declaration(string Property, bool Important)
{
    /// <summary>Validated typed value.</summary>
    public CssValue? Value { get; init; }

    /// <summary><c>initial</c>, <c>inherit</c>, <c>unset</c>, <c>revert</c> or <c>revert-layer</c>.</summary>
    public string? Wide { get; init; }

    /// <summary>Token stream of custom properties and of values with <c>var()</c>/<c>env()</c>.</summary>
    public ImmutableArray<CssComponentValue> Tokens { get; init; }

    /// <summary>Source text of a custom property value; css-variables-1 keeps it verbatim.</summary>
    public string? Source { get; init; }

    /// <summary>The shorthand a pending value belongs to.</summary>
    public string? Shorthand { get; init; }
}

/// <summary>Turns syntax declarations into cascade declarations.</summary>
internal static class Declarations
{
    public static string? WideKeyword(ImmutableArray<CssComponentValue> v) =>
        GrammarMatcher.Significant(v) is [CssToken { Kind: CssTokenKind.Ident } t] && t.Value.ToLowerInvariant() is var k
        && k is "initial" or "inherit" or "unset" or "revert" or "revert-layer" ? k : null;

    public static bool HasSubstitution(ImmutableArray<CssComponentValue> v) => v.Any(x => x switch
    {
        CssFunction f => f.Name.Equals("var", StringComparison.OrdinalIgnoreCase) || f.Name.Equals("env", StringComparison.OrdinalIgnoreCase) || HasSubstitution(f.Value),
        CssSimpleBlock b => HasSubstitution(b.Value),
        _ => false,
    });

    public static string Text(ImmutableArray<CssComponentValue> v) => CssSerializer.SerializeValues(v).Trim();

    public static string SpecifiedText(CssDeclarationSyntax d)
    {
        if (!d.IsCustomProperty && PropertyRegistry.Find(d.NormalizedName) is { IsShorthand: false } p && ValueParser.Parse(p, d.Value) is { } v)
        {
            return v.Text;
        }

        return Text(d.Value);
    }

    /// <summary>Appends the longhand declarations of one declaration; reports invalid and unsupported ones.</summary>
    public static void Add(List<Declaration> into, string name, ImmutableArray<CssComponentValue> value, bool important, Action<string, string>? report, string? source = null)
    {
        if (name.StartsWith("--", StringComparison.Ordinal))
        {
            into.Add(new Declaration(name, important) { Tokens = value, Wide = WideKeyword(value), Source = source?.Trim() });
            return;
        }

        if (name == "all")
        {
            if (WideKeyword(value) is { } w)
            {
                into.Add(new Declaration("all", important) { Wide = w });
            }
            else if (HasSubstitution(value))
            {
                into.Add(new Declaration("all", important) { Tokens = value, Shorthand = "all" });
            }

            return;
        }

        PropertyDefinition? p = PropertyRegistry.Find(name);
        if (p is null || !p.Supported)
        {
            report?.Invoke(p is null ? "KWEB2100" : "KWEB2101", (p is null ? "Unknown property " : "Property not supported: ") + name);
            return;
        }

        string[] longhands = p.IsShorthand ? Shorthands.Longhands(p.Name) : [p.Name];
        string? wide = WideKeyword(value);
        if (wide is not null)
        {
            into.AddRange(longhands.Select(l => new Declaration(l, important) { Wide = wide }));
            return;
        }

        if (HasSubstitution(value))
        {
            into.AddRange(longhands.Select(l => new Declaration(l, important) { Tokens = value, Shorthand = p.Name }));
            return;
        }

        if (!p.IsShorthand)
        {
            if (ValueParser.Parse(p, value) is { } typed)
            {
                into.Add(new Declaration(p.Name, important) { Value = typed });
                return;
            }
        }
        else if (Shorthands.Expand(p.Name, value) is { } expanded)
        {
            foreach (string l in longhands)
            {
                if (PropertyRegistry.Find(l) is { Supported: true } def && ValueParser.Parse(def, expanded[l]) is { } typed)
                {
                    into.Add(new Declaration(l, important) { Value = typed });
                }
            }

            return;
        }

        report?.Invoke("KWEB2102", $"Invalid value for {name}: {Text(value)}");
    }
}

/// <summary>Property access on <c>element.style</c>.</summary>
public static class CssStyleDeclarationExtensions
{
    private static List<CssDeclarationSyntax> Parse(CssStyleDeclaration style) => [.. CssStylesheetParser.ParseDeclarations(style.CssText, null)];

    private static string Format(string name, string value, bool important) => $"{name}: {value}{(important ? " !important" : string.Empty)};";

    private static string Normalize(string name) => name.StartsWith("--", StringComparison.Ordinal) ? name : name.ToLowerInvariant();

    /// <summary>Sets a declaration; an empty value removes it, an invalid one is ignored.</summary>
    /// <param name="style">The declaration block.</param>
    /// <param name="name">Property.</param>
    /// <param name="value">Value.</param>
    /// <param name="priority">"" or "important".</param>
    public static void SetProperty(this CssStyleDeclaration style, string name, string value, string priority = "")
    {
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(priority);
        name = Normalize(name);
        if (value.Trim().Length == 0)
        {
            style.RemoveProperty(name);
            return;
        }

        bool important = priority.Equals("important", StringComparison.OrdinalIgnoreCase);
        ImmutableArray<CssComponentValue> tokens = Shorthands.Tokens(value.Trim());
        var check = new List<Declaration>();
        Declarations.Add(check, name, tokens, important, null);
        bool topLevelBang = tokens.Any(t => t is CssToken { Kind: CssTokenKind.Semicolon } or CssToken { Kind: CssTokenKind.Delim, Value: "!" });
        if (check.Count == 0 || topLevelBang || (priority.Length > 0 && !important))
        {
            return;
        }

        style.Rewrite(name, Format(name, Declarations.Text(tokens), important));
    }

    /// <summary>Removes a property (and the longhands of a shorthand).</summary>
    /// <param name="style">The declaration block.</param>
    /// <param name="name">Property.</param>
    public static void RemoveProperty(this CssStyleDeclaration style, string name)
    {
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(name);
        style.Rewrite(Normalize(name), null);
    }

    /// <summary>The specified value of a property, or "".</summary>
    /// <param name="style">The declaration block.</param>
    /// <param name="name">Property.</param>
    /// <returns>The serialization.</returns>
    public static string GetPropertyValue(this CssStyleDeclaration style, string name)
    {
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(name);
        name = Normalize(name);
        var all = new List<Declaration>();
        foreach (CssDeclarationSyntax d in Parse(style))
        {
            Declarations.Add(all, d.NormalizedName, d.Value, d.Important, null);
        }

        string? Get(string longhand)
        {
            Declaration? d = all.LastOrDefault(x => x.Property == longhand && x.Important) ?? all.LastOrDefault(x => x.Property == longhand);
            return d is null ? null : d.Wide ?? d.Value?.Text ?? Declarations.Text(d.Tokens);
        }

        return PropertyRegistry.Find(name) is { IsShorthand: true } ? Shorthands.Serialize(name, Get) : Get(name) ?? string.Empty;
    }

    private static void Rewrite(this CssStyleDeclaration style, string name, string? replacement)
    {
        string[] covered = !name.StartsWith("--", StringComparison.Ordinal) && PropertyRegistry.Find(name) is { IsShorthand: true } ? Shorthands.Longhands(name) : [name];
        var result = new List<string>();
        foreach (CssDeclarationSyntax d in Parse(style))
        {
            string n = d.NormalizedName;
            if (n == name || covered.Contains(n))
            {
                continue;
            }

            // A shorthand that only partly overlaps is split so the rest survives.
            if (!d.IsCustomProperty && PropertyRegistry.Find(n) is { IsShorthand: true } && Shorthands.Longhands(n).Intersect(covered).Any()
                && Shorthands.Expand(n, d.Value) is { } expanded)
            {
                result.AddRange(expanded.Where(e => !covered.Contains(e.Key)).Select(e => Format(e.Key, Declarations.Text(e.Value), d.Important)));
                continue;
            }

            result.Add(Format(n, Declarations.Text(d.Value), d.Important));
        }

        if (replacement is not null)
        {
            result.Add(replacement);
        }

        style.CssText = string.Join(" ", result);
    }
}
