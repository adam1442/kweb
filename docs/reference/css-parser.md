# CSS parser (Kweb.Syntax.Css)

Namespace `Kweb.Syntax.Css`, source `src/Kweb.Syntax/Css/`. No I/O, no Avalonia. Decisions and deviations: [ADR-0022](../decisions/0022-css-parser-notes.md).

## Layers

| Layer | Entry points | Result |
|---|---|---|
| Tokenizer | `CssTokenizer.Tokenize(text, diagnostics)` | `ImmutableArray<CssToken>` with spans; preprocessing (CR/FF/CRLF, U+0000, lone surrogates) is applied while reading, spans always refer to the original text |
| Generic syntax | `CssSyntaxParser.ParseStylesheet / ParseRuleList / ParseRule / ParseDeclaration / ParseDeclarationList / ParseBlockContents / ParseComponentValueList / ParseComponentValue` | component-value tree (`CssToken`, `CssSimpleBlock`, `CssFunction`) and `CssRaw*` rules/declarations (`CssRawInvalid` marks dropped constructs) |
| Typed tree | `CssStylesheetParser.Parse(text)`, `ParseBytes(bytes, protocol, environment)`, `ParseDeclarations(text, bag)` | `CssStylesheetSyntax` (rules, diagnostics) |
| Selectors | `CssSelectors.Parse(text, bag, context)` / `ParseValues` | `CssSelectorList`, specificity via `GetSpecificity(parent)`, `ToString()` = `selectorText` |
| Micro-syntaxes | `CssMicrosyntax.TryParseAnPlusB / TryParseUnicodeRange(List)`, `CssConditions.ParseMediaQueryList / ParseSupportsCondition / ParseContainerQuery / ParseKeyframeSelectors / ParseLayerNames` | typed values |
| Output | `CssSerializer.Serialize(sheet, Minimal | Pretty)`, `SerializeValues`, `SerializeIdentifier`, `SerializeString`; `CssSyntaxVisitor` | text |

## Typed tree

`CssStyleRuleSyntax` (selectors, `Items` = declarations and nested rules in source order), `CssMediaRuleSyntax`, `CssSupportsRuleSyntax`, `CssContainerRuleSyntax`, `CssLayerRuleSyntax` (block or statement), `CssScopeRuleSyntax`, `CssStartingStyleRuleSyntax`, `CssImportRuleSyntax`, `CssNamespaceRuleSyntax`, `CssCharsetRuleSyntax`, `CssDeclarationBlockRuleSyntax` (`@font-face`, `@property`, `@page`), `CssKeyframesRuleSyntax`/`CssKeyframeRuleSyntax`, `CssUnknownAtRuleSyntax` (preserved, diagnostic `KWEB1340`). Declarations keep their value as component values; `CssDeclarationSyntax.TryParseValue(ICssValueParser<T>, ...)` is the hook for the style engine; custom properties also keep `OriginalValueText`.

## Guarantees

- Never throws; every recovery has a span and a `KWEB1xxx` id ([diagnostics](diagnostics.md)).
- Linear time in the input size; bracket nesting is capped at `CssSyntaxParser.MaxNesting` (256).
- Spans are inside the input, ordered and nested (fuzz-tested over 100 000 inputs).
- `Serialize(Parse(Serialize(Parse(x))))` equals `Serialize(Parse(x))` for both output styles (fuzz-tested).

## Not included

Declaration value grammars, cascade, selector matching, `@font-face` descriptor validation, `@property` descriptor validation (prompts 05/06/07).
