using System.Collections.Immutable;

namespace Kweb.Syntax.Css;

/// <summary>Parses style sheets into the typed syntax tree <see cref="CssStylesheetSyntax"/>. Never throws; recoveries are reported in <see cref="CssStylesheetSyntax.Diagnostics"/>.</summary>
public static class CssStylesheetParser
{
    public static CssStylesheetSyntax Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var bag = new DiagnosticBag();
        var raw = CssSyntaxParser.ParseStylesheet(text, bag);
        var builder = new CssTreeBuilder(text, bag);
        var rules = builder.BuildTopLevel(raw);
        return new CssStylesheetSyntax(text, rules, bag.ToImmutable());
    }

    /// <summary>Decodes a byte stream per CSS Syntax §3 (BOM, protocol encoding, <c>@charset</c>, environment encoding) and parses it.</summary>
    public static CssStylesheetSyntax ParseBytes(ReadOnlySpan<byte> bytes, string? protocolEncoding, string? environmentEncoding) =>
        Parse(CssEncoding.Decode(bytes, protocolEncoding, environmentEncoding).Text);

    /// <summary>Parses a declaration list (for example a <c>style</c> attribute).</summary>
    public static ImmutableArray<CssDeclarationSyntax> ParseDeclarations(string text, DiagnosticBag? diagnostics)
    {
        ArgumentNullException.ThrowIfNull(text);
        var bag = diagnostics ?? new DiagnosticBag();
        var raw = CssSyntaxParser.ParseDeclarationList(text, bag);
        var builder = new CssTreeBuilder(text, bag);
        return [.. builder.BuildItems(raw, new CssTreeBuilder.ItemContext(InStyle: true, CssSelectorContext.Nested, TopLevel: false, InPage: false)).OfType<CssDeclarationSyntax>()];
    }
}

internal sealed class CssTreeBuilder
{
    private readonly string _text;
    private readonly DiagnosticBag _bag;

    public CssTreeBuilder(string text, DiagnosticBag bag)
    {
        _text = text;
        _bag = bag;
    }

    internal readonly record struct ItemContext(bool InStyle, CssSelectorContext Selectors, bool TopLevel, bool InPage);

    public ImmutableArray<CssRuleSyntax> BuildTopLevel(ImmutableArray<CssRawItem> raw)
    {
        var items = BuildItems(raw, new ItemContext(false, CssSelectorContext.Standard, true, false));
        return [.. items.OfType<CssRuleSyntax>()];
    }

    public ImmutableArray<CssBlockItemSyntax> BuildItems(ImmutableArray<CssRawItem> raw, ItemContext c)
    {
        var result = ImmutableArray.CreateBuilder<CssBlockItemSyntax>();
        bool preambleOpen = c.TopLevel;   // @import / @charset / @layer statements still allowed
        bool namespaceOpen = c.TopLevel;  // @namespace still allowed
        for (int index = 0; index < raw.Length; index++)
        {
            CssRawItem item = raw[index];
            switch (item)
            {
                case CssRawQualifiedRule q:
                    {
                        preambleOpen = false;
                        namespaceOpen = false;
                        CssStyleRuleSyntax? r = BuildStyleRule(q, c);
                        if (r is not null)
                        {
                            result.Add(r);
                        }

                        break;
                    }

                case CssRawAtRule a:
                    {
                        string name = CssAscii.Lower(a.Name);
                        CssRuleSyntax? r = BuildAtRule(a, name, c, index == 0, preambleOpen, namespaceOpen);
                        if (r is not null)
                        {
                            result.Add(r);
                        }

                        bool preamble = r is CssCharsetRuleSyntax or CssImportRuleSyntax || r is CssLayerRuleSyntax { IsStatement: true };
                        bool nsOk = preamble || r is CssNamespaceRuleSyntax;
                        if (r is not null && !preamble)
                        {
                            preambleOpen = false;
                        }

                        if (r is not null && !nsOk)
                        {
                            namespaceOpen = false;
                        }

                        break;
                    }

                case CssRawDeclaration d:
                    if (c.InStyle)
                    {
                        result.Add(BuildDeclaration(d));
                    }
                    else
                    {
                        _bag.Report(CssDiagnostics.MisplacedDeclaration, d.Span);
                    }

                    break;
                default:
                    break;
            }
        }

        return result.ToImmutable();
    }

    private CssDeclarationSyntax BuildDeclaration(CssRawDeclaration d)
    {
        var value = CssSerializer.Trim(d.Value);
        string? original = null;
        if (d.Name.StartsWith("--", StringComparison.Ordinal))
        {
            original = value.Length == 0 ? string.Empty : _text.Substring(value[0].Span.Start, value[^1].Span.End - value[0].Span.Start);
        }

        return new CssDeclarationSyntax(d.Span, d.Name, d.NameSpan, value, d.Important, original);
    }

    private ImmutableArray<CssBlockItemSyntax> BlockItems(CssSimpleBlock block, ItemContext c)
    {
        var raw = c.InStyle
            ? CssRawParser.BlockContents(block, _bag)
            : CssRawParser.RuleList(block, _bag);
        return BuildItems(raw, c with { TopLevel = false });
    }

    private ImmutableArray<CssBlockItemSyntax> DeclarationItems(CssSimpleBlock block, bool inPage)
    {
        var raw = CssRawParser.BlockContents(block, _bag, allowQualifiedRules: false);
        return BuildItems(raw, new ItemContext(InStyle: true, CssSelectorContext.Nested, TopLevel: false, InPage: inPage));
    }

    private CssStyleRuleSyntax? BuildStyleRule(CssRawQualifiedRule q, ItemContext c)
    {
        TextSpan preludeSpan = q.Prelude.Length > 0
            ? TextSpan.FromBounds(q.Prelude[0].Span.Start, q.Prelude[^1].Span.End)
            : new TextSpan(q.Block.Span.Start, 0);
        CssSelectorContext sc = c.InStyle ? CssSelectorContext.Nested : c.Selectors;
        CssSelectorList? sel = CssSelectors.ParseValues(CssSerializer.Trim(q.Prelude), _bag, sc, preludeSpan);
        if (sel is null)
        {
            return null;
        }

        var items = BlockItems(q.Block, new ItemContext(InStyle: true, CssSelectorContext.Nested, TopLevel: false, InPage: false));
        return new CssStyleRuleSyntax(q.Span, q.Prelude, sel, items);
    }

    private CssRuleSyntax? Drop(CssRawAtRule a, string detail)
    {
        _bag.Report(CssDiagnostics.InvalidAtRulePrelude, a.Span, a.Name, detail);
        return null;
    }

    private CssRuleSyntax? Misplaced(CssRawAtRule a, string why)
    {
        _bag.Report(CssDiagnostics.MisplacedAtRule, a.Span, a.Name, why);
        return null;
    }

    private CssRuleSyntax? BuildAtRule(CssRawAtRule a, string name, ItemContext c, bool first, bool preambleOpen, bool namespaceOpen)
    {
        if (c.InPage)
        {
            return new CssUnknownAtRuleSyntax(a.Span, a.Name, a.NameSpan, a.Prelude, a.Block);
        }

        var prelude = CssSerializer.Trim(a.Prelude);
        bool groupAllowedHere = true;
        switch (name)
        {
            case "charset":
                return BuildCharset(a, first && c.TopLevel);
            case "import":
                if (a.Block is not null)
                {
                    _bag.Report(CssDiagnostics.UnexpectedBlock, a.Span, a.Name);
                    return null;
                }

                if (!c.TopLevel)
                {
                    return Misplaced(a, "only allowed at the top level of a style sheet");
                }

                return !preambleOpen ? Misplaced(a, "must precede all other rules except @charset and @layer statements") : BuildImport(a, prelude);
            case "namespace":
                if (a.Block is not null)
                {
                    _bag.Report(CssDiagnostics.UnexpectedBlock, a.Span, a.Name);
                    return null;
                }

                if (!c.TopLevel)
                {
                    return Misplaced(a, "only allowed at the top level of a style sheet");
                }

                return !namespaceOpen ? Misplaced(a, "must precede all style rules and at-rules except @charset, @import and @layer statements") : BuildNamespace(a, prelude);
            case "layer":
                if (a.Block is null)
                {
                    if (c.InStyle)
                    {
                        return Misplaced(a, "the statement form is not allowed inside style rules");
                    }

                    var names = CssConditions.ParseLayerNames(prelude);
                    if (names.IsDefaultOrEmpty)
                    {
                        _bag.Report(CssDiagnostics.InvalidLayerName, a.Span);
                        return null;
                    }

                    return new CssLayerRuleSyntax(a.Span, a.Name, a.NameSpan, a.Prelude, false, names, []);
                }
                else
                {
                    ImmutableArray<ImmutableArray<string>> names = [];
                    if (prelude.Length > 0)
                    {
                        names = CssConditions.ParseLayerNames(prelude);
                        if (names.IsDefaultOrEmpty || names.Length != 1)
                        {
                            _bag.Report(CssDiagnostics.InvalidLayerName, a.Span);
                            return null;
                        }
                    }

                    return new CssLayerRuleSyntax(a.Span, a.Name, a.NameSpan, a.Prelude, true, names, BlockItems(a.Block, c with { TopLevel = false }));
                }

            case "media":
                if (a.Block is null)
                {
                    return MissingBlock(a);
                }

                return new CssMediaRuleSyntax(a.Span, a.Name, a.NameSpan, a.Prelude, CssConditions.ParseMediaQueryList(prelude, _bag), BlockItems(a.Block, c with { TopLevel = false }));
            case "supports":
                {
                    if (a.Block is null)
                    {
                        return MissingBlock(a);
                    }

                    CssCondition? cond = CssConditions.ParseSupportsCondition(prelude, _bag);
                    return cond is null ? null : new CssSupportsRuleSyntax(a.Span, a.Name, a.NameSpan, a.Prelude, cond, BlockItems(a.Block, c with { TopLevel = false }));
                }

            case "container":
                {
                    if (a.Block is null)
                    {
                        return MissingBlock(a);
                    }

                    CssContainerQuery? q = CssConditions.ParseContainerQuery(prelude, _bag);
                    return q is null ? null : new CssContainerRuleSyntax(a.Span, a.Name, a.NameSpan, a.Prelude, q, BlockItems(a.Block, c with { TopLevel = false }));
                }

            case "scope":
                {
                    if (a.Block is null)
                    {
                        return MissingBlock(a);
                    }

                    if (!TryParseScope(prelude, out CssSelectorList? start, out CssSelectorList? end))
                    {
                        return Drop(a, "expected [(<selector>)]? [to (<selector>)]?");
                    }

                    var inner = c with { TopLevel = false, Selectors = c.InStyle ? CssSelectorContext.Nested : CssSelectorContext.Scoped };
                    return new CssScopeRuleSyntax(a.Span, a.Name, a.NameSpan, a.Prelude, start, end, BlockItems(a.Block, inner));
                }

            case "starting-style":
                if (a.Block is null)
                {
                    return MissingBlock(a);
                }

                if (prelude.Length > 0)
                {
                    return Drop(a, "@starting-style takes no prelude");
                }

                return new CssStartingStyleRuleSyntax(a.Span, a.Name, a.NameSpan, a.Prelude, BlockItems(a.Block, c with { TopLevel = false }));
            case "font-face":
                if (c.InStyle)
                {
                    return Misplaced(a, "not allowed inside style rules");
                }

                if (a.Block is null)
                {
                    return MissingBlock(a);
                }

                return prelude.Length > 0 ? Drop(a, "@font-face takes no prelude") : new CssDeclarationBlockRuleSyntax(a.Span, a.Name, a.NameSpan, a.Prelude, CssDeclarationBlockKind.FontFace, DeclarationItems(a.Block, false), null);
            case "property":
                {
                    if (c.InStyle)
                    {
                        return Misplaced(a, "not allowed inside style rules");
                    }

                    if (a.Block is null)
                    {
                        return MissingBlock(a);
                    }

                    if (prelude.Length != 1 || prelude[0] is not CssToken { Kind: CssTokenKind.Ident } id || !id.Value.StartsWith("--", StringComparison.Ordinal) || id.Value.Length < 3)
                    {
                        return Drop(a, "expected a custom property name (--name)");
                    }

                    return new CssDeclarationBlockRuleSyntax(a.Span, a.Name, a.NameSpan, a.Prelude, CssDeclarationBlockKind.Property, DeclarationItems(a.Block, false), id.Value);
                }

            case "page":
                if (c.InStyle)
                {
                    return Misplaced(a, "not allowed inside style rules");
                }

                if (a.Block is null)
                {
                    return MissingBlock(a);
                }

                return ValidPageSelectors(prelude)
                    ? new CssDeclarationBlockRuleSyntax(a.Span, a.Name, a.NameSpan, a.Prelude, CssDeclarationBlockKind.Page, DeclarationItems(a.Block, true), null)
                    : Drop(a, "invalid page selector");
            case "keyframes":
            case "-webkit-keyframes":
                return c.InStyle ? Misplaced(a, "not allowed inside style rules") : BuildKeyframes(a, prelude);
            default:
                _ = groupAllowedHere;
                _bag.Report(CssDiagnostics.UnknownAtRule, a.Span, a.Name);
                return new CssUnknownAtRuleSyntax(a.Span, a.Name, a.NameSpan, a.Prelude, a.Block);
        }
    }

    private CssRuleSyntax? MissingBlock(CssRawAtRule a)
    {
        _bag.Report(CssDiagnostics.MissingBlock, a.Span, a.Name);
        return null;
    }

    private CssCharsetRuleSyntax? BuildCharset(CssRawAtRule a, bool firstTopLevel)
    {
        if (firstTopLevel && a.Name == "charset" && a.Span.Start == 0 && a.Block is null && a.Prelude.Length == 2
            && a.Prelude[0] is CssToken { Kind: CssTokenKind.Whitespace } ws && ws.Span.Length == 1 && _text[ws.Span.Start] == ' '
            && a.Prelude[1] is CssToken { Kind: CssTokenKind.QuotedString, IsUnterminated: false } enc
            && _text.StartsWith("@charset \"", StringComparison.Ordinal) && a.Span.End > 0 && _text[a.Span.End - 1] == ';')
        {
            return new CssCharsetRuleSyntax(a.Span, a.Name, a.NameSpan, a.Prelude, enc.Value);
        }

        _bag.Report(CssDiagnostics.MisplacedCharset, a.Span);
        return null;
    }

    private CssRuleSyntax? BuildNamespace(CssRawAtRule a, ImmutableArray<CssComponentValue> v)
    {
        int i = 0;
        string? prefix = null;
        if (v.Length > 0 && v[0] is CssToken { Kind: CssTokenKind.Ident } id)
        {
            prefix = id.Value;
            i = 1;
            while (i < v.Length && v[i] is CssToken { Kind: CssTokenKind.Whitespace })
            {
                i++;
            }
        }

        if (i == v.Length - 1 && TryUrl(v[i], out string uri))
        {
            return new CssNamespaceRuleSyntax(a.Span, a.Name, a.NameSpan, a.Prelude, prefix, uri);
        }

        return Drop(a, "expected [<prefix>] <string> | <url>");
    }

    private static bool TryUrl(CssComponentValue cv, out string url)
    {
        url = string.Empty;
        switch (cv)
        {
            case CssToken { Kind: CssTokenKind.QuotedString or CssTokenKind.Url } t:
                url = t.Value;
                return true;
            case CssFunction f when f.Name.Equals("url", StringComparison.OrdinalIgnoreCase):
                {
                    var inner = CssSerializer.Trim(f.Value);
                    if (inner.Length == 1 && inner[0] is CssToken { Kind: CssTokenKind.QuotedString } s)
                    {
                        url = s.Value;
                        return true;
                    }

                    return false;
                }

            default:
                return false;
        }
    }

    private CssRuleSyntax? BuildImport(CssRawAtRule a, ImmutableArray<CssComponentValue> v)
    {
        if (v.Length == 0 || !TryUrl(v[0], out string url))
        {
            return Drop(a, "expected a url or string");
        }

        int i = 1;
        bool hasLayer = false;
        ImmutableArray<string> layerName = [];
        CssCondition? supports = null;
        while (true)
        {
            int j = i;
            while (j < v.Length && v[j] is CssToken { Kind: CssTokenKind.Whitespace })
            {
                j++;
            }

            if (j >= v.Length)
            {
                i = j;
                break;
            }

            if (!hasLayer && supports is null && v[j] is CssToken { Kind: CssTokenKind.Ident } l && l.IsIdent("layer"))
            {
                hasLayer = true;
                i = j + 1;
                continue;
            }

            if (!hasLayer && supports is null && v[j] is CssFunction { } lf && lf.Name.Equals("layer", StringComparison.OrdinalIgnoreCase))
            {
                var name = CssConditions.ParseLayerName(CssSerializer.Trim(lf.Value));
                if (name.IsDefault)
                {
                    _bag.Report(CssDiagnostics.InvalidLayerName, lf.Span);
                    return null;
                }

                hasLayer = true;
                layerName = name;
                i = j + 1;
                continue;
            }

            if (supports is null && v[j] is CssFunction sf && sf.Name.Equals("supports", StringComparison.OrdinalIgnoreCase))
            {
                var inner = CssSerializer.Trim(sf.Value);
                supports = inner.Length > 0 && inner[0] is CssToken { Kind: CssTokenKind.Ident } id && !id.IsIdent("not")
                    ? CssConditions.ParseFeature(inner, sf.Span, CssConditions.Mode.Supports)
                    : CssConditions.ParseSupportsCondition(inner, _bag);
                if (supports is null)
                {
                    return Drop(a, "invalid supports() condition");
                }

                i = j + 1;
                continue;
            }

            i = j;
            break;
        }

        var media = CssConditions.ParseMediaQueryList([.. v.AsSpan(i, v.Length - i)], _bag);
        return new CssImportRuleSyntax(a.Span, a.Name, a.NameSpan, a.Prelude, url, hasLayer, layerName, supports, media);
    }

    private bool TryParseScope(ImmutableArray<CssComponentValue> v, out CssSelectorList? start, out CssSelectorList? end)
    {
        start = null;
        end = null;
        int i = 0;
        if (i < v.Length && v[i] is CssSimpleBlock { Opener: CssTokenKind.LeftParen } sb)
        {
            start = CssSelectors.ParseValues(CssSerializer.Trim(sb.Value), _bag, CssSelectorContext.Standard, sb.Span);
            if (start is null)
            {
                return false;
            }

            i++;
            while (i < v.Length && v[i] is CssToken { Kind: CssTokenKind.Whitespace })
            {
                i++;
            }
        }

        if (i < v.Length)
        {
            if (v[i] is not CssToken { Kind: CssTokenKind.Ident } to || !to.IsIdent("to"))
            {
                return false;
            }

            i++;
            while (i < v.Length && v[i] is CssToken { Kind: CssTokenKind.Whitespace })
            {
                i++;
            }

            if (i != v.Length - 1 || v[i] is not CssSimpleBlock { Opener: CssTokenKind.LeftParen } eb)
            {
                return false;
            }

            end = CssSelectors.ParseValues(CssSerializer.Trim(eb.Value), _bag, CssSelectorContext.Scoped, eb.Span);
            return end is not null;
        }

        return true;
    }

    private static bool ValidPageSelectors(ImmutableArray<CssComponentValue> v)
    {
        if (v.Length == 0)
        {
            return true;
        }

        int start = 0;
        for (int i = 0; i <= v.Length; i++)
        {
            if (i < v.Length && v[i] is not CssToken { Kind: CssTokenKind.Comma })
            {
                continue;
            }

            var seg = CssSerializer.Trim([.. v.AsSpan(start, i - start)]);
            int k = 0;
            if (seg.Length == 0)
            {
                return false;
            }

            if (seg[0] is CssToken { Kind: CssTokenKind.Ident })
            {
                k = 1;
            }

            if (k == seg.Length && k == 0)
            {
                return false;
            }

            while (k < seg.Length)
            {
                if (k + 1 < seg.Length && seg[k] is CssToken { Kind: CssTokenKind.Colon } && seg[k + 1] is CssToken { Kind: CssTokenKind.Ident } pc
                    && (pc.IsIdent("first") || pc.IsIdent("left") || pc.IsIdent("right") || pc.IsIdent("blank")))
                {
                    k += 2;
                }
                else
                {
                    return false;
                }
            }

            start = i + 1;
        }

        return true;
    }

    private CssRuleSyntax? BuildKeyframes(CssRawAtRule a, ImmutableArray<CssComponentValue> prelude)
    {
        if (a.Block is null)
        {
            return MissingBlock(a);
        }

        if (prelude.Length != 1 || prelude[0] is not CssToken nameTok || nameTok.Kind is not (CssTokenKind.Ident or CssTokenKind.QuotedString)
            || (nameTok.Kind == CssTokenKind.Ident && (nameTok.IsIdent("none") || nameTok.IsIdent("initial") || nameTok.IsIdent("inherit") || nameTok.IsIdent("unset") || nameTok.IsIdent("default") || nameTok.IsIdent("revert") || nameTok.IsIdent("revert-layer"))))
        {
            return Drop(a, "expected a keyframes name");
        }

        var rawItems = CssRawParser.RuleList(a.Block, _bag);
        var keyframes = ImmutableArray.CreateBuilder<CssKeyframeRuleSyntax>();
        foreach (CssRawItem item in rawItems)
        {
            if (item is not CssRawQualifiedRule q)
            {
                continue;
            }

            var offsets = CssConditions.ParseKeyframeSelectors(q.Prelude);
            if (offsets.IsDefaultOrEmpty)
            {
                _bag.Report(CssDiagnostics.InvalidKeyframeSelector, q.Span);
                continue;
            }

            keyframes.Add(new CssKeyframeRuleSyntax(q.Span, q.Prelude, offsets, DeclarationItems(q.Block, false)));
        }

        return new CssKeyframesRuleSyntax(a.Span, a.Name, a.NameSpan, a.Prelude, nameTok.Value, keyframes.ToImmutable());
    }
}
