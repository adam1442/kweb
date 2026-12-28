# ADR-0025: User agent style sheet, Chromium differences and the state/generated-content contract

- **Status:** Accepted
- **Date:** 2026-12-28 (repository clock)

## Context

Prompt 07 asks for the WHATWG rendering rules adjusted to Chromium's real defaults. It names this file
`0019-ua-stylesheet-chromium-differences.md`, but number 0019 was already taken by the conformance harness, so it is 0025.

## Decision

1. `src/Kweb.Style/ua/html.css` follows the HTML Rendering section, and Chromium 161.0.8219.4 computed values decide where
   they differ. Chromium's own style sheet was not copied; every adjustment is checked by a case in `tests/conformance/cases`.
2. `ua/counter-styles.css` holds the predefined styles of CSS Counter Styles 3. The Chinese and Ethiopic styles are
   algorithms (`Pseudo/CounterStyles.Algorithmic.cs`).
3. Where Chromium goes beyond the specification and parity is cheap, kweb follows Chromium: `hebrew` has a zero, `armenian`
   extends to 99999999 with U+0302, `square` is U+25A0, `q` has no `quotes` rule of its own, radio and checkbox inputs have no background.
4. The host sets `:hover` and `:active` on the element **and all its ancestors** (Selectors 4). `SetState` does not propagate.
5. Generated text is compared with Chromium through the DevTools `DOMSnapshot` protocol, because computed style does not
   expose counter values.
6. Container sizes reach `cq*` units through `IContainerQueryEvaluator.GetContainerSize`; layout (prompts 08/11) implements it
   and calls `InvalidateContainerQueries`. A layout/style loop is avoided there by size containment: a query container's
   queried size may not depend on its descendants (CSS Containment 3).

## Chromium differences that remain

Each is listed per value in `tests/conformance/expected-chromium/known-differences.txt`.

| Difference | Reason |
|---|---|
| `pre`, `code`, `kbd`, `samp`, `tt`, `listing`, `plaintext`, `xmp` font size 16px instead of 13px | no `font-size` keyword tracking for `monospace` yet |
| `center`, `caption` `text-align` | Chromium's non-standard `-webkit-center` |
| `:optional` on `button` | the HTML Standard lists only input, select and textarea |
| `:placeholder-shown` never set by the engine | needs the control value state (prompt 16) |
| computed `content` keeps `attr()` and `normal` | Chromium substitutes `attr()` and reports `none` for `::before`/`::after`; the generated text is equal |
| Korean and Chinese counter styles beyond ±9999 | the specification limits the range; Chromium 161 extends it |
| `::marker` `display` not compared | `display` does not apply to `::marker`; Chromium reports a layout-internal value |

Not modelled: `disclosure-closed` uses the left-to-right triangle in right-to-left text; language dependent `quotes: auto`
(always English); `::-webkit-*` internal pseudo-elements of form controls (prompt 16); `:fullscreen`, `:modal`,
`:popover-open` parse but never match; `@container style()` is parsed but never true (partial).

## Alternatives considered

- Copy Chromium's `html.css`: rejected, it uses many internal `-webkit-` features and would not be derived from the standard.
- Compare generated content by screenshot: rejected until painting exists (prompts 09/10).

## Sources

- https://html.spec.whatwg.org/multipage/rendering.html — default rules (retrieved 2026-12-28)
- https://html.spec.whatwg.org/multipage/acknowledgements.html — CC BY 4.0, BSD 3-Clause for source code (retrieved 2026-12-28)
- https://www.w3.org/TR/css-counter-styles-3/ — predefined and algorithmic counter styles
- https://www.w3.org/copyright/software-license-2023/ — W3C licence text (retrieved 2026-12-28)
- https://drafts.csswg.org/css-lists-3/ — counter instantiation and inheritance
- https://drafts.csswg.org/selectors-4/ — user action pseudo-classes
- https://chromedevtools.github.io/devtools-protocol/tot/DOMSnapshot/ — `captureSnapshot`
