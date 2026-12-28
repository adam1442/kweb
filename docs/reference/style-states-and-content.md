# Style states, generated content, counters and conditional rules

Reference for `Kweb.Style` (prompt 07). Nothing here is painted or laid out yet (prompts 08–10), and no feature is marked
`supported` in the matrix until kweb runs the conformance cases (prompt 09).

## User agent style sheet

`ua/html.css` is applied by default (`StyleEngineOptions.UserAgentStyleSheet`). Differences from Chromium:
[ADR-0025](../decisions/0025-ua-stylesheet-chromium-differences.md).

## Pseudo-classes and the host contract

The host sets flags with `Element.SetState`; the next recalculation picks them up.

| Pseudo-class | Source |
|---|---|
| `:hover`, `:active` | flags; **the host sets them on the element and all its ancestors** |
| `:focus`, `:focus-within` | flag on one element; the document maintains `:focus-within` |
| `:focus-visible`, `:target`, `:valid`, `:invalid`, `:user-valid`, `:user-invalid`, `:in-range`, `:out-of-range`, `:placeholder-shown` | flags set by the host (not computed by kweb) |
| `:checked` | `checked`/`selected` attribute, or `SetChecked` |
| `:indeterminate` | flag, `<progress>` without `value`, radio group with no checked button |
| `:disabled`, `:enabled`, `:required`, `:optional`, `:read-only`, `:read-write`, `:default`, `:open`, `:lang()`, `:dir()` | the document |
| `:link`, `:any-link` | links with `href`; `:visited` never matches |
| `:fullscreen`, `:modal`, `:popover-open` | parsed, never match; `@supports selector()` answers false |

## Pseudo-elements and generated content

`StyleEngine.GetPseudoStyle(element, kind)` returns the style of `::before`, `::after`, `::marker`, `::first-line`,
`::first-letter`, `::placeholder`, `::selection`, `::backdrop` or `::file-selector-button`, or null when no rule targets it.
`GetGeneratedBox(element, kind)` is the hand-off to layout for `::before`, `::after` and `::marker`: resolved text and image
parts, the alternative text and the style. `content` supports strings, `attr()`, `counter()`, `counters()`, the quote
keywords, `url()`, `none`, `normal` and `/ "alt"`.

## Counters and lists

`counter-reset`, `counter-increment`, `counter-set`, the implicit `list-item` counter, `<ol start reversed>`, `<li value>`,
`type` attributes, `list-style-type`, `list-style-position`, `@counter-style` (all systems, `negative`, `prefix`, `suffix`,
`range`, `pad`, `fallback`; image symbols are not supported) and the predefined styles including `persian` (Extended
Arabic-Indic digits, verified against Chromium) and `arabic-indic`. `reversed()` in `counter-reset` is not implemented.

## Media queries

`StyleEngineOptions.Media` is a `MediaEnvironment` supplied by the host; `SetMediaEnvironment` re-collects rules only when a
feature used by a condition changed. Supported: size, `aspect-ratio`, `orientation`, `resolution`, `color`, `color-gamut`,
`prefers-color-scheme`, `prefers-reduced-motion`, `prefers-contrast`, `forced-colors`, `hover`, `pointer`, `any-hover`,
`any-pointer`, `update`, `display-mode`, `scripting`, range syntax and `and`/`or`/`not`. The Avalonia host that fills the
environment does not exist yet (prompt 09).

## `@supports`, `@container`, `@import`

- `@supports` answers from kweb's registry: a property that is not supported is false. `selector()` is true only for
  selectors kweb implements. `font-tech()` and `font-format()` are false.
- `@container` size queries and `cq*` units need an `IContainerQueryEvaluator` (implemented by layout, prompts 08/11):
  `Evaluate` decides a query, `GetContainerSize` supplies the size for units, `InvalidateContainerQueries` follows a resize.
  Without an evaluator container rules never apply and `cq*` uses the small viewport. `style()` queries are **partial**: parsed, never true.
- `@import` (with `layer`, `supports()` and media conditions) loads text through `IStyleResourceLoader`; see `KWEB2106`/`2107`.
- `@font-face`, `@keyframes`, `@property`, `@counter-style` are registered in `StyleEngine.Registered` / the property registry
  for later prompts.
