# Progress ledger (docs/PROGRESS.md)

One section per prompt. State is `not-started | done | partial | blocked`. "Verified" means a command output or CI run proves it; anything else is "not verified". See [PROMPTS.md](PROMPTS.md) for the plan and dependencies.

## Prompt 01 — Bootstrap repository, central pinning, docs, HtmlML study, CI

- State: `done`

### Implemented

- Repository `adam1442/kweb` created (public, `main`). `docs/SPEC.md` and `docs/ARCHITECTURE.md` committed verbatim from the prompt appendices; `docs/PROMPTS.md` from appendix C.
- Central pinning: `global.json` (SDK 11.0.101, `latestPatch`, MTP test runner), `Directory.Build.props`, `Directory.Packages.props` (all versions justified in [ADR-0001](decisions/0001-dotnet-avalonia-pinning-licence.md)), `nuget.config` (nuget.org only, source mapping), `.editorconfig`, `.gitattributes`, `.gitignore`, MIT `LICENSE`, `THIRD_PARTY_NOTICES.md`, `README.md`, `CONTRIBUTING.md`, `kweb.slnx`.
- `src/Kweb.Syntax`: `SourceText` (UTF-16, line map LF/CRLF/CR, offset ↔ line/column ↔ LSP position in UTF-16/UTF-8/UTF-32 with surrogate-pair handling and clamping), `TextSpan`, `LinePosition`, `TextLine`, `Diagnostic`, `DiagnosticDescriptor` (`KWEBnnnn`), `DiagnosticBag`, `WellKnownDiagnostics.ScriptNotSupported` (KWEB1001). Public API tracked with PublicApiAnalyzers (`PublicAPI.Unshipped.txt`; nothing released, `Shipped` is empty).
- `tests/Kweb.Syntax.Tests`: 649 xUnit v3 tests, including 600 seeded random-text property cases (200 seeds × 3 theories) compared with an independent reference implementation, for every offset and all three encodings.
- `.github/workflows/ci.yml` (ubuntu + windows build/test, `secret-scan`, `docs-check`), actions pinned by SHA ([ADR-0017](decisions/0017-pin-actions-by-sha.md)), `.github/dependabot.yml`, `tools/secret-scan.sh`, `tools/check_doc_links.py`, and Python self-tests for both (13 tests).
- Docs: `PERF.md` (empty budget table), `MANUAL_CHECKS.md`, ADRs 0000–0018, `docs/reference/diagnostics.md`, `docs/guide/getting-started.md`, `docs/support-matrix/README.md` and `docs/support-matrix/priority.json` (812 CSS properties with Chrome use-counter percentages plus tiers for elements, selectors, units, layout, at-rules; see [ADR-0003](decisions/0003-usage-priority.md)).
- HtmlML study: [ADR-0002](decisions/0002-htmlml-study-copy-nothing.md) (licence quoted, study only, copy nothing).

### Verified

- Locally (SDK 11.0.101 installed with `dotnet-install`): `dotnet build kweb.slnx -c Release` succeeded with warnings as errors; `dotnet test --project tests/Kweb.Syntax.Tests -c Release` passed 649/649; Python self-tests 13/13; `tools/check_doc_links.py` 0 broken links; `kscan` clean.
- CI, commit `bda87aa`: run https://github.com/adam1442/kweb/actions/runs/52150017712 — `build-test (ubuntu-latest)` success (649/649), `build-test (windows-latest)` success (649/649), `secret-scan` success, `docs-check` success.
- Secret-scan negative test: a throw-away branch containing a fake token-shaped string made the `secret-scan` job fail at the scan step while all other jobs passed: https://github.com/adam1442/kweb/actions/runs/52150191076 . The branch was deleted afterwards (its single commit contains only the fake string and is unreachable from `main`).
- Newest-version lookups on NuGet and `releases.json` were performed on the day of the work; Avalonia 12.2.2 was confirmed as newest stable (SPEC value confirmed, not assumed).

### Defects found by the tests

- The first random-text run exposed a real bug in `SourceText` (UTF-8/UTF-32 counting treated a surrogate pair split by the target offset as two lone surrogates). Fixed before commit; the regression is covered by the property tests.

### Not done / not verified

- SourceLink output is not verified (inputs are set; see MANUAL_CHECKS).
- The script that produced `priority.json` was run inline and is **not committed**; regenerate by repeating the method in ADR-0003. Usage of at-rules other than media/prefers/transitions was not measured (null in the file). The Web Almanac 2025 CSS chapter is an empty stub and 2024 has no CSS chapter, so CSS selector/unit data are from 2022.
- The HtmlML project page `https://wieslawsoltes.github.io/Home/projects/htmlml/` was unreachable; older repository history was not read.
- Kekenik-Code was not read (ADR-0014/0016 depend on facts to be re-verified in prompt 27). StreamJsonRpc/LSP-package maintenance and the licence of `Microsoft.VisualStudio.LanguageServer.Protocol` were not assessed.
- GitHub settings (secret scanning/push protection, branch protection) and the token rotation are manual (see [MANUAL_CHECKS](MANUAL_CHECKS.md)).
- `docs/reference/*` and `docs/guide/*` contain only what exists (diagnostics, getting started). No support-matrix rows exist yet.

### Known divergences from the prompt text / SPEC

- ADR-0004 corrects a statement in SPEC §2 / ARCHITECTURE §3: the Avalonia.Labs issue #103 comment about FlexPanel limits was written by a contributor, not a maintainer. The SPEC text was committed verbatim and not edited.
- ADR-0007 confirms the 1/64 px LayoutUnit claim from Chromium's source; ADR-0005 notes that the WPT BSD-3 licence claim in ARCHITECTURE §5 was not verified (GitHub API reports `NOASSERTION`).
- `Microsoft.NET.Test.Sdk` and `xunit.runner.visualstudio` are pinned but unreferenced because tests run on Microsoft.Testing.Platform ([ADR-0018](decisions/0018-test-runner-mtp.md)); `dotnet test --project <path>` replaces `dotnet test <path>`.
- SkiaSharp is pinned to 3.119.4 (Avalonia.Skia's dependency) rather than the newest 4.159.0; Roslyn is 4.14.0 rather than 5.13.0 (generator compatibility).
- ADRs 0017 (action pinning) and 0018 (test runner) were added beyond the 0001–0016 in ARCHITECTURE §3.
- FsCheck is not used; property tests use seeded `System.Random` (reproducible) instead.

### Decisions (ADR ids)

0001–0018, see [decisions/](decisions/0000-template.md).

### Prerequisites for the next prompts

- Prompt 02 (conformance harness): add Node/Playwright jobs to `ci.yml` (use the pinned `actions/upload-artifact` SHA from ADR-0017); new .NET test projects go under `tests/`, inherit `tests/Directory.Build.props` (xunit.v3, MTP, `OutputType Exe`) and get their own `dotnet test --project …` step; new libraries under `src/` inherit PublicApiAnalyzers and need `PublicAPI.Shipped.txt`/`PublicAPI.Unshipped.txt` (to bootstrap, build once and copy the RS0016 symbols into `Unshipped`). `priority.json` is the tier source for matrix rows.
- Prompts 03/04 build on `Kweb.Syntax` (`SourceText`, `TextSpan`, `DiagnosticBag`, descriptors); new diagnostic ids must be added to `docs/reference/diagnostics.md`.
- Every prompt: the shell does not keep environment variables between tool calls, so the token and the `kgit`/`kapi`/`kscan` helpers must be re-established in each `bash` call; run `dotnet` with `DOTNET_ROOT=$HOME/.dotnet`.

## Prompt 02 — Conformance harness: Chromium capture, comparer, matrix tool

- State: `done` (harness, comparer, matrix tool and CI proven; kweb-side runner and any promotion of statuses belong to later prompts, see "Not done")

### Implemented

- Case/result formats: `tests/conformance/schema/{case,result}.schema.json`, [reference](reference/conformance-format.md); 12 seed cases under `tests/conformance/cases/` (block explicit/auto size, three margin-collapsing situations, box-sizing with padding+border, background colours, border styles, Noto Sans one line and wrapped, `display:none`, em/rem/%/vw units).
- `tests/conformance/chromium/`: `capture.mjs` (Playwright 1.66.1 pinned + lockfile, deterministic flags, loopback server, font/two-frame wait, animation freeze, JSON + PNG), `extract.mjs` (in-page extraction incl. per-line text fragments), `validate.mjs` (schema validation of cases and results).
- `tools/fetch-fonts.sh` (+ `--check`), fonts and OFL files in `tests/conformance/fonts/` pinned by SHA-256; `THIRD_PARTY_NOTICES.md` updated.
- `src/Kweb.Conformance.Compare`: tolerance policy (SPEC §4, ADR-required loosening), style normaliser, box/clientRects/scroll/text comparer, own YIQ + anti-aliasing-aware pixel comparer, `report.json`, `report.html`, step-summary markdown, expected-failure handling, strict mode, exit codes.
- `tools/matrix` (`Kweb.Matrix`): `import-webref` (snapshot of `@webref/css` 8.8.4 / `@webref/elements` 2.9.2, MIT), `compute`, `render`, `verify`; `docs/support-matrix/features.json` with 1201 rows (142 HTML elements, 842 properties, 108 pseudo-classes, 49 pseudo-elements, 5 combinators, 55 at-rules), generated Markdown tables, `behaviours.json` (empty on purpose).
- `.github/workflows/conformance.yml` (`validate-cases`, `chromium-capture`, `determinism`, `matrix-verify`); `ci.yml` runs the two new test projects.
- Docs: [guide](guide/conformance.md), [reference](reference/conformance-format.md), [ADR-0019](decisions/0019-conformance-harness.md), support-matrix README.

### Verified

- Local (SDK 11.0.101): `dotnet build` with warnings as errors for Compare, Matrix and both test projects; `Kweb.Conformance.Compare.Tests` 42/42 and `Kweb.Matrix.Tests` 26/26 passed (synthetic PNG pairs: identical, 1 px shift, AA-only, colour change, channel-delta edge; box delta exactly at tolerance; statuses from fabricated reports; hand-edited `supported` rejected; unexpected pass is an error).
- Local (sandbox, Chrome Headless Shell 161.0.8219.4 from Playwright 1.66.1 after installing system libraries with `apt`): capture of all 12 cases twice, `validate.mjs` on both result sets (0 invalid), comparer `--strict` run-a vs run-b: 12/12 pass; screenshot of the wrapped text case inspected (Noto Sans, 4 lines). This is a local check, not the CI proof.
- `node validate.mjs`: 12 cases valid; `tools/fetch-fonts.sh --check`: 8 files match; `tools/check_doc_links.py`: 0 broken links.
- CI, commit `6368508`: `ci` run https://github.com/adam1442/kweb/actions/runs/52153928483 — success (ubuntu and windows build-test incl. the two new test projects, secret-scan, docs-check); `conformance` run https://github.com/adam1442/kweb/actions/runs/52153928471 — success: `validate-cases`, `chromium-capture` (12 cases twice), `determinism` (strict run-a vs run-b, exit 0), `matrix-verify`.
- A first push (`6f3f413`) failed `build-test (windows-latest)` only: `System.Text.Json` indented output used `\r\n` on Windows so `verify` reported features.json as not byte-identical. Fixed by setting `NewLine = "\n"` (commit `6368508`).

### Not done / not verified

- No kweb run exists (prompt 09): the matrix is entirely `not-supported`; nothing was promoted. Compare has never seen a kweb result.
- Determinism is proven on one machine only; cross-machine pixel identity is not claimed.
- The YIQ weights and anti-aliasing rules were written from memory of the publications and not re-fetched in this session (consistency test only); listed in MANUAL_CHECKS.
- `behaviours.json` is empty: no feature can become `supported` until feature prompts document behaviours.
- Cases for SVG/MathML elements, DOM events and value keywords are not in the matrix inventory yet; units have no matrix rows (`css-unit:*` ids are accepted in cases but ignored).
- DPR 2 cases, bidi/vertical text fragments and WPT import are not implemented.

### Known divergences / traps

- `html:` rows only come from `html.json` and `html-ruby-extensions.json`; 7 elements carry tier `not-supported-v1` from `priority.json`.
- Properties missing from `priority.json` default to tier P3 (`tierBasis` says so).

### Decisions

ADR-0019 (capture flags, comparer algorithm, fonts, webref snapshot, status rules, feature id prefixes).

### Next prompt prerequisites

Prompt 09 adds the `kweb-run` job described at the top of `conformance.yml`, producing result files in the same format with `engine.name = "kweb"`; then `compute`/`verify` with its `report.json`. Feature prompts add cases plus behaviour lists.

## Prompt 03 — Kweb.Syntax: error-tolerant HTML5 tokenizer and tree builder

- State: `partial` (everything in scope is implemented, locally and CI verified; only a WPT cross-check, error line/column comparison and an incremental API are open, see "Not done")
- Depends on: 01

### Implemented

- `src/Kweb.Syntax/Html/`: tokenizer (all states of the current WHATWG text incl. processing instructions; character-reference states folded into one routine), full named reference table (2231 entries, generated by `tools/gen_html_tables.py`), numeric references with the replacement table, 62 parse-error ids (`KWEB1100–KWEB1150` tokenizer, `KWEB1200–KWEB1210` tree builder), tree builder with all insertion modes of the current text (there is no "in select" mode any more), adoption agency, foster parenting, templates, foreign content with SVG/MathML adjustments (tables generated by `tools/gen_html_foreign.py`), quirks mode (`tools/gen_html_quirks.py`), fragment parsing; immutable syntax tree with spans and implied flags; `HtmlParser`, `HtmlSerializer`, `HtmlTreeDump`.
- Tests: html5lib tokenizer + tree-construction (data-driven, `tests/testdata.exclusions/html5lib.txt` with one reason per entry, stale entries fail), kweb-specific tests, fuzz/span/token-coverage invariants (100 000 inputs), serialiser fixpoint (20 000 inputs), hostile-repetition tests.
- `bench/Kweb.Syntax.Bench` (BenchmarkDotNet + dependency-free `--quick` / `--tokenizer` modes), `tools/fetch-testdata.sh`, CI steps for test-data fetch and the perf budget (Linux).
- Docs: ADR-0020 (deviations), ADR-0021 (tree representation), `docs/reference/html-parser.md`, diagnostics table, PERF row, MANUAL_CHECKS, THIRD_PARTY_NOTICES.

### Verified (local sandbox, `dotnet test --project tests/Kweb.Syntax.Tests`)

- 748 tests passed, 0 failed (includes 14 tokenizer files / 6820 tests / 7046 runs and 57 tree-construction files / 1792 cases; 17 tree cases excluded with reasons, 1 tokenizer file excluded). Corpus-size guard test prevents a vacuous pass.
- Fuzz: 100 000 random inputs without exception, spans in range and nested, token+error coverage of the input, in about 10 s.
- Performance (sandbox, noisy): `Kweb.Syntax.Bench --quick` median 48–103 ms, min 40–50 ms for a 1 000 555-character document (budget 150 ms); tokenizer alone 14 ms. Under `DOTNET_GCHeapHardLimit=0x60000000` (sandbox setting) the median is 201 ms, i.e. the budget is missed in that constrained configuration (see PERF.md).
- CI, commit `9723d52`: run https://github.com/adam1442/kweb/actions/runs/52162977735 — `build-test (ubuntu-latest)` success (Kweb.Syntax.Tests 748/748), `build-test (windows-latest)` success (748/748), `docs-check` success, `secret-scan` success; the Linux perf step printed parse median 120.9 ms / min 101.5 ms / max 157.1 ms for the 1 MB document (budget 150 ms: met by median, thin margin; the gate was then changed to the best of 15 runs because of runner noise). A later commit (allocation tweaks, GC/PGO settings of the bench) is verified by its own CI run, see the final message of the prompt.

### Handoff fix (second agent session)

- Found that `<div>`×100 000 took 65 s, `<div><p>`×80 000 41 s, `<b></i>`×100 000 104 s (quadratic: scope scans, `StackContains`, "any other end tag"). Added `OpenElementStack` (per-name counts of HTML elements + reference-equality membership set) and O(1) early exits in `InScope`, `NodeInScope`, `HeadingInScope`, `InTableScopeAny`, `HasHtmlOnStack`, `AnyOtherEndTag`, `LastIndexOf`. Afterwards (sandbox, 2 CPUs): `<div>`×400 000 0.48 s, `<div><p>`×80 000 0.17 s, `<a><div>`×160 000 0.74 s, `<b></i>`×400 000 0.75 s, `<p><b>`×400 000 2.5 s (roughly linear; `<p><b>`/`<div><b>x</div>` are the slowest, 6–8 µs per unit, allocation bound).
- Hostile-repetition tests raised to 30 000–100 000 repetitions and extended with `<div>`, `<div><span>`, `<ul><li>`, `<a><b>`, `<a><div>`, `<b></i>`, `<span></div>`, `<noscript><a>`; suite now 756 tests, all passing locally (html5lib results unchanged); `Kweb.Syntax.Bench --quick` min 38 ms (unchanged).
- CI of the previous commit `3df26b1`: run https://github.com/adam1442/kweb/actions/runs/52163363703 green on ubuntu and windows (748/748); the Linux perf step printed parse median 68.6 ms / min 36.2 ms / max 88.7 ms for the 1 MB document.

- CI of the fix commit `e8a7d6e`: run https://github.com/adam1442/kweb/actions/runs/52167421587 (`ci`) and the `conformance` run are green (jobs: see run page; Kweb.Syntax.Tests 756/756 on ubuntu).

### Not done / not verified

- No depth limit like Blink's 512 (changes trees for deep input; ADR-0020 item 9). Pathological nesting is now handled without a limit (see "Handoff fix" below); very deep trees must be walked iteratively by consumers.
- Tree-construction expectations come from the last upstream commit with `.dat` files (`9329e64`); newer tests live in web-platform-tests and are **not** integrated. Exclusion `tree:webkit02.dat#48` rests on my reading of the current spec text and is not cross-checked with a browser (MANUAL_CHECKS).
- Tokenizer error line/column and tree-construction error counts are not compared; only tokenizer error codes (as a multiset) are.
- No incremental parsing API (the tree shape allows it, see ADR-0021); `template` in foreign content is treated as an HTML template; customizable-select `selectedcontent` cloning is not implemented (DOM algorithm).
- No support-matrix row changed: parser conformance is html5lib-based, matrix statuses stay computed from Chromium conformance results.

### Known divergences and decisions

- ADR-0020 (all deviations), ADR-0021 (tree representation). The prompt's "ADR-0017" is taken by the actions-pinning ADR; the parser ADR is 0020. Diagnostic ids are `KWEB11xx/12xx`, following the `KWEB1xxx` = markup convention of `docs/reference/diagnostics.md`.

### Next prompt's prerequisites

- Prompt 04 (CSS) can reuse `SourceText`, spans and the diagnostic pattern (`HtmlParseErrors` generated table). Raw `<style>` content is delivered as a single `TextSyntax` child of the `style` element. Prompt 05 (DOM) builds on `HtmlDocumentSyntax`; templates expose contents as `Children`; walk trees iteratively.

## Prompt 04 — Kweb.Syntax: CSS tokenizer, parser, selectors, at-rules

- State: `done` for the scope below as verified locally; CI evidence is recorded at the end of this section (see "CI").
- Depends on: 01 (and reuses 03's test-data fetching pattern)

### Implemented (`src/Kweb.Syntax/Css/`)

- Tokenizer per CSS Syntax 3 (all token types incl. unicode-range, match tokens, column, CDO/CDC, escapes, `url()` rules, bad-string/bad-url, comments, number/dimension/percentage, spans on the original text, CRLF/`\0`/lone surrogates handled while reading); generic parser (component-value tree built iteratively, consume-a-stylesheet/rule list/at-rule/qualified rule/declaration/block contents, `!important`, custom-property rule exception, nesting cap 256); byte decoding with BOM/`@charset`/protocol/environment encodings (`CssEncoding`).
- Typed tree `CssStylesheetSyntax`: style rules (selector list, declarations and nested rules in order), `@media @supports @container @layer (block+statement) @scope @starting-style @import @namespace @charset @font-face @property @page @keyframes`, unknown at-rules preserved with `KWEB1340`; declaration values kept as component values + `ICssValueParser<T>` hook; `CssSyntaxVisitor`; serializer (Minimal/Pretty).
- Selectors 4 parser: type/universal with namespaces, class, id, attributes with `i`/`s`, all combinators incl. `||` (flagged `KWEB2001`), `&`, relative selectors (`:has`, nested rules, `@scope`), pseudo-classes incl. functional (`:is :where :not :has :nth-* (An+B of S) :lang :dir :host :host-context :state ...`), pseudo-elements incl. functional (`::part ::slotted` flagged `KWEB2002`), forgiving lists for `:is/:where`, specificity (with `&`), CSSOM serialization.
- Micro-syntaxes: `An+B`, `<urange>` and list, media query list (MQ4 ranges, `not/and/or/only`, invalid -> `not all`), `@supports` condition (declaration, `selector()`, general-enclosed), container query (name, size features, `style()`, `scroll-state()`), keyframe selectors, layer names.
- Diagnostics `KWEB1300–1350`, `KWEB2001/2002` (documented in `docs/reference/diagnostics.md`); `docs/reference/css-parser.md`; [ADR-0022](decisions/0022-css-parser-notes.md) (the prompt's "0018" number was taken, see ADR); `tools/fetch-testdata.sh` fetches css-parsing-tests at a pinned commit; `THIRD_PARTY_NOTICES.md`, PERF row, MANUAL_CHECKS.

### Verified (local sandbox, SDK 11.0.101, `dotnet test --project tests/Kweb.Syntax.Tests -c Release`)

- `dotnet build kweb.slnx -c Release` (warnings as errors, PublicApiAnalyzers) succeeded.
- 1117 tests passed, 0 failed (361 new). css-parsing-tests: 152/152 (component values, declaration lists, block contents, one declaration/rule, rule list, stylesheet, `An+B.json`, `stylesheet_bytes.json`), **no exclusions** (`tests/testdata.exclusions/css-parsing.txt` is empty by design; stale entries would fail the suite).
- Selectors: 133 tests (Selectors 4 §17 specificity examples, `:is/:where/:nth-child(of)` prose examples, nesting `&` specificity example of css-nesting-1 §4, serialization cases that are also fixpoints, invalid selectors that must report a diagnostic, forgiving/unforgiving behaviour, namespaces, spans).
- Fuzz (100 000 random inputs built from about 130 token fragments): no exception, token/diagnostic/rule spans inside the input, ordered and nested; serialization fixpoint for Minimal and Pretty (40 000 inputs each) and component-value round trip (40 000); hostile repetitions of 11 patterns (up to 200 000 repeats) under 10 s each with no stack overflow; linearity check (2k vs 16k rule copies).
- 2 MB benchmark (sandbox): tokenizer 92 ms, full typed parse 399 ms (best of 5), recorded in `docs/PERF.md`.
- `Kweb.Syntax.Bench --quick` (HTML) unchanged: min 58 ms for the 1 MB document.

### Not done / not verified

- **No Chromium comparison.** Nothing in this prompt is "supported" in the matrix sense: no support-matrix row or conformance case was added, statuses stay computed from Chromium runs (prompt 02 harness). All Chromium-vs-spec questions are listed in ADR-0022 (items 7, 8, 9) and `MANUAL_CHECKS.md`.
- The at-rule grammars for media/supports/container/import/page were written from the draft grammars as I know them; only the css-nesting-1, selectors-4 (forgiving, specificity), css-syntax-3 (consume algorithms, An+B serialization) texts were re-read on 2026-12-27. Media Queries 4 / Conditional 3 / Containment 3 / Cascade 5 were **not** re-fetched.
- WPT `css/css-syntax` fixtures were not used (only the css-parsing-tests corpus); the corpus README states it follows the 2021 draft, so behaviour that changed afterwards is not covered by it.
- `@page` selectors are only shape-checked; margin rules are kept as unknown at-rules; `@font-face`/`@property` descriptors are not validated; `@import` URL is not resolved; `:nth-col()` is parsed and flagged with the column-combinator diagnostic; vendor-prefixed `-webkit-keyframes` is treated like `@keyframes`.
- Legacy multi-byte encodings are not supported by `CssEncoding` (ADR-0022 item 11).
- Selector vocabulary is a static list (not generated from webref data; data-driven registry is prompt 06/07 territory, ADR-0005).
- Incremental parsing/reuse for the language server is not implemented (trees are immutable and rebuilt).

### Known divergences

- ADR-0022 lists all of them: whitespace kept in generic declaration values, standalone declaration not stopping at `;`, nesting cap 256, unicode-range token and match tokens kept (editor's draft removed them), `odd` serialized as `2n+1`, explicit `&` in nested selector output.

### Decisions (ADR ids)

- ADR-0022.

### Next prompt's prerequisites

- Prompt 05 (DOM/selector matching) consumes `CssSelectorList`/`CssComplexSelector` (compounds + combinators, `IsImplicitlyNested`, `LeadingCombinator` for relative selectors, `Features`), implements `:is/:where/:not/:has/:nth-*` semantics itself and decides how `&`/`:scope` resolve; it must check the ADR-0022 "not verified" items with Chromium conformance cases before relying on serialization/specificity details.
- Prompt 06 (style): use `CssDeclarationSyntax.Value` (component values, trimmed) and `ICssValueParser<T>`; custom property text is in `OriginalValueText`; `!important` is a flag; at-rule typed nodes expose raw `Prelude` plus parsed conditions.
- New diagnostics must be added to `docs/reference/diagnostics.md` in the same change.

### CI

- Commit `0331608`: run https://github.com/adam1442/kweb/actions/runs/52172964501 (`ci`) — `build-test (ubuntu-latest)` success, `build-test (windows-latest)` success, `secret-scan` success, `docs-check` success; the `conformance` run 52172964487 also succeeded. CI runs `tools/fetch-testdata.sh` (now including css-parsing-tests) before the tests, so the corpus suites ran there too.

## Prompt 05 — Kweb.Dom: DOM, selector matching, event dispatch

- State: `done` for the scope below (verified by tests; **not** compared with Chromium)
- Depends on: 03, 04

### Implemented

- `src/Kweb.Dom`: node tree with DOM pre-insertion validity, mutation methods, clone, tree order, id index; attributes with HTML case rules, `classList`, `dataset`, `style` holder, `tabindex`, language and directionality helpers; `InnerHtml`/`OuterHtml`; `DomBuilder` with `SourceMap`; compiled right-to-left selector matcher, ancestor Bloom filter, `RuleIndex`, `InvalidationSets`; DOM event dispatch with activation and default-action hooks, async handlers, injected clock; batched mutation observers.
- `tests/Kweb.Dom.Tests` (added to CI), `bench/Kweb.Dom.Bench` (built in CI, not run there).
- `Kweb.Syntax`: `HtmlSerializer` now escapes `<` and `>` in attribute values (current HTML standard).
- Docs: `reference/dom.md`, `guide/dom.md`, [ADR-0023](decisions/0023-dom-selector-events.md), PERF row, MANUAL_CHECKS.

### Verified

- Local, SDK 11.0.101, Release, warnings as errors: `Kweb.Dom.Tests` 302/302 (includes a 100 000-deep nesting test); `Kweb.Syntax.Tests` 1117/1117 after the serializer change. Includes the differential test (100 seeds x 5 trees x 20 selectors = 10 000 pairs, naive matcher vs matcher and `RuleIndex` with filter), the invalidation oracle (100 seeds x 60 mutations), and random id-index consistency.
- CI, commit `49070dd`: run https://github.com/adam1442/kweb/actions/runs/52234251794 (`ci`) succeeded.
- CI, commit `665dc77` (all code of this prompt): run https://github.com/adam1442/kweb/actions/runs/52234721754 (`ci`, Ubuntu and Windows) and `conformance` run 52234721721 succeeded.
- Benchmark: 5 000 x 5 000 in 124.5 ms median with the filter (sandbox).

### Not done / not verified

- **No Chromium comparison of selectors or events.** No conformance case or matrix row was added: the harness compares a kweb rendering, which does not exist before prompt 09. All matrix statuses stay computed (`not-supported`), including shadow DOM.
- The DOM Standard §2 text contains no listing of dispatch-order examples to copy; `EventTests.cs` derives its orderings from the §2.7 and §2.9 algorithms.
- Shadow DOM, `AbortSignal`, public `MutationObserver`, `Normalize`, `isEqualNode`, live collections: not implemented.
- `CssStyleDeclaration` only exposes `CssText`; property access belongs to prompt 06.
- Selector and state limitations: see ADR-0023 "Consequences".
- Invalidation for child-list changes is deliberately coarse (whole tree with `:has()`/`:dir()`).
- `QuerySelector(All)` does not use the ancestor filter, so a non-matching descendant selector on an extremely deep tree is O(elements x depth).
- `SourceMap.FindElement` is a linear scan; index it if the language server needs it on large files.
- `:nth-child(of S)` and `:nth-of-type` are O(siblings) per element (quadratic for very wide parents); `GetElementById` with many duplicate ids is quadratic.

### Decisions (ADR ids)

- ADR-0023.

### Next prompt's prerequisites

- Prompt 06: build the cascade on `RuleIndex<T>` (`MatchTree`; add origin/layer to the payload; `Order` is insertion order) and `InvalidationSets` (feed the same selector lists, consume `IDomObserver` batches with `For(mutation)`). Nested rules need the parent `CssSelectorList` in both. Wire `CssStyleDeclaration` to the property registry.
- Prompt 16: set `ElementState` flags, implement activation behaviour for form controls, radio groups and `<select>` default selectedness.
- Prompt 19: generate documents through `DomBuilder`.

## Prompt 06 — Kweb.Style: property registry, values, cascade, computed style

- State: `partial` — every scope item has a working implementation; the gaps are listed below.
- Depends on: 04, 05

### Implemented (`src/Kweb.Style/`, `tools/gen-properties/`)

- Generated registry of 842 properties and 602 type grammars from `@webref/css` 8.8.4; 262 names marked supported; CI regenerates and diffs it.
- Grammar-driven value validation, typed values, CSS Color 4 / `color-mix()` / relative colours, math functions, units.
- Shorthand expansion (box, border, radius, background, font, flex, grid family, place, list, transition, animation, columns, white-space, logical) and serialization.
- Cascade (origins, importance, style attribute, `@layer`, specificity, order, nesting, `@supports`, `all`, `revert`, `revert-layer`), custom properties, `env()`, `@property`, inheritance, computed adjustments, interned `ComputedStyle`, incremental `Recalc`, resolved values with `IUsedValueProvider`, CSSOM minimum.
- Usage: `docs/reference/css-values.md`; decisions: ADR-0024.

### Verified

- `Kweb.Style.Tests`: 355/355 locally (Release, warnings as errors). CI run for the pushed commit is recorded under "CI" below.
- **Against Chromium 161.0.8219.4** (CI `chromium-captures`, `ChromiumReferenceTests`): 7 style cases, 3 547 computed values; 11 differ and are listed in `tests/Kweb.Style.Tests/chromium/known-differences.txt` (3: `ex` without real font metrics; 8: float32 precision of `color-mix()` in `oklab`/`lab`). All other values are identical, including every colour (other than those two mixes) and cascade row.
- Test counts: about 220 value/serialization rows (colour 47, math 46, units 23, property values 27, shorthands 67, substitution 22), 33 cascade rows, 47 WPT `css/css-cascade` layer cases (`layer-basic`, `layer-important`, `layer-vs-inline-style`, unmodified at `afc9541`), shorthand expand/serialize/parse property test (1 600 inputs), calc simplification property test (2 000 expressions x 3 samples), fuzz (12 000 declarations).
- Spec examples: the rows above are written after the behaviour described in the specifications; examples were **not** copied one by one from the spec texts.
- Performance: see `docs/PERF.md`.

### Not done / not verified

- **Support matrix: everything stays `not-supported`.** The style cases are registered in `tests/conformance/cases/style/` and captured in Chromium, but the kweb-side runner that computes statuses arrives in prompt 09. The unit test comparison above is evidence, not a matrix status.
- `@media` (07), UA style sheet and pseudo-element styles (07), `@import`, `@scope`, `@container`, `@starting-style`, animations/transitions (15), used values (08+).
- Typed arithmetic (`10px / 2px`), `calc-size()`, `attr()`, `if()`, CSS custom functions, `image-set()`/`cross-fade()` typing (kept as generic functions), system font keywords in `font`, `font-variant` shorthand, `container` shorthand serialization.
- Serialization of some shorthands returns "" (`background`, `grid`, `grid-template`, `border-block*`, `border-inline*` as a whole, `container`); their longhands are complete.
- `element.style` keeps shorthands as written instead of Chromium's longhand-based `cssText`; specified values in `style` are not normalised.
- Nested `&` two or more levels deep relies on `RuleIndex` parent handling and is not tested; `@media`/`@layer` inside style rules have no dedicated tests.
- `light-dark()` always takes the light branch; system colours are light-scheme values, mostly not verified.
- `color-mix()` depending on `currentcolor` is resolved at computed-value time (Chromium may keep the function); not captured.
- `rem` inside the root element's own `font-size` and `lh` cycles have no dedicated tests. Container units use `StyleEngineOptions`, not real containers.
- Invalidation recalculates the whole subtree of an element whose style changed.
- Resolved values are compared with Chromium only for elements without boxes (`display: none` probes).

### Next prompt's prerequisites

- Prompt 07: add the UA sheet with `engine.Add(text, CssOrigin.UserAgent)` (today every element is `display: inline`), supply `StyleEngineOptions.MediaEvaluator`, and compute pseudo-element styles (`RuleMatch.PseudoElement` is currently skipped in `StyleEngine.Cascade`). `StyleEngine.Recalc` collects `<style>` elements but not `<link>`.
- Prompt 08: implement `IUsedValueProvider` and an `IFontMetrics`.
- New supported properties: edit `tools/gen-properties/supported.txt` and re-run the generator.

### CI

- Commit `e63aa89` (all code of this prompt): `ci` https://github.com/adam1442/kweb/actions/runs/52244880002 success (Ubuntu and Windows, including `Kweb.Style.Tests` and the registry regeneration check) and `conformance` https://github.com/adam1442/kweb/actions/runs/52244880030 success (Chromium capture and determinism).
- One Matrix test fixture was isolated from the new style cases (they also link `css:display`); its assertions are unchanged.
- Run https://github.com/adam1442/kweb/actions/runs/52245247412 (`9a7aa30`) failed on Windows only: the recursive grammar matcher hit the stack guard on a 100-layer `box-shadow` (non-deterministic; the previous run passed). Fixed in the following commit by matching long values on a 16 MB-stack thread, with a 1 000-item test run from a 256 KB thread.

## Prompt 07 — UA stylesheet, pseudo-classes/elements, counters, media/supports/container queries

- State: `partial` — every scope item has a working implementation; the gaps are listed below.
- Depends on: 06 (`partial`; its open items did not block this prompt)
- Done by two agent sessions: the first committed `de1232b` and `c94c058`, the second verified them against Chromium, fixed what differed and finished the rest.

### Implemented

- UA sheet `src/Kweb.Style/ua/html.css`, predefined counter styles `ua/counter-styles.css`, algorithmic Chinese and Ethiopic styles.
- State pseudo-classes (matcher in `Kweb.Dom`), radio group `:indeterminate` with invalidation, `:default`, `:lang()`, `:dir()`.
- Pseudo-element styles and the `GeneratedBox` hand-off (`Pseudo/`), `content`, quotes, counters, list markers, `@counter-style`.
- `MediaEnvironment`, media query evaluator, `@supports`, `@container` size queries, per-element `cq*` units, `@import` through `IStyleResourceLoader`, `@font-face`/`@keyframes`/`@property`/`@counter-style` registration.
- Cases: `cases/ua/` (all 142 elements; `html`, `body`, `head` hand-written), `cases/selectors/`, `cases/lists/`, `cases/conditional/`. Capture can now read generated text (CDP `DOMSnapshot`), and CI fails when `expected-chromium/` differs from its own capture.
- Docs: [reference](reference/style-states-and-content.md), [ADR-0025](decisions/0025-ua-stylesheet-chromium-differences.md), diagnostics `KWEB2106`–`2108`, notices.

### Fixed in the second session (found by comparing with Chromium 161)

Only the first `@counter-style` rule of a sheet could be registered; `symbolic`/`fixed` rules were therefore lost; `q` ignored inherited `quotes`; `ol`/`li` `type` attributes had no effect; `reversed` lists counted only direct children; `square` and disclosure markers were wrong; four Chinese styles and `ethiopic-numeric` were missing; counter properties lacked the default integer in computed values; `counters()` of a missing counter printed nothing; checkbox/radio/search/button/disabled/`marquee`/`frame` defaults; `:indeterminate` on radio groups.

### Verified

- Local (SDK 11.0.101): full `kweb.slnx` Release build with 0 warnings; `Kweb.Style.Tests` 716/716, `Kweb.Dom.Tests` 302/302, `Kweb.Matrix.Tests` 26/26, `Kweb.Conformance.Compare.Tests` 42/42; matrix `verify` passes; documentation links ok. Test counts are from Debug builds (Matrix and Compare from Release); CI evidence is under "CI".
- Against Chromium 161.0.8219.4: computed values and generated text of the `ua`, `selectors`, `lists`, `conditional` cases; accepted differences are listed one by one in `tests/conformance/expected-chromium/known-differences.txt`. `persian` markers use Extended Arabic-Indic digits in both.
- Invalidation oracle: random state changes agree with a fresh engine (4 seeds × 150 steps), including generated content.

### Not done / not verified

- No conformance comparer run for kweb (prompt 09), so no matrix row is `supported`.
- No Chromium case for `:valid`, `:invalid`, `:user-valid`, `:user-invalid`, `:in-range`, `:out-of-range` (kweb does not compute them; flags only, prompt 16) or for the styles of `::first-line`, `::first-letter`, `::placeholder`, `::selection`, `::backdrop`, `::file-selector-button` (unit tests only, partly).
- `::-webkit-*` pseudo-elements, `:fullscreen`, `:modal`, `:popover-open` not implemented; `@container style()` partial; `font-tech()`/`font-format()` false; `reversed()` in `counter-reset`, image symbols in `@counter-style`, language dependent `quotes`, RTL disclosure triangle not implemented.
- `MediaEnvironment` is not filled by any host yet (no Avalonia host before prompt 09).
- Performance not measured. Generated content is resolved by a walk of the whole document after any change; when `:indeterminate` is used, a change on an `input` recomputes the whole tree.

### Known divergences

See [ADR-0025](decisions/0025-ua-stylesheet-chromium-differences.md) (monospace 13px, `-webkit-center`, `:optional` on buttons, `:placeholder-shown`, computed `content`, CJK counters beyond ±9999).

### Decisions

ADR-0025 (the prompt's file name `0019-…` was already taken).

### CI

- Commit `047bbd5`: `ci` https://github.com/adam1442/kweb/actions/runs/52330821765 success; `conformance` https://github.com/adam1442/kweb/actions/runs/52330821767: `chromium-capture` (incl. the expectation check), `validate-cases`, `matrix-verify` success, `determinism` failed on the scrolling `marquee` text (fixed in the following commit).
- Commit `cf9fbeb`: `ci` https://github.com/adam1442/kweb/actions/runs/52331652051 success (Linux and Windows); `conformance` https://github.com/adam1442/kweb/actions/runs/52331652055 success (all jobs, incl. `determinism` and the expectation check).

### Next prompt prerequisites

Prompt 08: build boxes from `ComputedStyle` and `GetGeneratedBox`; implement `IContainerQueryEvaluator` (`Evaluate`, `GetContainerSize`) and call `InvalidateContainerQueries`; `margin: auto` values are not compared before layout.
Prompt 09: fill `MediaEnvironment` from Avalonia and run these cases through the kweb runner (apply `actions[]`; `:hover`/`:active` on the ancestor chain).
Prompt 16: set `:hover`/`:active` on the element and all ancestors, `:focus-visible`, `:target`, validity and placeholder flags.

## Prompt 08 — Kweb.Layout: box tree, LayoutUnit, block layout, floats

State: **done** for the block layout scope, with the limits listed below (CI evidence at the end of this section).

**Implemented:** `src/Kweb.Layout` (LayoutUnit/geometry, box tree, block formatting contexts, margin collapsing, floats/clearance, sizing incl. intrinsic keywords and aspect-ratio, overflow and scrollbar gutters, fragments, `LayoutEngine`, `ElementGeometry`, `Dump`, `ITextShaper`); `tools/wpt-import`, `tools/gen-layout-cases`, `tools/extract-chromium-layout.py`; `contain` and `scrollbar-width` added to the style registry. No Avalonia reference (CI step).

**Verified:**
- `Kweb.Layout.Tests`: 159 passed locally (Linux). Includes margin collapsing table, CSS 2.1 9.5.1 float rules, determinism/resizing.
- 52 `layout-block` cases (24 of them the margin matrix) equal Chromium's geometry and listed computed values within 0.02 px (checked-in expectations, proven by the conformance workflow). Dumps validate against `result.schema.json`.
- WPT check-layout: 8 files imported, 8 pass. The other files of the scanned folders are skipped for features they use (reasons per file in `tests/Kweb.Layout.Tests/Wpt/MANIFEST.txt`). `css/CSS2/margin-padding-clear` contributed **none**: it has no usable `data-expected-*` tests.

**Not done / divergences:** see [layout reference](reference/layout.md) "Not implemented" and "Known limitations". In short: no line boxes/text, no positioning offsets, no flex/grid/table, horizontal writing only, no quirks mode. Support matrix statuses stay `not-supported`: they are computed from a kweb comparer report, which needs screenshots (prompt 09). Classic scrollbars and Windows geometry are not verified against a browser.

**Decisions:** ADR-0026 (the prompt's file name 0020 was already used).

**Next (prompt 09):** paint `LayoutTree.Root` (offsets are relative to the parent border box; `Border`, `Padding`, `ScrollableOverflow`, `IsScrollContainer`, `Isolation` are on the fragment); add the kweb runner job using `FragmentDump.Write`, pass the screenshot file name, then run the comparer and matrix compute. Check `LayoutTree.Diagnostics` in the runner. Prompt 10 plugs line layout into `BlockLayout.Contents` (`ChildrenAreInline` branch), `Sizing.Intrinsic` and `ExclusionSpace.Band`.

**CI evidence** (commit `884d768`, all jobs green): ci https://github.com/adam1442/kweb/actions/runs/52338859462 (build and tests on Ubuntu and Windows, including `Kweb.Layout.Tests`), conformance https://github.com/adam1442/kweb/actions/runs/52338859804 (Chromium capture equals the checked-in expectations, kweb dumps validate, determinism).

## Prompt 09 — Kweb.Paint, Kweb.Avalonia host and headless runner — first Chromium parity

State: **partial**. The paint/host/runner/CI slice works and every `layout*` case passes; the items under "Not done"
remain. Two agents worked on it: the first wrote the code (commits WIP 1–4), the second finished CI, matrix and docs.

**Implemented:** `src/Kweb.Paint` (display list, Appendix E order, backgrounds, gradients, borders, radius, shadows,
outlines, opacity, clips, hit-test data, Skia rasterizer), `src/Kweb.Avalonia` (`KwebView`, `KwebDocument`, font
collection), `src/Kweb.Conformance.Runner`, `kweb-run`/`compare` CI jobs, `tools/parity-gate.py`, paint cases,
evidence-based matrix (ADR-0028). Second session: `#eeeeee` base for `currentcolor` 3D borders, end padding in
scrollable overflow with negative child margins, paint and Avalonia tests added to `ci.yml` (they were not run before;
three goldens were stale), [painting reference](reference/painting.md).

**Verified (local, Linux, against the Chromium capture artifact of CI):** 253 cases, 119 pass, the rest listed in
`tests/conformance/known-gaps/kweb.txt`. By group: layout-block 52/52, layout 7/7, paint 24/26, style 5/7,
conditional 2/2, units 1/1, ua 28/142, lists 0/6, selectors 0/8, text 0/2. Matrix: 10 supported, 255 partial,
936 not-supported.

**Not done:**
- Text is not laid out or drawn (prompt 10): most `ua`, all `lists`, `selectors`, `text` cases.
- `outline-style: auto` focus ring is not drawn (`paint.outline.focus-ring`).
- `background-repeat: space` with fractional tiles differs (`paint.background.round-space`, 420 of 24000 pixels).
- Relative/absolute/fixed/sticky offsets are not laid out (prompt 13). The painter already orders positioned boxes and
  `z-index`; prompt 13 must reuse that, not add a second ordering.
- `color-mix()` in lab differs by 0.001 (`style.color`); `ex` needs font metrics (`style.math-units`); `fieldset`
  padding serialisation differs by 0.006px (`ua.fieldset`); tables (`ua.table` and parts) need table layout.
- `actions[]`: only hover, focus and click as state flags (input: prompt 16).
- Not verified: pixel parity on Windows against a Windows Chromium (reference is Linux), DPR other than 1 and 2.

**Decisions:** ADR-0027 (render path; the prompt's number 0021 was taken), ADR-0028.

**Divergence log:** dash phase/geometry, groove/ridge split, double borders under 3px, `round`/`space` split,
computed gradient serialisation (first session); `currentcolor` 3D borders and scrollable overflow (second session).

**Next (prompt 10):** add glyph-run items to `DisplayList` and `SkiaRasterizer`; register fonts through
`BundledFontCollection`; remove gap lines as cases pass, then regenerate evidence and matrix
([conformance guide](guide/conformance.md)).

**CI evidence** (commit `0a96d26`, both workflows green): ci https://github.com/adam1442/kweb/actions/runs/52352723166
(build and tests on Ubuntu and Windows, including paint and headless Avalonia), conformance
https://github.com/adam1442/kweb/actions/runs/52352723228 (kweb runs on Ubuntu and Windows, two runs identical, compare
against Chromium with the per-feature table in the step summary, matrix verified).

## Prompt 10 — Inline formatting, text shaping, line breaking, text painting

State: **partial**. Inline layout, shaping, line breaking, `::first-line`/`::first-letter` and text painting work and every
`text.*` and `inline.*` case passes; the items under "Not done" remain. Four agents worked on it: the first wrote the core
(WIP 1–5), the second fixed parity and CI (WIP 6–10), the third added what was still missing (WIP 11–13), the fourth
closed in-scope gaps (WIP 14 onwards).

**Implemented:** `src/Kweb.Layout/Inline`, `src/Kweb.Layout/Text` (UAX #14, Unicode 17.0.0), `src/Kweb.Avalonia/Text`,
text painting in `src/Kweb.Paint`; see [inline layout and text](reference/text.md). Added by the third session:
`::first-line` (ADR-0030), `ex`/`ch`/`cap`/`ic` from real fonts, `font-size-adjust` with cap-height/ch-width/ic-width,
disclosure markers and hidden content of closed `details`, `text-emphasis` painting (and the properties enabled in the
registry generator), a Chromium font metrics diagnostic in the capture, 16 cases, unit tests.

**Fourth session:** `br` scroll size; empty box of an inline without a line box; default "Details" summary;
`<center>` / `text-align: -webkit-*` block alignment; `text-emphasis` now makes room in the line; tall list markers push
content down; 13 cases and unit tests.

**Verified (CI captures and report of commit WIP 18, Linux):** 409 cases, 372 pass, the other 37 are listed in
`tests/conformance/known-gaps/kweb.txt`, no unlisted failure. `LineBreakTest.txt` 17.0.0 passes
(`LineBreakerTests`). Support matrix regenerated from that report. No `TextBlock` or `TextLayout` is used for page
text. CI: see below.

**Not done:**
- `initial-letter`, `text-wrap: pretty` (behaves as `wrap`), `hyphens: auto`, `text-emphasis-skip`, `text-orientation`,
  vertical text.
- `text-emphasis`: space left by a preceding block is not reused, floats on a moved line do not move.
- Nested `::first-line` rules on one line are not layered; `text-wrap: balance` ignores the first-line font.
- `font-size-adjust` with `from-font` or `ic-height`.
- css-text-3 white-space examples: `text.white-space.spec-*` cases and `InlineTests` cover the processing rules; they are
  not a transcription of every example of the specification.
- Decoration pixels: each line, style, thickness and underline position has at least one case, not every combination.
- Not verified: Windows text against a Windows Chromium, DPR other than the cases use, system font fallback.

**Known gaps outside this prompt:** form controls (prompt 16), tables, positioning (prompt 13), ruby,
two list cases (`lists.counter-styles` and
`lists.markers` need system fallback fonts, prompt 18).

**Known divergences:** the content of a closed `details` has no geometry (Chromium reports boxes for it);
`::first-letter` inherits from the block, not from an inline wrapping the letter. Two Blink
behaviours were copied from measurements, not from a specification: an inline gets its own box when a child inline uses
another font, and the first-letter widens the containing inline's first client rectangle.

**Decisions:** ADR-0029 (the prompt's number 0022 was taken), ADR-0030, ADR-0031.

**Next:** prompt 16 builds selection input on `PositionAt`, `RectsForRange` and `BuildWithHighlights`; prompt 18 adds bidi
reordering on the per-UTF-16 item list in `InlineItems`, `@font-face` loading and fallback fonts.

**Fixed on the way:** a face whose family and style were already loaded (for example an installed Liberation Serif and
the bundled file) was refused by the shared font collection and silently replaced by the default font; each face now has
its own collection (`TextShaperTests`). The disclosure triangle is painted as a shape, so no system fallback font changes
the height of a `summary` line; its pixels are compared only by `inline.list.disclosure`.

**CI evidence** (commit `345fdb4`, both workflows green): ci https://github.com/adam1442/kweb/actions/runs/52394649349
(build and tests on Ubuntu and Windows), conformance https://github.com/adam1442/kweb/actions/runs/52394649206 (capture
determinism, kweb runs, known-gaps gate and matrix verification on Ubuntu and Windows).

**Harness:** the Chromium capture rebuilds the layout tree after web fonts load and writes `font-metrics-chromium.txt`
(diagnostic, never compared). No expected value or tolerance was edited by hand.

**CI evidence, fourth session** (commit `f50ae0f`, both workflows green): ci
https://github.com/adam1442/kweb/actions/runs/52400950184, conformance
https://github.com/adam1442/kweb/actions/runs/52400950284.

## Prompt 11 — Flexbox (CSS Flexible Box Layout) with Chromium parity

State: **partial**. The flex layout algorithm is implemented and **every one of the 208 own flex cases matches Chromium**;
the imported WPT subset passes 34 of 34. What is not done is listed concretely under "Not done" (vertical writing modes,
insets of positioned boxes, most of the WPT suite because of missing engine features).

**Implemented** (sessions 1-3): `src/Kweb.Layout/Flex/` (`FlexAlgorithm`, `FlexResult`, `FlexIntrinsic`; method names
follow the steps of css-flexbox-1 section 9), `BlockLayout` flex entry points, `BoxTreeBuilder.FillFlex`; see
[flexbox](reference/flexbox.md), ADR-0032, ADR-0033, ADR-0034. `display: flex | inline-flex`, `flex-direction`, `flex-wrap`
(incl. `wrap-reverse`), `flex-flow`, `order`, `flex-grow`, `flex-shrink`, `flex-basis`, `flex` (keywords included),
`gap`/`row-gap`/`column-gap`, `justify-content` (incl. `space-*`, `stretch`, `safe`/`unsafe`, `left`/`right`),
`align-items`/`align-self`/`align-content`, `place-*`, first/last baseline alignment in rows **and (this session) in column
containers**, auto margins, aspect-ratio items, automatic minimum size, replaced items, scroll containers as items, flex
items as independent formatting contexts, `direction: rtl`, text in anonymous items, `visibility: collapse`, static position of
absolutely positioned children, intrinsic sizes (9.9) for floats and `inline-flex`, including multi-line column containers.

**This session (state found: CI red because the committed matrix did not match the report of commit 8d688e5):**
- Regenerated `tests/conformance/evidence/kweb-parity.json` and `docs/support-matrix/*` from the CI report (`tools/slim-report.py`,
  `matrix compute/render`; the output is byte-identical to the matrix the compare job regenerates).
- Column baselines (the WPT test `intrinsic-size/col-wrap-baseline-001` was the one known failure): implemented in
  `FlexAlgorithm.BaselineFromCrossStart`. The first attempt (first = inline-start edge, last = inline-end edge) failed 3 of the
  13 new Chromium cases; the report showed Chromium aligns the **line-left border edge for first and last baselines in both
  directions** and only packs the group at the cross-start (first) or cross-end (last) edge. Fixed and recorded in ADR-0034.
- 22 new own cases: 14 column-baseline cases (`baseline-column-*`) and 6 percentage cases for column and row containers
  (`percent-margin-column*`, `percent-min-max-*`); the percent cases need no engine change (the "percentages in column flex"
  trap of the task does not occur in current Chromium for these inputs). `tools/gen-flex-cases.py` regenerates all cases.
- Unit tests: `SpecExampleTests` now covers justify-content figures (8.2), align-items figures (8.3), stretch, auto margins and
  margin-centering (8.1), the freeze/violation loop (9.7), `order` and `wrap-reverse`; `ColumnBaselineTests`.

**Verified:**
- CI conformance run https://github.com/adam1442/kweb/actions/runs/52709674799 (commit `9f51e37`, Chromium capture, kweb on
  Ubuntu and Windows): 617 cases, 580 pass, 37 fail = exactly the 37 entries of `tests/conformance/known-gaps/kweb.txt`
  (none is a flex case); parity gate passes on both OSes. The only red step of that run was the committed matrix, regenerated
  afterwards (see "CI after the matrix" below).
- Local, SDK 11.0.101: `Kweb.Layout.Tests` 301/302 (the failing one is the Unicode line-break file test that needs the data
  CI downloads), WPT check-layout 34/34 (100 %), `Kweb.Matrix.Tests` 27/27, `matrix verify` against the CI report passes.
- The differential test (`DifferentialFlexTests` vs `NaiveFlex`, an independent implementation of section 9: 600 seeded
  random containers over direction, wrap, justify-content, align-items, align-content, gaps, order, grow/shrink/basis,
  min/max, margins, padding, border) and the invariant test over generated containers pass.
- Matrix: `css:flex*`, `order`, `gap`, `row-gap`, `column-gap`, `justify-content`, `align-*`, `place-*` are `supported`, computed
  from the report; `css:display`, `css:justify-items`, `css:justify-self` stay `partial` (grid and other layouts),
  `css:flex-line-count` and `css:display-visibility` stay `not-supported`.

**Not done (concrete):**
- `writing-mode` other than horizontal-tb: the engine has no vertical writing modes, so flex axes are only direction-aware
  (rtl). About 64 WPT flexbox tests need this (and web fonts); they are excluded in the manifest with that reason.
- Insets (`top`, `left`, `inset`, ...) of absolutely positioned children: positioning is prompt 13, only the static position
  (css-flexbox-1 4.1) is computed. This part of scope item 3 is **not** implemented.
- WPT import covers 34 of 236 tests of `css/css-flexbox` that use `check-layout-th.js`: the other 202 are excluded for what
  they use (writing modes or web fonts 64, text in fonts other than Ahem 53, replaced/form/table elements 48, scripts 30,
  positioned boxes with insets 3, no annotations 2, `flex-wrap: balance` 1, grid 1); the 95 % criterion therefore holds for the
  included set only (34/34). Reasons are per test in `tests/wpt/css-flexbox.manifest.json`.
- `flex-wrap: balance` (css-flexbox-2), fragmentation (`break-*`), vertical baselines, `contain: size` beyond zeroing the content
  size.
- Windows was compared only through kweb running on Windows against the Linux Chromium capture; no Windows Chromium run.
- Baselines of column containers were verified for horizontal-tb only, with first, last, rtl, wrap-reverse, align-self, auto margins
  and intrinsic width (14 cases); items with text in a column are covered by `baseline-column-is-start` only.

**Known divergences from the specification (Chromium wins):** `visibility: collapse` on a flex item keeps the box and its main
size; computed `flex-start`/`flex-end` serialise as `flow-start`/`flow-end`; `space-around`/`space-evenly` fall back to *safe*
center; synthesized column baselines are the line-left border edge for first and last (ADR-0034). kweb rounds each share of
free space to 1/64 independently, Blink distributes the remaining space item by item (ADR-0033): a few 1/64 px, far inside the
0.5 px tolerance.

**Decisions:** ADR-0032 (algorithm), ADR-0033 (completion, WPT subset, oracle), ADR-0034 (column baselines).

**Next (prompt 12, grid):** reuse `ConstraintSpace.ForcedHeight/ForcedWidth` and `BlockLayout.Independent` for items,
`Distribute` (`FlexAlgorithm`) for content alignment, `FlexIntrinsic` as the model for intrinsic sizing;
`BoxTreeBuilder.FillFlex` is the model for item blockification. The importer skips grid tests through the
`unsupported-display:grid` diagnostic. Whenever cases change, regenerate evidence and matrix from the CI report
(`python3 tools/slim-report.py <report.json> tests/conformance/evidence/kweb-parity.json`, then
`dotnet run --project tools/matrix -c Release -- compute --reports <report.json>` and `render`).

**CI after the matrix** (commit `6670a90`, both workflows green): ci https://github.com/adam1442/kweb/actions/runs/52710599808
(build and tests on Ubuntu and Windows including `Kweb.Matrix.Tests` against the committed evidence, `FlexTests`,
`SpecExampleTests`, `ColumnBaselineTests`, `DifferentialFlexTests`, WPT check-layout 34/34), conformance
https://github.com/adam1442/kweb/actions/runs/52710599787 (Chromium capture, kweb on both OSes, parity gate with the known-gaps
list, committed support matrix verified against the fresh report). Earlier red runs of this session were the expected results of
adding cases before regenerating the matrix (52708487819: 3 column-baseline cases showed the Chromium rule, fixed in `9f51e37`).

## Prompt 12 — CSS Grid Layout with Chromium parity

- State: `partial` (grid layout complete and Chromium-verified except subgrid; 16 WPT candidates pending; CI green on commit 37ec0b2: ci https://github.com/adam1442/kweb/actions/runs/52735378825, conformance https://github.com/adam1442/kweb/actions/runs/52735378739 incl. `committed support matrix claims no more than this report proves` on ubuntu and windows; see "Not done")

### Implemented

- `src/Kweb.Layout/Grid/` (ADR-0035): `GridModel` (typed computed values), `GridPlacement` (8.3 to 8.5: lines, spans, named lines and areas, sparse and dense auto-placement with cursor), `GridSetup` (explicit grid, `repeat()` incl. `auto-fill` / `auto-fit` collapse, implicit tracks), `GridTrackSizing` (11.4 to 11.8 and 11.5.1 in **one file**, one method per spec step), `GridAlgorithm` (column and row pass, alignment, `justify/align-*`, auto margins, baseline shims, RTL, fragments, scrollable overflow), `GridIntrinsic` (6.6 automatic minimum, intrinsic sizes of grid containers). `display: grid | inline-grid`, all `grid-*` longhands and shorthands, `gap` family and the legacy `grid-gap` aliases, `place-*`, `aspect-ratio` items, scroll containers as items.
- This session (continuation after the previous agent hit its limit): positioned children of a positioned grid container now use their grid area as containing block (9.2, ADR-0036); 10 more Chromium cases (start/end longhands, legacy gap aliases; 224 grid cases in total, generated by `tools/gen-grid-cases.py`); 3 more spec-example unit tests; `tools/wpt-import` no longer excludes a test because of unused `writing-mode` helper classes of the shared style sheet and supports `--pending=`; css-grid WPT import widened from 20 to 115 tests; `Kweb.Matrix.Tests` no longer depend on which row happens to be partial (they failed once `css:display` became supported).

### Verified

- Local (SDK 11.0.101): `Kweb.Layout.Tests` all pass except one; the one failure (`LineBreakerTests.Passes_the_Unicode_line_break_test_file`) needs `tools/fetch-testdata.sh` and passes in CI. `Kweb.Matrix.Tests` 27 of 27 pass. WPT: `css-grid WPT check-layout tests: 115 of 115 pass (100.0 %), 460 excluded` (16 of the 460 are `pending`), `css-flexbox 34 of 34`.
- CI conformance run https://github.com/adam1442/kweb/actions/runs/52734040690 (commit d46a0f0, Chromium vs kweb on ubuntu and windows): 841 cases, 803 pass, 38 fail; the only failing `grid.*` case is the listed known gap `grid.subgrid-columns`; the other 37 failures are older known gaps (ua.*, selectors.*, lists.*, paint.*) outside this prompt. `parity-gate` passed.
- Support matrix and `tests/conformance/evidence/kweb-parity.json` were regenerated from that report (statuses are computed, not edited): `display`, `grid`, `grid-template`, `grid-template-areas`, `grid-template-rows`, `grid-auto-*`, `grid-row`, `grid-column`, `grid-row-start|end`, `grid-column-start|end`, `grid-area`, `gap`, `row-gap`, `column-gap`, `grid-gap` aliases, `justify|align-items|self|content`, `place-*` are `supported`; `grid-template-columns` is `partial` only because of its `subgrid` behaviour.
- Differential test (`DifferentialGridTests`, 250 random grids against an fr-bisection reference of 11.7) found a real error during the first session (fixed).

### Not done

- **Subgrid** (`grid-template-columns | rows: subgrid`): not supported, behaves as `none`, diagnostic `KWEB2310`, listed gap `grid.subgrid-columns` (out of scope here). **Masonry**: not supported, `KWEB2311`.
- **16 WPT tests are pending** (`tests/wpt/css-grid.pending.txt`, each with its first failing assertion; reason `pending` in the manifest). Suspected causes (first failing assertion only, not diagnosed in detail): names in `span <n> <ident>` of auto-placed items (`grid-auto-placement-automatic-span-001`), negative implicit lines for positioned children (`grid-placement-negative-integer-explicit-grid-001`), positioned children in RTL with an unknown start line and nested grid containing blocks (`unknown-named-grid-line-001`, `absolute-positioning-grid-container-parent-001`), `fr` tracks with content-based minimums and `fit-content()` limits (`flex-content-resolution-*`, `grid-flex-tracks-item-with-border-001`, `grid-gutters-and-flex-content-001`, `grid-minmax-spanning-items-columns-001`), `auto-fit` / `auto-fill` with `max-width` and border-box sizes (`grid-auto-fit-columns-001`, `grid-auto-repeat-max-size-*`), min-content contribution of `fit-content` items (`grid-item-min-contribution-fit-content-001`, `grid-item-min-width-margin-box-001`), `::first-letter` of a grid container (`grid-container-ignores-first-letter-001`), baseline alignment in the column axis (`grid-baseline-004`). The matching Chromium cases of the own suite pass, so these are divergences of unusual inputs, not of the common ones. 374 tests that were excluded before are still excluded for real reasons (vertical writing modes, scripts, replaced elements, masonry, insets).
- Vertical writing modes, column re-resolution when an item's inline size depends on its row (11.1 steps 3 and 4), column-axis baseline alignment, fragmentation; insets of positioned children (prompt 13). `getComputedStyle` of `grid-template-*` returns the specified value, not used px.

### Known divergences

- Only those listed above and in `tests/conformance/known-gaps/kweb.txt` (`grid.subgrid-columns`).

### Decisions

- ADR-0035 (grid algorithm and parity decisions), ADR-0036 (grid area as containing block, WPT import and pending list).

### Next prompt's prerequisites

- Prompt 13 (positioning) must apply insets to positioned children of grid containers on top of `GridAlgorithm.PositionedChild` (grid area as containing block is done, offsets are not) and remove the `unsupported-position` diagnostic for them.
- Run `python3 tools/gen-grid-cases.py` after editing cases, regenerate the evidence and matrix from the CI report (`tools/slim-report.py`, `tools/matrix`), and keep `tests/wpt/css-grid.pending.txt` in sync with the importer.
- Manual checks of this prompt: `docs/MANUAL_CHECKS.md`, section "Grid (prompt 12)".
