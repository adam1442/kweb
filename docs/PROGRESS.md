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

- State: `not-started`
- Depends on: 01

## Prompt 03 — Kweb.Syntax: error-tolerant HTML5 tokenizer and tree builder

- State: `not-started`
- Depends on: 01

## Prompt 04 — Kweb.Syntax: CSS tokenizer, parser, selectors, at-rules

- State: `not-started`
- Depends on: 01

## Prompt 05 — Kweb.Dom: DOM, selector matching, event dispatch

- State: `not-started`
- Depends on: 03, 04

## Prompt 06 — Kweb.Style: property registry, values, cascade, computed style

- State: `not-started`
- Depends on: 04, 05

## Prompt 07 — UA stylesheet, pseudo-classes/elements, counters, media/supports/container queries

- State: `not-started`
- Depends on: 06

## Prompt 08 — Kweb.Layout: box tree, LayoutUnit, block layout, floats

- State: `not-started`
- Depends on: 07

## Prompt 09 — Kweb.Paint, Kweb.Avalonia host and headless runner — first Chromium parity

- State: `not-started`
- Depends on: 02, 08

## Prompt 10 — Inline formatting, text shaping, line breaking, text painting

- State: `not-started`
- Depends on: 09

## Prompt 11 — Flexbox (CSS Flexible Box Layout) with Chromium parity

- State: `not-started`
- Depends on: 10

## Prompt 12 — CSS Grid Layout with Chromium parity

- State: `not-started`
- Depends on: 11

## Prompt 13 — Positioning, stacking, overflow and scrolling

- State: `not-started`
- Depends on: 12

## Prompt 14 — Table layout (fixed and auto) with Chromium parity

- State: `not-started`
- Depends on: 13

## Prompt 15 — Transforms, transitions, animations, filters, clip-path, masks

- State: `not-started`
- Depends on: 13

## Prompt 16 — Input pipeline, focus, forms and form controls

- State: `not-started`
- Depends on: 13

## Prompt 17 — Images, backgrounds, object-fit, SVG

- State: `not-started`
- Depends on: 13

## Prompt 18 — Fonts, bidi, RTL and complete Persian text support

- State: `not-started`
- Depends on: 16

## Prompt 19 — Compiler, MSBuild package, source generator, typed element ids, code-behind

- State: `not-started`
- Depends on: 18

## Prompt 20 — Components, data binding, control flow, testing helpers

- State: `not-started`
- Depends on: 19

## Prompt 21 — Out-of-process previewer, protocol and hot reload

- State: `not-started`
- Depends on: 20

## Prompt 22 — Language server core: protocol, workspace, diagnostics, formatting, packaging

- State: `not-started`
- Depends on: 04, 03, 20

## Prompt 23 — Language server intelligence: completion, hover, navigation, rename, semantic tokens

- State: `not-started`
- Depends on: 22

## Prompt 24 — dotnet new templates, NuGet packages, CLI, release pipeline

- State: `not-started`
- Depends on: 21, 23

## Prompt 25 — Complete documentation site and fully computed support matrix

- State: `not-started`
- Depends on: 24

## Prompt 26 — Hardening: accessibility, performance budgets, fuzzing, AOT, cross-platform CI

- State: `not-started`
- Depends on: 25

## Prompt 27 — Kekenik-Code: reconnaissance, integration design, kweb language plugin

- State: `not-started`
- Depends on: 23, 24

## Prompt 28 — Kekenik-Code: new kweb project, project model, build errors, run

- State: `not-started`
- Depends on: 27

## Prompt 29 — Kekenik-Code: kweb language server profile — completion, diagnostics, semantic highlighting

- State: `not-started`
- Depends on: 28

## Prompt 30 — Kekenik-Code: real-time kweb live preview, inspector and design surface

- State: `not-started`
- Depends on: 29, 21

## Prompt 31 — Kekenik-Code: debugging, run-time hot reload, polish, Windows release checklist

- State: `not-started`
- Depends on: 30

## Audit (prompt 99) — Reusable audit: verify PROGRESS.md against reality, finish partials, refresh support matrix

- State: `not-started`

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
