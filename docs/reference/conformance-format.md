# Conformance case and result format

Schemas: [`case.schema.json`](../../tests/conformance/schema/case.schema.json), [`result.schema.json`](../../tests/conformance/schema/result.schema.json). Both are validated in CI (`node validate.mjs`).

## Case file

One self-contained HTML file below `tests/conformance/cases/`. Fonts are referenced with a relative `@font-face` (for example `../../fonts/NotoSans-Regular.ttf`). The file carries one metadata block:

```html
<script type="application/json" id="kweb-case"> { ... } </script>
```

| field | meaning |
|---|---|
| `id` | unique, `[a-z0-9._-]`, also the artefact file name |
| `kind` | `layout`, `style`, `paint` or `mixed` |
| `features[]` | feature ids such as `css:display`, `html:div`; `id#behaviour` names a documented behaviour (see [conformance guide](../guide/conformance.md)) |
| `viewport` | `{w, h, dpr}` |
| `probes[]` | CSS selectors; every match is measured |
| `styles[]` | computed properties compared as normalised strings |
| `tolerance` | optional `{boxPx, pixelFraction, channelDelta, reason, adr}`; looser than SPEC §4 needs `adr` |
| `wpt` | `null` or `{path, commit}` of the web-platform-tests origin |
| `animations` | `true` leaves animations/transitions running (default: frozen) |
| `actions[]` | `{type: hover\|focus\|click\|mousedown\|type, selector, text?}`, performed after load with Playwright's mouse/keyboard APIs |
| `generated` | `true` also captures the text of `::before`, `::after`, `::marker` of each probed element (CDP `DOMSnapshot.captureSnapshot`) into `generated[]` of the result |
| `pseudo[]` | pseudo-elements whose computed `styles` are captured when `generated` is true |
| `expectedFailure` | `{reason, issue}`: SPEC §6 known gap; fails the build if it passes |
| `title` | optional description |

## Result file

`<id>.json` + `<id>.png` per case and engine. Top level: `schema` (1), `caseId`, `engine {name, version, driver}`, `viewport`, `case` (verbatim metadata), `document {scrollWidth, scrollHeight}`, `probes[]`, `screenshot {file, width, height}`.

Each probe lists `elements[]` (all matches, document order): `tag`, `hasBox` (false for `display:none`/`contents`), `rect` (border box, `getBoundingClientRect`), `clientRects[]`, `offset`/`client`/`scroll` metrics, `styles` (requested computed values) and `textFragments[]` (per line fragment of each descendant text node, built from `Range` rects; text is trimmed and the rect covers non-white-space glyph boxes). Numbers are rounded to 4 decimals. Fragments are split vertically only; vertical writing modes and bidi reordering need a later extension.

## Comparer report

`report.json` (written by `Kweb.Conformance.Compare`): `schema`, `generatedAt`, `mode` (`parity|strict`), `reference`/`candidate` engines, `summary` and `cases[]` with `id`, `features`, `verdict` (`pass|fail|expected-failure|unexpected-pass`), `tolerance`, `findings[]` (category `box|style|text|structure|pixels|tolerance|missing`), per-probe deltas and pixel statistics. `tools/matrix` reads `candidate.name`, `generatedAt`, `cases[].id|verdict|features`. Exit codes: 0 no regression, 1 regression or unexpected pass, 2 input error.

## Checked-in Chromium expectations

`tests/conformance/expected-chromium/<caseId>.json` is the capture reduced by `tools/extract-chromium-styles.py` (prefixes
`ua. selectors. conditional. lists.`). `Kweb.Style.Tests` compares kweb with these files without a browser; the
`chromium-capture` CI job regenerates them and fails on any difference, so they cannot be edited by hand. Every accepted
kweb/Chromium difference is one line with a reason in `known-differences.txt`; an entry that no longer differs fails the test.

## Checked-in layout expectations

`tests/conformance/expected-layout/layout-block.json` holds Chromium `document` and `probes` (without `textFragments`) of the `layout-block` cases; see [layout](layout.md). The conformance workflow fails when it differs from a fresh capture.
