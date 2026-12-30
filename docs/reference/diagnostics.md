# Diagnostics reference

Every diagnostic has a stable id of the form `KWEBnnnn` (four decimal digits). Ids are never reused.
Descriptors are `Kweb.Syntax.DiagnosticDescriptor` instances; the message is a composite format string
formatted with the invariant culture.

| Range | Area |
|---|---|
| `KWEB1xxx` | Markup and syntax (parsers, `.khtml` / `.kcss`); `KWEB1100–1150` HTML tokenizer parse errors, `KWEB1200–1210` HTML tree-construction repairs (prompt 03), `KWEB1300–1350` CSS tokenizer/parser/selector/at-rule recoveries (prompt 04) |
| `KWEB2xxx` | Unsupported or partially supported features (see the support matrix) |
| `KWEB3xxx` | Compiler and code generation |

## Defined diagnostics

| Id | Title | Default severity | Meaning |
|---|---|---|---|
| `KWEB1001` | `script-not-supported` | Warning | A `<script>` element was found. kweb has no JavaScript runtime; the element is parsed and ignored. Write logic in C#. |
| `KWEB1100` | `abrupt-closing-of-empty-comment` | Warning | Parse error: abrupt closing of empty comment. |
| `KWEB1101` | `abrupt-doctype-public-identifier` | Warning | Parse error: abrupt doctype public identifier. |
| `KWEB1102` | `abrupt-doctype-system-identifier` | Warning | Parse error: abrupt doctype system identifier. |
| `KWEB1103` | `absence-of-digits-in-numeric-character-reference` | Warning | Parse error: absence of digits in numeric character reference. |
| `KWEB1104` | `cdata-in-html-content` | Warning | Parse error: cdata in html content. |
| `KWEB1105` | `character-reference-outside-unicode-range` | Warning | Parse error: character reference outside unicode range. |
| `KWEB1106` | `control-character-in-input-stream` | Warning | Parse error: control character in input stream. |
| `KWEB1107` | `control-character-reference` | Warning | Parse error: control character reference. |
| `KWEB1108` | `disallowed-processing-instruction-target` | Warning | Parse error: disallowed processing instruction target. |
| `KWEB1109` | `duplicate-attribute` | Warning | Parse error: duplicate attribute. |
| `KWEB1110` | `end-tag-with-attributes` | Warning | Parse error: end tag with attributes. |
| `KWEB1111` | `end-tag-with-trailing-solidus` | Warning | Parse error: end tag with trailing solidus. |
| `KWEB1112` | `eof-before-tag-name` | Warning | Parse error: eof before tag name. |
| `KWEB1113` | `eof-in-cdata` | Warning | Parse error: eof in cdata. |
| `KWEB1114` | `eof-in-comment` | Warning | Parse error: eof in comment. |
| `KWEB1115` | `eof-in-doctype` | Warning | Parse error: eof in doctype. |
| `KWEB1116` | `eof-in-processing-instruction` | Warning | Parse error: eof in processing instruction. |
| `KWEB1117` | `eof-in-script-html-comment-like-text` | Warning | Parse error: eof in script html comment like text. |
| `KWEB1118` | `eof-in-tag` | Warning | Parse error: eof in tag. |
| `KWEB1119` | `incorrectly-closed-comment` | Warning | Parse error: incorrectly closed comment. |
| `KWEB1120` | `incorrectly-opened-comment` | Warning | Parse error: incorrectly opened comment. |
| `KWEB1121` | `invalid-character-sequence-after-doctype-name` | Warning | Parse error: invalid character sequence after doctype name. |
| `KWEB1122` | `invalid-first-character-of-processing-instruction-target` | Warning | Parse error: invalid first character of processing instruction target. |
| `KWEB1123` | `invalid-first-character-of-tag-name` | Warning | Parse error: invalid first character of tag name. |
| `KWEB1124` | `invalid-processing-instruction-target` | Warning | Parse error: invalid processing instruction target. |
| `KWEB1125` | `missing-attribute-value` | Warning | Parse error: missing attribute value. |
| `KWEB1126` | `missing-doctype-name` | Warning | Parse error: missing doctype name. |
| `KWEB1127` | `missing-doctype-public-identifier` | Warning | Parse error: missing doctype public identifier. |
| `KWEB1128` | `missing-doctype-system-identifier` | Warning | Parse error: missing doctype system identifier. |
| `KWEB1129` | `missing-end-tag-name` | Warning | Parse error: missing end tag name. |
| `KWEB1130` | `missing-quote-before-doctype-public-identifier` | Warning | Parse error: missing quote before doctype public identifier. |
| `KWEB1131` | `missing-quote-before-doctype-system-identifier` | Warning | Parse error: missing quote before doctype system identifier. |
| `KWEB1132` | `missing-semicolon-after-character-reference` | Warning | Parse error: missing semicolon after character reference. |
| `KWEB1133` | `missing-whitespace-after-doctype-public-keyword` | Warning | Parse error: missing whitespace after doctype public keyword. |
| `KWEB1134` | `missing-whitespace-after-doctype-system-keyword` | Warning | Parse error: missing whitespace after doctype system keyword. |
| `KWEB1135` | `missing-whitespace-before-doctype-name` | Warning | Parse error: missing whitespace before doctype name. |
| `KWEB1136` | `missing-whitespace-between-attributes` | Warning | Parse error: missing whitespace between attributes. |
| `KWEB1137` | `missing-whitespace-between-doctype-public-and-system-identifiers` | Warning | Parse error: missing whitespace between doctype public and system identifiers. |
| `KWEB1138` | `nested-comment` | Warning | Parse error: nested comment. |
| `KWEB1139` | `noncharacter-character-reference` | Warning | Parse error: noncharacter character reference. |
| `KWEB1140` | `noncharacter-in-input-stream` | Warning | Parse error: noncharacter in input stream. |
| `KWEB1141` | `null-character-reference` | Warning | Parse error: null character reference. |
| `KWEB1142` | `surrogate-character-reference` | Warning | Parse error: surrogate character reference. |
| `KWEB1143` | `surrogate-in-input-stream` | Warning | Parse error: surrogate in input stream. |
| `KWEB1144` | `unexpected-character-after-doctype-system-identifier` | Warning | Parse error: unexpected character after doctype system identifier. |
| `KWEB1145` | `unexpected-character-in-attribute-name` | Warning | Parse error: unexpected character in attribute name. |
| `KWEB1146` | `unexpected-character-in-unquoted-attribute-value` | Warning | Parse error: unexpected character in unquoted attribute value. |
| `KWEB1147` | `unexpected-equals-sign-before-attribute-name` | Warning | Parse error: unexpected equals sign before attribute name. |
| `KWEB1148` | `unexpected-null-character` | Warning | Parse error: unexpected null character. |
| `KWEB1149` | `unexpected-solidus-in-tag` | Warning | Parse error: unexpected solidus in tag. |
| `KWEB1150` | `unknown-named-character-reference` | Warning | Parse error: unknown named character reference. |
| `KWEB1200` | `unexpected-doctype` | Warning | A DOCTYPE is not allowed here and was ignored. |
| `KWEB1201` | `missing-doctype` | Information | The document has no valid DOCTYPE; it is rendered in quirks mode. |
| `KWEB1202` | `unexpected-start-tag` | Warning | This start tag is not allowed here. |
| `KWEB1203` | `unexpected-end-tag` | Warning | This end tag has no matching open element or is not allowed here. |
| `KWEB1204` | `unexpected-character` | Warning | Text is not allowed here. |
| `KWEB1205` | `unexpected-eof` | Warning | The document ended while elements were still open. |
| `KWEB1206` | `misnested-tag` | Warning | Misnested formatting tags were repaired by the adoption agency algorithm. |
| `KWEB1207` | `foster-parenting` | Warning | Content inside a table was moved in front of the table (foster parenting). |
| `KWEB1208` | `non-void-self-closing` | Warning | A self-closing slash on a non-void HTML element is ignored. |
| `KWEB1209` | `unclosed-element` | Warning | An element was closed implicitly by an enclosing end tag. |
| `KWEB1210` | `unexpected-element-in-foreign-content` | Warning | This HTML tag breaks out of foreign (SVG or MathML) content. |
| `KWEB1300` | `css-unclosed-comment` | Warning | A comment was not closed before the end of the input. |
| `KWEB1301` | `css-unclosed-string` | Warning | A string was not closed before the end of the input. |
| `KWEB1302` | `css-newline-in-string` | Warning | An unescaped newline ended a string (bad-string token). |
| `KWEB1303` | `css-bad-url` | Warning | Invalid character in an unquoted `url()` (bad-url token). |
| `KWEB1304` | `css-unclosed-url` | Warning | `url(` was not closed before the end of the input. |
| `KWEB1305` | `css-invalid-escape` | Warning | A backslash that does not start a valid escape is a delimiter. |
| `KWEB1310` | `css-unclosed-block` | Warning | A `{}`, `[]`, `()` block or function was not closed. |
| `KWEB1311` | `css-nesting-too-deep` | Warning | Brackets nested deeper than 256 levels stay plain tokens. |
| `KWEB1312` | `css-unexpected-token` | Warning | Reserved: an unexpected token was ignored. |
| `KWEB1313` | `css-invalid-declaration` | Warning | A declaration list entry is not a declaration and was dropped. |
| `KWEB1314` | `css-invalid-rule` | Warning | A qualified rule has no block, or its prelude cannot start a rule; it was dropped. |
| `KWEB1315` | `css-misplaced-declaration` | Warning | A declaration appeared where only rules are allowed. |
| `KWEB1320` | `css-invalid-selector` | Warning | Invalid selector; the whole rule is dropped (items of `:is()`/`:where()` lists are reported at Information level and only the item is dropped). |
| `KWEB1321` | `css-unknown-pseudo-class` | Warning | Unknown (functional) pseudo-class. |
| `KWEB1322` | `css-unknown-pseudo-element` | Warning | Unknown (functional) pseudo-element. |
| `KWEB1323` | `css-invalid-an-plus-b` | Warning | Invalid `An+B` argument of an `:nth-*` pseudo-class. |
| `KWEB1324` | `css-invalid-unicode-range` | Warning | Reserved: invalid `<urange>`. |
| `KWEB1340` | `css-unknown-at-rule` | Warning | Unknown at-rule, preserved without effect. |
| `KWEB1341` | `css-invalid-at-rule-prelude` | Warning | The prelude of an at-rule is invalid; the rule is dropped. |
| `KWEB1342` | `css-invalid-media-query` | Warning | A media query did not parse and evaluates to `not all`. |
| `KWEB1343` | `css-invalid-condition` | Warning | Invalid `@supports` / `@container` condition; the rule is dropped. |
| `KWEB1345` | `css-invalid-keyframe-selector` | Warning | Invalid keyframe selector; the keyframe is dropped. |
| `KWEB1346` | `css-invalid-layer-name` | Warning | Invalid `@layer` name; the rule is dropped. |
| `KWEB1347` | `css-misplaced-at-rule` | Warning | At-rule not allowed here (for example `@import` after style rules). |
| `KWEB1348` | `css-missing-block` | Warning | The at-rule needs a `{}` block. |
| `KWEB1349` | `css-unexpected-block` | Warning | The at-rule must end with `;`. |
| `KWEB1350` | `css-misplaced-charset` | Warning | `@charset` is only recognised at the very start; dropped elsewhere. |
| `KWEB2001` | `css-column-combinator-unsupported` | Warning | The column combinator `||` (and `:nth-col()`) is parsed but not supported. |
| `KWEB2002` | `css-shadow-selector-unsupported` | Warning | `::part()`, `::slotted()`, `:host`, `:host()` are parsed but not supported. |
| `KWEB2100` | `unknown-property` | Warning | A declaration names a property kweb has no data for; it is ignored. |
| `KWEB2101` | `property-not-supported` | Warning | A known CSS property that the style engine does not implement; it is ignored. |
| `KWEB2102` | `invalid-property-value` | Warning | The value does not match the property grammar; the declaration is dropped. |
| `KWEB2103` | `media-not-evaluated` | Warning | Retired by prompt 07 (media queries are always evaluated); the id is not reused. |
| `KWEB2104` | `at-rule-not-supported` | Warning | A style sheet at-rule the cascade does not implement was skipped. |
| `KWEB2105` | `invalid-property-registration` | Warning | An `@property` rule is incomplete or its initial value does not match its syntax. |
| `KWEB2106` | `import-without-loader` | Warning | An `@import` was skipped because no resource loader is configured. |
| `KWEB2107` | `import-not-loaded` | Warning | The loader could not provide an `@import`ed sheet, or imports are nested too deeply. |
| `KWEB2108` | `invalid-counter-style` | Warning | An `@counter-style` rule is invalid and was skipped. |

## Reserved by the specification, not yet implemented

| Id | Title | Source |
|---|---|---|
| `KWEB3001` | duplicate element id | [SPEC §7](../SPEC.md) (typed element access), implemented by the compiler prompt |

New ids are added to this table in the same change that introduces their descriptor.

## Layout diagnostics (grid)

Layout diagnostics are plain strings in `LayoutTree.Diagnostics`.

| Id | Title | Meaning |
|---|---|---|
| `KWEB2310` | `subgrid-not-supported` | `grid-template-columns | rows: subgrid` was used; it behaves as `none`. |
| `KWEB2311` | `masonry-not-supported` | `grid-template-columns | rows: masonry` was used; it behaves as `none`. |
