# ADR-0034: Baseline alignment in the cross axis of column flex containers

- **Status:** Accepted (the first/last choice is proven by Chromium only through the cases listed below; see Consequences)
- **Date:** 2026-12-30

## Context

`align-items: baseline | last baseline` (and `align-self`) in a `flex-direction: column` container were laid out as `flex-start`.
The imported WPT test `css/css-flexbox/intrinsic-size/col-wrap-baseline-001` (known failure of ADR-0033) expects that
baseline-aligned column items share a line whose cross size includes how far the alignment shifts them (50px, not 30px).

## Decision

1. In a column container (horizontal writing mode) the cross axis is the inline axis of the items; an inline axis has no
   baselines, so the alignment baseline is synthesized from the border box of the item (css-align-3 section 9.1: "grid and
   flex items synthesize from their border edges"). First baseline = inline-start border edge, last baseline = inline-end
   border edge. `wrap-reverse` swaps cross-start and cross-end, `direction: rtl` swaps inline-start and inline-end; both
   are handled by one rule in `FlexAlgorithm.BaselineFromCrossStart`.
2. The same line-size computation as for rows is used (section 9.4 step 8: the largest distance above the shared baseline
   plus the largest distance below it), so the intrinsic width of a wrapping column container follows from it.
3. Items with auto cross margins are not baseline aligned (as in rows). The container's own baseline is unchanged (it is
   the first/last item's block-axis baseline).

## Justification

The WPT test is satisfied (34 of 34 included WPT tests pass in the unit-test host). Its numbers cannot tell the start-edge
from the end-edge choice because the items have equal widths, so the conformance cases `flex.baseline-column-*` use items
of different widths and margins, for first and last baselines, `wrap-reverse`, `rtl`, `align-self`, auto margins and the
intrinsic width. If Chromium disagrees on any of them the cases fail in the compare job and the rule is corrected there.

## Alternatives considered

- Keeping start alignment: fails the WPT test and ignores the margins of the items.
- Synthesizing from the margin box: contradicts the quoted sentence of css-align-3.

## Consequences

Cases that fail in CI are listed in `docs/PROGRESS.md` (prompt 11) with the observed values; they stay `partial` in the matrix.

## Sources

- https://www.w3.org/TR/css-align-3/#baseline-export (section 9.1, read 2026-12-30)
- https://github.com/web-platform-tests/wpt/blob/5967c3ce7f835c31e52b70f2e44d758095873353/css/css-flexbox/intrinsic-size/col-wrap-baseline-001.html (retrieved 2026-12-30)
