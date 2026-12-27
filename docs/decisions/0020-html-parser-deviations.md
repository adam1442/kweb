# ADR-0020: HTML parser — conformance target and every deviation from the WHATWG algorithm

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

Prompt 03 implements the WHATWG HTML parsing algorithm as the shared parser for compiler, language server and previewer
([ADR-0012](0012-shared-tolerant-parser.md)). The prompt asked for this record to be numbered 0017; that number is taken by
[ADR-0017](0017-pin-actions-by-sha.md), so the next free number (0020) is used. The specification text was fetched on 2026-12-27
and differs from older descriptions: it has **84** tokenizer states (the older text had 80; the current one adds the five processing-instruction states and a bogus-comment path,
minus nothing), it has **no "in select" and no "in select in table" insertion modes** (customizable `select`: `select`, `option`, `optgroup`, `hr` and
`input` are handled in "in body" using "has a select element in scope"), and it has "processing instruction" tokens.

## Decision

`Kweb.Syntax.Html` implements §13.2 (tokenizer, tree builder) and §13.3 (fragment serialisation) of the current text, with exactly these deviations:

1. **Scripting flag is always off.** `noscript` in `head` is parsed as elements (in head noscript mode) and its content in `body` as ordinary markup; no `script` is executed, `document.write` does not exist. `script` content is kept as a raw-text node; `#script-on` html5lib cases are excluded one by one in `tests/testdata.exclusions/html5lib.txt`.
2. **`.khtml` additions are not parser changes.** Custom element names (`my-widget`) are ordinary HTML-namespace elements, and `{...}` binding braces are plain text/attribute characters preserved byte-exact. Interpreting them is prompt 20. Consequence: a `<` directly followed by a letter inside braces (`{a<b}`) still opens a tag, exactly as in HTML; `&` inside braces follows character-reference rules (`{a && b}` is unchanged because `&&` is not a reference, `{a &lt b}` is decoded).
3. **Character-reference states are one routine.** The five reference states (§13.2.5.77–84) are folded into `ConsumeCharacterReference`; observable tokens and error codes are identical (verified by the html5lib tokenizer corpus).
4. **Input preprocessing works on the original string.** CRLF/CR normalisation uses an offset map so spans refer to the original source; control-character/noncharacter/surrogate input errors are reported in a pre-scan (same set, reported once per character, in source order before tokenizer errors).
5. **Tokens are class-homogeneous runs.** The tokenizer emits one character token per run of whitespace / NUL / other characters instead of one token per code point; the tree builder processes runs; behaviour is equal because every rule distinguishes only these three classes.
6. **No `Document`/DOM side effects.** There is no DOM, no custom-element reactions, no `form` association, no `is` handling, no selectedcontent cloning (customizable-select DOM algorithm, HTML §4.10.7), no template content namespaces other than HTML (a `template` inside SVG/MathML is treated as an HTML template).
7. **Quirks mode** is computed (lists generated from the spec by `tools/gen_html_quirks.py`) and exposed as `HtmlDocumentSyntax.QuirksMode`; the "iframe srcdoc" and "parser cannot change the mode" conditions do not exist.
8. **Diagnostics.** Tokenizer parse errors map 1:1 to `KWEB1100–KWEB1150` (ids follow the repository range `KWEB1xxx` = markup/syntax, not `KWEB0xxx` as the prompt text says). Tree-construction parse errors are unnamed in the spec; kweb reports eleven categories (`KWEB1200–KWEB1210`). Counts and positions of tree-construction errors are not compared with html5lib (the corpus error lists are informal).
9. **Unbounded nesting.** Unlike browsers (Blink caps depth at 512) the parser does not limit element depth; all tree walks in this library are iterative so deep input cannot overflow the stack, and the stack of open elements (`OpenElementStack`) keeps per-name counts and an O(1) membership set, so "has an element in scope", "is in the stack" and "any other end tag" fail fast instead of scanning the whole stack. Pathological nesting (`<div>`, `<div><p>`, `<a><b>`, `<b></i>` repeated 100 000 times) now parses in well under a second (measured in the sandbox, see PROGRESS). Remaining O(depth) walks only happen when a matching element really is open (spec-mandated).
10. **Corpus pins.** html5lib moved the tree-construction tests to web-platform-tests on upstream commit `224991e`; the `.dat` files are pinned at `9329e64` (the parent), the tokenizer tests at `c5495c5` (contains the processing-instruction tests). Pinned `.dat` expectations predate the current text in three areas and are excluded with a reason each: `<?` bogus comments (now processing instructions or other bogus comments), customizable-select `selectedcontent` cloning, and one `</font>` inside `select` case whose expectation comes from the removed "in select" mode.
11. **Serialisation** follows §13.3 (void elements include `basefont bgsound frame keygen param`; raw-text parents are not escaped). The current text no longer re-inserts the line feed the parser drops after `<pre>`, `<textarea>`, `<listing>`, and `<plaintext>` can never be closed, so serialize→parse is a fixpoint for everything except those elements (documented exceptions in `HtmlFuzzTests`).

## Justification

Every item was taken from the fetched specification (parse-errors list, tokenizer states, insertion modes, serialisation) or from the pinned corpus; the behaviour is covered by the html5lib suites (tokenizer 6820 tests / 7046 runs, tree construction 1792 cases of which 17 excluded with reasons) and by `HtmlParserKwebTests`.

## Alternatives considered

- Following the old "in select" modes to match the pinned corpus: rejected, it contradicts the current standard that browsers converge on.
- Dropping processing instructions to match the corpus: rejected for the same reason; the tokenizer corpus at HEAD tests them.
- Capping depth like Blink: not done yet (changes trees for deep input); recorded for a later prompt.

## Consequences

Parser output equals the current standard for everything covered by the corpus. Windows/Linux behaviour is identical (no platform APIs). The exclusion file must be re-reviewed when the corpus pin moves; stale entries fail the suite.

## Sources

- https://html.spec.whatwg.org/multipage/parsing.html — tokenizer, tree builder, parse errors, serialisation (retrieved 2026-12-27)
- https://html.spec.whatwg.org/entities.json — named character references, {2231} entries (retrieved 2026-12-27)
- https://github.com/html5lib/html5lib-tests — test corpus, MIT (tokenizer `c5495c5`, tree construction `9329e64`; retrieved 2026-12-27)
- https://github.com/web-platform-tests/wpt/tree/master/html/syntax/parsing — where the tree-construction tests now live (README of html5lib-tests, retrieved 2026-12-27)
