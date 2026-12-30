# ADR-0034: Baseline alignment in the cross axis of column flex containers

- **Status:** Accepted
- **Date:** 2026-12-30

## Context

`align-items: baseline | last baseline` (and `align-self`) in a `flex-direction: column` container were laid out as `flex-start`.
The imported WPT test `css/css-flexbox/intrinsic-size/col-wrap-baseline-001` (known failure of ADR-0033) expects that
baseline-aligned column items share a line whose cross size includes how far the alignment shifts them (50px, not 30px).

## Decision

1. In a column container (horizontal writing mode) the cross axis is the inline axis of the items; an inline axis has no
   baselines, so one is synthesized from the border box of the item (css-align-3 section 9.1: "grid and flex items
   synthesize from their border edges"). **Chromium uses the line-left border edge for first and last baselines alike, with
   `direction: ltr` and `rtl`, with and without `wrap-reverse`.** This was not guessed: the first implementation (first =
   inline-start edge, last = inline-end edge) failed three of the new cases in the compare job of CI run
   https://github.com/adam1442/kweb/actions/runs/52708487819 (`flex.baseline-column-margins-last-baseline`: Chromium puts
   the left edges of all items at x = 185, kweb had the right edges aligned; the same for `rtl` first and `wrap-reverse` last).
2. A first baseline packs the baseline-sharing group against the cross-start edge of the line, a last baseline against the
   cross-end edge (the fallback alignments `safe self-start` / `safe self-end` of css-align-3 4.2). The cross-start edge is
   the physical right edge for `wrap-reverse` or for `rtl` without it. One rule in `FlexAlgorithm.BaselineFromCrossStart`.
3. The line cross size is computed as for rows (section 9.4 step 8: the largest distance before the shared baseline plus the
   largest distance after it), so the intrinsic width of a wrapping column container follows from it.
4. Items with auto cross margins are not baseline aligned (as in rows). The container's own baseline is unchanged.

## Justification

The WPT test is satisfied (34 of 34 included WPT tests pass) and the 13 other `flex.baseline-column-*` cases (left margins,
different widths, `rtl`, `wrap-reverse`, `align-self`, auto margins, intrinsic width) match Chromium.

## Alternatives considered

- Keeping start alignment: fails the WPT test and ignores the margins of the items.
- Synthesizing from the margin box: contradicts the quoted sentence of css-align-3.
- First = inline-start edge, last = inline-end edge: tried first, rejected by the Chromium comparison (see Decision 1).

## Consequences

Vertical writing modes are not supported by the engine, so only the horizontal-tb rule exists.

## Sources

- https://www.w3.org/TR/css-align-3/#baseline-export (section 9.1, read 2026-12-30)
- https://github.com/web-platform-tests/wpt/blob/5967c3ce7f835c31e52b70f2e44d758095873353/css/css-flexbox/intrinsic-size/col-wrap-baseline-001.html (retrieved 2026-12-30)
