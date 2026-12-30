# ADR-0035: CSS Grid layout algorithm and its Chromium parity decisions

- **Status:** Accepted
- **Date:** 2026-12-30

## Context

Prompt 12 adds `display: grid | inline-grid` (css-grid-1 and the common parts of css-grid-2) with Chromium as the reference.
The prompt names the track sizing algorithm "section 12"; the current Working Draft numbers the same steps 11.x (the 2020
Candidate Recommendation used 12.x). Code comments use the 11.x numbers.

## Decision

- Grid lives in `src/Kweb.Layout/Grid/`: `GridModel` (typed parsing of the computed values), `GridPlacement` (8.3 to 8.5),
  `GridTrackSizing` (11.4 to 11.8 and 11.5.1 in **one file**, one method per step), `GridSetup` (explicit grid, repeat()
  counts, implicit tracks, auto-fit collapse), `GridAlgorithm` (11.1 column/row passes, alignment, fragments),
  `GridIntrinsic` (item contributions and intrinsic widths of containers).
- Grid items are blockified and are formatting-context roots (`LayoutStyle.IsGridItem`); runs of text become anonymous items.
- Track sizes are computed in `double` and rounded to 1/64 px when positions are made (Blink uses LayoutUnit).
- The row pass uses the final column areas; baseline alignment is implemented as "shims" (11.5 step 1) for the row axis.
- Percentage rows of a container with an indefinite height behave as auto in the first pass and resolve in a second pass
  against the container's height (WPT `grid-percentage-rows-indefinite-height-002`/`auto-rows-indefinite-height-003`).
- `subgrid` and `masonry` are not supported: the value behaves as `none` and the layout reports `KWEB2310` (subgrid) or
  `KWEB2311` (masonry) as a layout diagnostic; `grid.subgrid-columns` is a listed known gap.
- Insets of absolutely positioned children belong to prompt 13; only the static position (a sole item in the content box,
  aligned by `justify-self`/`align-self`) is implemented.
- The WPT importer excludes `display: grid-lanes` tests (masonry) and canvas/object/embed tests (replaced elements).

## Justification

The algorithm follows the text of the specification; the unit test `DifferentialGridTests` compares the column sizes of 250
random grids with an independent reference that finds the size of an `fr` by bisection, and it found a real error during this
work (items in a flexible track with a fixed minimum must not raise its base size, 11.5 step 4 affects only tracks with an
intrinsic minimum). Chromium parity is established only by `tests/conformance/cases/grid`.

## Alternatives considered

- Avalonia `Grid`: cannot express CSS intrinsic sizing (ADR-0004).
- Row sizing before column sizing, or a third pass for aspect-ratio items: not implemented (see PROGRESS, "Not done").

## Consequences

Items whose block size depends on the row (aspect-ratio children, wrapped column flex) are measured with their stretched width
but the column re-resolution of 11.1 steps 3 and 4 is not done. Writing modes other than horizontal-tb are not supported.

## Sources

- https://www.w3.org/TR/css-grid-1/ — sections 6, 7, 8, 11 (track sizing, 11.5.1 distribution), 10 alignment (retrieved 2026-12-30)
- https://www.w3.org/TR/css-align-3/ — self and content alignment keywords, fallback alignments (retrieved 2026-12-30)
- https://github.com/web-platform-tests/wpt/tree/5967c3ce7f835c31e52b70f2e44d758095873353/css/css-grid — imported tests (retrieved 2026-12-30)
