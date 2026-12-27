# HTML parser reference (`Kweb.Syntax.Html`)

Status: implemented by prompt 03. Conformance target: the current WHATWG parsing algorithm, scripting off; deviations are in [ADR-0020](../decisions/0020-html-parser-deviations.md), the tree design in [ADR-0021](../decisions/0021-html-syntax-tree-representation.md).

## API

| Member | Purpose |
|---|---|
| `HtmlParser.Parse(SourceText, HtmlParseOptions?)` | Parses a document; never throws. Returns `ParseResult { Root, Diagnostics }`. |
| `HtmlParser.ParseFragment(SourceText, FragmentContext, HtmlParseOptions?)` | `innerHTML`-style parse; root is a fragment `HtmlDocumentSyntax`. |
| `HtmlParseOptions.ReportDiagnostics` | `false` skips diagnostics (fastest). |
| `HtmlSerializer.Serialize(node, includeSelf)` | WHATWG fragment serialisation (`innerHTML` / `outerHTML`). |
| `HtmlTreeDump.Dump(node)` | Deterministic html5lib `#document` dump used by tests. |
| `ElementSyntax`, `AttributeSyntax`, `TextSyntax`, `CommentSyntax`, `DoctypeSyntax`, `ProcessingInstructionSyntax` | Immutable nodes with `Span`, `IsImplied`; elements also `NameSpan`, `StartTagSpan`, `EndTagSpan`, `HasImpliedEndTag`. |

## kweb specifics

- Custom elements are ordinary HTML elements; `{Expr}` in text and attribute values is preserved byte-exact (attribute `ValueSpan` is the raw text between the quotes). Binding interpretation belongs to the compiler (prompt 20).
- `script` and `style` content is one raw text node; JavaScript is never run.
- Diagnostics are warnings (`KWEB1100–KWEB1210`, see [diagnostics](diagnostics.md)); a missing DOCTYPE is information (`KWEB1201`).

## Tests

`tools/fetch-testdata.sh` downloads the html5lib corpus into `tests/testdata/` (gitignored). `dotnet test --project tests/Kweb.Syntax.Tests` then runs the tokenizer suite, the tree-construction suite (exclusions with reasons in `tests/testdata.exclusions/html5lib.txt`), kweb-specific tests, fuzz/span invariants (100 000 inputs; `KWEB_FUZZ_ITERATIONS` overrides) and the serialiser fixpoint. Support-matrix rows for HTML elements stay computed from Chromium conformance results; parser conformance against html5lib is not a Chromium comparison and does not promote any matrix row.
