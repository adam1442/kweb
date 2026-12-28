# ADR-0026: Layout units, rounding, scrollbars and margin reporting

- **Status:** Accepted
- **Date:** 2026-12-28

## Context

Box geometry must equal Chromium's (ADR-0007, ADR-0011). Prompt 08 named this file 0020, but 0020 is already taken, so it is 0026.

## Decision

1. `LayoutUnit` is int32 in 1/64 px with saturating arithmetic. Conversion from floating point **truncates toward zero**; `Round` rounds half up; `Floor`/`Ceiling` as usual; multiplication and division truncate.
2. Percentages are resolved as `(float)basis * percent / 100` and then truncated.
3. `offset*`, `client*` use Blink's snapping: `round(fraction(location) + size) - round(fraction(location))`, never collapsing a size above 4/64 px to 0.
4. Scrollbar thickness is `LayoutOptions.ScrollbarWidth`, **default 0** (overlay), because the conformance reference reports no scrollbar space. Classic widths are a host setting; a scrollbar never enlarges a specified width or height.
5. Margins: only `auto` margins report a resolved used value; over-constrained margins report what was specified.

## Justification

Items 1-3 follow Blink's sources. Items 4-5 were observed in the Chromium captures of the `layout-block` cases (e.g. `overflow-scroll` has `clientWidth` equal to `width`; `direction-rtl` reports `margin-left: 0px` for an over-constrained margin). The checked-in expectations are `tests/conformance/expected-layout/layout-block.json`.

## Alternatives considered

- `double` layout: drifts from Chromium's grid.
- Rounding instead of truncating: differs for thirds (33.3333% of 240).
- Default 15 px scrollbar: failed against the captures. A case with classic scrollbars cannot be verified by the current harness.

## Consequences

Classic-scrollbar geometry (Windows desktop) is unit tested only, not verified against a browser.

## Sources

- https://raw.githubusercontent.com/chromium/chromium/main/third_party/blink/renderer/platform/geometry/layout_unit.h — storage, saturation, Round/Floor/Ceil, snapping (retrieved 2026-12-28)
- https://raw.githubusercontent.com/chromium/chromium/main/third_party/blink/renderer/platform/geometry/length_functions.cc — percentage resolution (retrieved 2026-12-28)
- https://www.w3.org/TR/CSS22/box.html#collapsing-margins and https://www.w3.org/TR/CSS22/visuren.html#floats — algorithms
- https://drafts.csswg.org/css-sizing-4/#aspect-ratio — size transfers and automatic minimum
