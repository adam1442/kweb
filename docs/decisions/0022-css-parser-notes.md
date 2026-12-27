# ADR-0022: CSS tokenizer, parser and selector parser — decisions and deviations

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

Prompt 04 asked for `docs/decisions/0018-css-parser-notes.md`, but ADR numbers 0018–0021 were already taken (test runner, conformance harness, HTML parser). This ADR is therefore 0022. The CSS parser has to reproduce the css-parsing-tests corpus (written against the 2021 candidate recommendation draft) while the current editor's draft of CSS Syntax 3 has moved on, and several Chromium behaviours are not specified.

## Decision

1. **Two layers.** `CssTokenizer` + `CssSyntaxParser` (generic CSS Syntax algorithms, `CssRaw*` items) follow the token set and result shapes of the css-parsing-tests corpus; `CssStylesheetParser` builds the typed tree (`CssStylesheetSyntax`) on top. Everything is non-throwing; each recovery reports a `KWEB13xx` diagnostic with a span.
2. **Token set = candidate recommendation 2021 / corpus.** The tokenizer still emits `unicode-range`, the five match tokens (`~= |= ^= $= *=`) and the column token `||`, because the pinned corpus (SimonSapin/css-parsing-tests commit `203ce36`, CC0) expects them. The current editor's draft (fetched 2026-12-27) no longer has a unicode-range token ("consume the value of a unicode-range descriptor" in *consume a declaration*); `CssMicrosyntax.TryParseUnicodeRange` validates the token (start <= end <= 0x10FFFF). The selector parser accepts both the match tokens and delimiter sequences.
3. **Generic declaration values keep whitespace** (leading whitespace after the colon, trailing whitespace before `!important`), as the corpus expects; the editor's draft trims. The typed layer (`CssDeclarationSyntax.Value`) trims both ends, i.e. follows the editor's draft. A standalone *parse a declaration* does not stop at `;` (corpus: `foo:;bar:;` has the value `; bar : ;`); inside block contents `;` ends the declaration.
4. **Block contents** follow the editor's *consume a block's contents*: declaration first, on failure restore and parse a qualified rule with `;` as stop token; a prelude starting with `--ident :` followed by `{}` is a bad declaration, not a rule. Declarations at the top level of a rule list are not declarations (they become the start of a qualified rule and are dropped by selector validation), as in browsers.
5. **Invalid markers.** Dropped constructs are returned as `CssRawInvalid` items so tools can show them (the corpus has `["error","invalid"]` entries); the typed tree ignores them.
6. **Nesting depth cap 256.** Brackets nested deeper than `CssSyntaxParser.MaxNesting` stay plain tokens (diagnostic `KWEB1311`). The spec has no limit; the cap keeps every recursive consumer (typed builder, serializer, visitors) stack-safe for hostile input. Folding itself is iterative; 200 000 `(` parse in well under a second (test `Hostile_repetition_*`).
7. **Selectors 4.** Forgiving lists only for `:is()`/`:where()` (spec §16.1, retrieved 2026-12-27: "`<forgiving-selector-list>` is used in `:is()` and `:where()` only"); `:not()`, `:has()`, `:nth-child(... of S)`, `:host()` and style-rule preludes are unforgiving, so one bad selector drops the whole rule. Unknown pseudo-classes/elements are invalid (vocabulary in `CssSelectorVocabulary`, data-driven in a later prompt). Pseudo-elements inside functional pseudo-classes are invalid (inside forgiving lists the item is dropped). After a pseudo-element only user-action pseudo-classes are accepted, and further pseudo-elements only after `::part()`/`::slotted()`. **Chromium differences are not verified** (no browser in this sandbox): the vocabulary, the after-pseudo-element set, legacy `:before` serialized as `::before`, and `:has()` handling are to be pinned by conformance cases in prompt 05/07.
8. **Specificity.** Selectors 4 §17: `:is :not :has` = most specific argument, `:where` = 0, `:nth-child/-last-child (of S)` = pseudo-class + argument, `:host()`/`:host-context()`/`:current()` = pseudo-class + argument, `::slotted(S)` = pseudo-element + argument. The nesting selector `&` has the largest specificity among the complex selectors of the parent rule's list, **zero when there is no parent** (css-nesting-1 §4, retrieved 2026-12-27); a nested selector without `&` includes the implied `&`. Parent selectors that contain pseudo-elements are taken as written (the spec says `&` cannot represent pseudo-elements; Chromium's exact handling is unverified).
9. **Serialization** (`selectorText`): CSSOM identifier/string escaping; combinators with single spaces; attribute values always quoted; nested relative selectors are printed with an explicit `&` (`.b` -> `& .b`, `> .b` -> `& > .b`); `An+B` per CSS Syntax §9.1 (so `odd` prints as `2n+1`; whether Chromium prints `odd` is **not verified**). Token sequences get `/**/` where adjacent tokens would merge; a bad-string/bad-url token is printed in a form that re-tokenizes to the same kind (their text is not kept). Numbers are printed from the double value (clamped to the float range), so `1.0` stays a `number` and `+3` keeps its sign.
10. **At-rules.** `@import` is accepted only before every rule except `@charset`, `@layer` statements and other imports; `@namespace` only before style rules and at-rules other than those; `@charset` only as the exact byte pattern at offset 0 (`@charset "x";`), otherwise dropped with `KWEB1350`; `@font-face`, `@property`, `@page`, `@keyframes` are not allowed inside style rules; nested group rules (`@media`, `@supports`, `@container`, `@layer` block, `@scope`, `@starting-style`) hold declarations and rules. Anything inside parentheses of a media/container/supports condition that is not a recognised feature is `<general-enclosed>` (valid, unknown), exactly as Media Queries 4 defines; only malformed `and`/`or`/`not` structure invalidates a query (then `not all`). Rules in `@scope` use `CssSelectorContext.Scoped` (relative selectors allowed, no implied `&` on output). `@page` only validates the selector list shape; margin at-rules are kept as unknown at-rules without a diagnostic.
11. **Encodings.** `CssEncoding` implements BOM sniffing, protocol label, `@charset` byte pattern (UTF-16 labels become UTF-8), environment label, UTF-8 fallback, for a table of WHATWG labels (UTF-8/16, windows-125x, ISO-8859-x, KOI8, IBM866); multi-byte legacy encodings (Shift_JIS, GBK, EUC-KR, Big5, ...) are **not** mapped and fall back as if the label were unknown.
12. **Public API / docs.** The new types are public and tracked in `PublicAPI.Unshipped.txt`. Member-level XML documentation (CS1591) is switched off for `src/Kweb.Syntax/Css` through a folder `.editorconfig`; the types are described in `docs/reference/css-parser.md`.

## Justification

Every point above was exercised by tests: the css-parsing-tests corpus (component values, declarations, rules, stylesheets, An+B, byte streams: 152 cases, no exclusions), Selectors 4 specificity examples, nesting examples, 100 000-input fuzz runs, serialization fixpoint runs, hostile repetition and a 2 MB benchmark (see PROGRESS and PERF).

## Alternatives considered

- Following only the editor's draft: rejected, the pinned corpus would fail in ~20 places and the unicode-range descriptor would need its own source-text re-tokenization.
- Exceptions for control flow inside the selector parser: rejected (fuzz/hostile input would make failures expensive); the parser returns null plus a recorded first error.
- Unlimited bracket nesting: rejected for stack safety, see 6.

## Consequences

- When Chromium conformance cases for selector serialization/specificity exist (prompts 05/07) the items marked *not verified* must be confirmed or changed; changing them must not edit expected results of the css-parsing corpus.
- Consumers must treat `CssSyntaxParser.MaxNesting` as the maximum depth of the component-value tree.
- Value grammars, cascade and selector matching are deliberately outside this layer (prompts 05/06).

## Sources

- <https://www.w3.org/TR/css-syntax-3/> and <https://drafts.csswg.org/css-syntax-3/> — tokenization, consume algorithms, `<an+b>` grammar, §9.1 serialization of `<an+b>` (retrieved 2026-12-27)
- <https://drafts.csswg.org/selectors-4/> — §15/§17 specificity, §16.1 forgiving selector lists (retrieved 2026-12-27)
- <https://drafts.csswg.org/css-nesting-1/> — §3 relative selectors, §4 nesting selector and its specificity (retrieved 2026-12-27)
- <https://github.com/SimonSapin/css-parsing-tests> — corpus, CC0 `LICENSE` ("Written in 2013 by Simon Sapin ... dedicated ... to the public domain"), commit 203ce36bffd617db7f118c551e32794561fb273d (retrieved 2026-12-27)
- <https://drafts.csswg.org/mediaqueries-4/>, <https://drafts.csswg.org/css-conditional-3/>, <https://drafts.csswg.org/css-contain-3/>, <https://drafts.csswg.org/css-cascade-5/> — grammar shapes used for the at-rule preludes (grammar read from memory of the drafts; not re-fetched, see PROGRESS "not verified")
