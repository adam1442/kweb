namespace Kweb.Syntax.Css;

/// <summary>Diagnostics reported by the CSS tokenizer, parser and selector parser (KWEB13xx, unsupported features KWEB2xxx).</summary>
public static class CssDiagnostics
{
    public static DiagnosticDescriptor UnclosedComment { get; } = new("KWEB1300", "css-unclosed-comment", "Unclosed comment.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor UnclosedString { get; } = new("KWEB1301", "css-unclosed-string", "Unclosed string.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor NewlineInString { get; } = new("KWEB1302", "css-newline-in-string", "Unescaped newline in string; the string is a bad-string token.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor BadUrl { get; } = new("KWEB1303", "css-bad-url", "Invalid character in unquoted url(); the token is a bad-url.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor UnclosedUrl { get; } = new("KWEB1304", "css-unclosed-url", "Unclosed url().", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor InvalidEscape { get; } = new("KWEB1305", "css-invalid-escape", "A backslash that does not start a valid escape is a delimiter.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor UnclosedBlock { get; } = new("KWEB1310", "css-unclosed-block", "Unclosed {0}: the input ended before the closing bracket.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor NestingTooDeep { get; } = new("KWEB1311", "css-nesting-too-deep", "Brackets are nested more than {0} levels deep; deeper brackets are kept as plain tokens.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor UnexpectedToken { get; } = new("KWEB1312", "css-unexpected-token", "Unexpected {0}; the token is ignored.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor InvalidDeclaration { get; } = new("KWEB1313", "css-invalid-declaration", "Invalid declaration ({0}); it is dropped.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor InvalidQualifiedRule { get; } = new("KWEB1314", "css-invalid-rule", "Invalid rule ({0}); it is dropped.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor MisplacedDeclaration { get; } = new("KWEB1315", "css-misplaced-declaration", "Declarations are not allowed here; the declaration is dropped.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor InvalidSelector { get; } = new("KWEB1320", "css-invalid-selector", "Invalid selector ({0}); the whole rule is dropped.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor UnknownPseudoClass { get; } = new("KWEB1321", "css-unknown-pseudo-class", "Unknown pseudo-class ':{0}'.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor UnknownPseudoElement { get; } = new("KWEB1322", "css-unknown-pseudo-element", "Unknown pseudo-element '::{0}'.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor InvalidAnPlusB { get; } = new("KWEB1323", "css-invalid-an-plus-b", "Invalid <an+b> expression.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor InvalidUnicodeRange { get; } = new("KWEB1324", "css-invalid-unicode-range", "Invalid <urange>.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor UnknownAtRule { get; } = new("KWEB1340", "css-unknown-at-rule", "Unknown at-rule '@{0}' is preserved but has no effect.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor InvalidAtRulePrelude { get; } = new("KWEB1341", "css-invalid-at-rule-prelude", "Invalid prelude of @{0} ({1}); the rule is dropped.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor InvalidMediaQuery { get; } = new("KWEB1342", "css-invalid-media-query", "Invalid media query; it evaluates to 'not all'.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor InvalidCondition { get; } = new("KWEB1343", "css-invalid-condition", "Invalid {0} condition.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor InvalidKeyframeSelector { get; } = new("KWEB1345", "css-invalid-keyframe-selector", "Invalid keyframe selector; the keyframe is dropped.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor InvalidLayerName { get; } = new("KWEB1346", "css-invalid-layer-name", "Invalid @layer name.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor MisplacedAtRule { get; } = new("KWEB1347", "css-misplaced-at-rule", "@{0} is not allowed here ({1}); the rule is dropped.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor MissingBlock { get; } = new("KWEB1348", "css-missing-block", "@{0} requires a {{}} block; the rule is dropped.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor UnexpectedBlock { get; } = new("KWEB1349", "css-unexpected-block", "@{0} must end with ';' and has no block; the rule is dropped.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor MisplacedCharset { get; } = new("KWEB1350", "css-misplaced-charset", "@charset is only recognised as the very first bytes of a style sheet; it is dropped.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor ColumnCombinatorUnsupported { get; } = new("KWEB2001", "css-column-combinator-unsupported", "The column combinator '||' is parsed but not supported by kweb.", DiagnosticSeverity.Warning);

    public static DiagnosticDescriptor ShadowSelectorUnsupported { get; } = new("KWEB2002", "css-shadow-selector-unsupported", "'{0}' (shadow tree selector) is parsed but not supported by kweb.", DiagnosticSeverity.Warning);
}
