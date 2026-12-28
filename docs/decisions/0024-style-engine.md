# ADR-0024: Style engine — generated registry, grammar-driven values, Chromium as reference

- **Status:** Accepted
- **Date:** 2026-12-28

## Context

Prompt 06 needs parsing, cascade and computed values for hundreds of properties without hand-writing a parser per property,
and computed-style serialization identical to Chromium.

## Decision

1. **Registry** (`tools/gen-properties`, Python like the other generators) reads the committed `@webref/css` 8.8.4 snapshot and
   writes `PropertyRegistry.g.cs` (all 842 properties and 602 type grammars). CI regenerates and diffs it.
2. **Chromium overrides** live in `tools/gen-properties/overrides.json` with reasons: properties webref models as shorthands that
   Chromium exposes as longhands (`box-shadow`, `vertical-align`, `background-position`, `animation-delay`, `text-align`),
   the `font-stretch`/`font-width` alias direction, narrowed grammars (`width`/`height` without `fit-content()`), initial values
   that webref gives as prose.
3. **`Supported`** is the hand-written list `supported.txt`. It means "validated, cascaded and computed by Kweb.Style"; it is not
   the support-matrix status, which stays computed from conformance runs.
4. **Values** are validated by a backtracking matcher over the value definition syntax, then turned into typed `CssValue`s by one
   generic builder. Matching has a step budget (20 000) so hostile values are rejected, not exponential.
5. **Logical properties** are mapped to physical ones in the cascade after `writing-mode` and `direction` are known, so both
   compete by cascade order. `ComputedStyle` stores physical values only.
6. **ComputedStyle** holds an inherited and a non-inherited array, interned; elements with the same parent style and matched
   declaration blocks share the result without recomputation.
7. **Reference.** `tests/Kweb.Style.Tests/chromium/*.json` are copied unmodified from the CI `chromium-captures` artifact.
   Style cases set `animations: true` because the harness otherwise injects `transition/animation/caret-color` overrides.
   Differences are listed one per line in `known-differences.txt`; unlisted and stale entries both fail.
8. `ex`, `ch`, `cap`, `ic` and `line-height: normal` use `IFontMetrics`; until the text stack exists the fallback metrics apply.
9. `@media` is delegated to `StyleEngineOptions.MediaEvaluator` (prompt 07); without it the rules are skipped with `KWEB2103`.

## Justification

Data-driven grammars cover every listed property with one code path (test: every supported longhand parses its initial value).
Capturing Chromium before trusting the spec text found about twenty real divergences in the first run.

## Alternatives considered

- Per-property hand parsers: large and drift from the data.
- A third-party CSS library: none reproduces Chromium computed serialization, and the syntax layer already exists.

## Consequences

Grammar matching costs more than hand parsing; it happens once per declaration, not per element (recalc numbers in PERF.md).

## Sources (retrieved 2026-12-28)

- https://drafts.csswg.org/css-cascade-5/ — element-attached styles, revert-layer
- https://drafts.csswg.org/css-variables-1/ — guaranteed-invalid values, cycles
- https://drafts.csswg.org/css-color-4/ — serialization of alpha and color()
- https://drafts.csswg.org/css-values-4/ — serialization of calculation trees
- https://www.npmjs.com/package/@webref/css/v/8.8.4 — property data (MIT)
- Chromium 161.0.8219.4 via Playwright 1.66.1 (CI capture) — observed computed values

Other algorithms (colour conversion matrices, interpolation, blockification, shorthand grammars) were written from knowledge of
the respective specifications and are checked only by the tests and Chromium cases, not by re-reading the text.
