# Diagnostics reference

Every diagnostic has a stable id of the form `KWEBnnnn` (four decimal digits). Ids are never reused.
Descriptors are `Kweb.Syntax.DiagnosticDescriptor` instances; the message is a composite format string
formatted with the invariant culture.

| Range | Area |
|---|---|
| `KWEB1xxx` | Markup and syntax (parsers, `.khtml` / `.kcss`); `KWEB1100–1150` HTML tokenizer parse errors, `KWEB1200–1210` HTML tree-construction repairs (prompt 03) |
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

## Reserved by the specification, not yet implemented

| Id | Title | Source |
|---|---|---|
| `KWEB3001` | duplicate element id | [SPEC §7](../SPEC.md) (typed element access), implemented by the compiler prompt |

New ids are added to this table in the same change that introduces their descriptor.
