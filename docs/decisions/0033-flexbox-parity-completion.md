# ADR-0033: Flexbox completion: independent formatting context, column-wrap intrinsic width, WPT subset, oracle

- **Status:** Accepted
- **Date:** 2026-12-30

## Context

ADR-0032 describes the algorithm. Its follow-up (second session of prompt 11) had to close what the first session left
open: the differential test, the section 9 examples, the size of the imported WPT subset (18 of 236 tests) and the
intrinsic width of multi-line column containers. Importing more WPT tests found three engine defects.

## Decision

- **Flex items establish an independent formatting context** (css-flexbox-1 section 4): `LayoutStyle.IsFlexItem` is set by
  `BoxTreeBuilder.FlexItem` and makes `BlockLayout.IsFormattingContext` true, so margins of the children of an item no
  longer collapse through the item (WPT `flexitem-no-margin-collapsing`, `text-as-flexitem-size-001`).
- **Multi-line column containers** compute their intrinsic width as Chromium does
  (`FlexLayoutAlgorithm::ComputeMinMaxSizeOfMultilineColumnContainer`): min-content is the largest min-content
  contribution of an item (with margins); max-content is the sum of the line cross sizes plus the gaps between the lines,
  where the lines are built with every item as wide as its max-content contribution (percentages are indefinite) inside the
  height, or max-height, of the container (`FlexAlgorithm.SumOfLineCrossSizes`, `FlexIntrinsic.ColumnWrapWidth`). A
  single-line column container keeps the maximum of the contributions.
- **Aspect ratio of items**: the author's ratio applies to the box named by `box-sizing`, the natural ratio of a replaced
  element to its content box (`FlexAlgorithm.RatioStyle`); a transferred border-box size is floored at the border and
  padding. The base size of a column item with a ratio does not take the automatic minimum height (content size) into
  account, it comes from the ratio (min-height auto is applied as the used minimum size afterwards).
- **WPT import** (`tools/wpt-import`): local style sheets are inlined (`support/flexbox.css`, `/fonts/ahem.css`), text is
  measured by `AhemTextShaper` (a simulation of Ahem whose metrics were read from `fonts/Ahem.ttf` of the pinned checkout:
  1000 units per em, ascent 800, descent 200, advance 1000, x-height and cap height 800) and a test with text is only
  imported when it asks for Ahem. A test that positions a box **and** sets insets is excluded for that reason (insets are
  prompt 13), nothing is excluded for its result. The reviewed manifest is `tests/wpt/css-flexbox.manifest.json`, written
  by the importer; tests that fail are listed in `tests/wpt/css-flexbox.known-failures.json` and must keep failing until
  they are removed from it; `WptCheckLayoutTests.Flexbox_pass_rate` prints the rate and requires at least 95 %.
- **Oracle**: `tests/Kweb.Layout.Tests/Flex/NaiveFlex.cs` implements section 9 again with plain doubles in flex coordinates and
  shares no code with the engine; `DifferentialFlexTests` compares 600 seeded random containers (direction, wrap,
  justify-content, align-items, align-content, gaps, order, grow/shrink/basis, min/max, margins, padding, border).

## Justification

- Chromium's behaviour for column-wrap was read in the Blink source (see Sources) instead of guessed; the WPT tests
  `intrinsic-size/col-wrap-*` encode the same result and pass.
- Blink distributes free space in reverse item order with `LayoutUnit::FromDoubleRound` on the share of the *remaining* free
  space (`LineFlexer`), so the shares add up to the free space exactly. kweb rounds each share independently
  (`Math.Round` to 1/64); the sums can differ by a few 1/64 px. That is far inside the 0.5 px tolerance of the comparison
  and is **not** changed here (documented divergence).
- The differential test failed first because of a defect of the oracle (margins of reversed axes); fixing the oracle, not
  the tolerance, made it pass: 0.1 px tolerance, 450 or more compared cases required.

## Alternatives considered

- Marking `Display = "flow-root"` on items instead of a flag: rejected, it would change the computed `display` seen by scripts.
- Vendoring `support/flexbox.css` next to the tests: rejected, one inlined copy per test keeps each file self-contained.
- Guessing the cross-axis baseline of column containers from the WPT test: rejected, the test cannot tell the two possible
  edges apart; the feature stays unimplemented and the test is a recorded known failure.

## Consequences

- 34 imported css-flexbox tests (33 pass; the 34th passes since ADR-0034); 202 are excluded with a reason each. Writing modes (about 95 tests), replaced and
  form elements (about 48), scripted tests and text in other fonts remain out of reach until those features exist.
- `align-items: baseline` in the cross axis of column containers was not implemented when this ADR was written; see ADR-0034.

## Sources

- https://www.w3.org/TR/css-flexbox-1/ — section 4 (items establish independent formatting contexts), 7.1.1 (flex keywords), the two examples of "Flex Lines" used in `SpecExampleTests` (retrieved 2026-12-30)
- https://raw.githubusercontent.com/chromium/chromium/main/third_party/blink/renderer/core/layout/flex/flex_layout_algorithm.cc — `ComputeMinMaxSizesOfMultilineColumnContainer`, `PlaceFlexItems(kColumnWrapIntrinsicSize)` (retrieved 2026-12-30)
- https://raw.githubusercontent.com/chromium/chromium/main/third_party/blink/renderer/core/layout/flex/line_flexer.cc — free space distribution and `FromDoubleRound` (retrieved 2026-12-30)
- https://github.com/web-platform-tests/wpt (commit 5967c3ce7f835c31e52b70f2e44d758095873353) — `css/css-flexbox`, `fonts/Ahem.ttf` (retrieved 2026-12-30)
