# ADR-0004: Own CSS layout engine; Avalonia FlexPanel/Grid not used for CSS

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

kweb must lay out CSS exactly like Chromium (SPEC §4). Avalonia 12.2 added a `FlexPanel` (moved from Avalonia.Labs into the main repository). It could be wrapped as the flex implementation.

## Decision

`Kweb.Style` and `Kweb.Layout` implement CSS layout (block, inline, flex, grid, table, positioned, scroll) following the specification algorithms. Avalonia panels are not used to lay out CSS boxes. Avalonia is used for windowing, rendering, input, text shaping and accessibility only.

## Justification

Facts checked: (1) The Avalonia 12.2 release notes say FlexPanel "brings the CSS flexbox layout model to Avalonia" and that it moved into the main repository (PR #20263). (2) In Avalonia.Labs issue #103 (FlexPanel vs TextTrimming/TextWrapping, closed as not planned) a contributor wrote that the behaviour is by design because the "Avalonia/WPF layout system doesn't provide enough information to implement layout precisely like in the CSS flexbox specification", and that children shrink in proportion to their requested width. **Correction to SPEC §2/ARCHITECTURE §3:** that statement is by a contributor, not a maintainer; the issue was closed by a maintainer without a statement. (3) CSS sizing depends on min-content/max-content/fit-content, percentage resolution against indefinite sizes, margin collapsing and baseline alignment (css-sizing-3, css-flexbox-1), which a measure/arrange panel contract with a single desired size cannot express in general (this is a design argument; no benchmark was run in prompt 01 and it will be demonstrated by conformance cases).

## Alternatives considered

- Wrapping Avalonia panels: visible divergences that cannot be fixed from outside.
- Porting Blink LayoutNG: licence obligations and size.

## Consequences

Conformance cases for flex must stay the arbiter: if a future Avalonia panel passes them, this ADR can be revisited.

## Sources

- <https://avaloniaui.net/blog/release-12-2> — FlexPanel in core, "brings the CSS flexbox layout model" (retrieved 2026-12-27)
- <https://github.com/AvaloniaUI/Avalonia.Labs/issues/103> — contributor comment on layout-system limits; closed as not planned (retrieved 2026-12-27)
- <https://www.w3.org/TR/css-flexbox-1/> — flex layout algorithm (retrieved 2026-12-27)
- <https://www.w3.org/TR/css-sizing-3/> — intrinsic sizing (retrieved 2026-12-27)
