# ADR-0032: Flexbox layout (css-flexbox-1 section 9) inside the block layout engine

- **Status:** Accepted
- **Date:** 2026-12-28

## Context

Prompt 11 adds `display: flex | inline-flex` to the own layout engine (ADR-0004), with Chromium as the reference
(SPEC §4). The engine had one entry point per box (`BlockLayout.Contents`), cached width-only intrinsic sizes
(`Sizing.Intrinsic`) and no way to force the size of a child.

## Decision

- `src/Kweb.Layout/Flex/FlexAlgorithm.cs` implements section 9 of css-flexbox-1 step by step; the methods carry the
  names of the steps (`DetermineFlexBaseSizeAndHypotheticalMainSize`, `CollectFlexItemsIntoFlexLines`,
  `ResolveFlexibleLengths`, `DetermineHypotheticalCrossSize`, `CalculateCrossSizeOfEachFlexLine`, `AlignLines`,
  `MainAxisAlignment`, `CrossAxisAlignment`). All sizes are border-box `LayoutUnit`s; positions are computed in
  flex-start to flex-end order and made physical at the end (row reversal, `direction: rtl`, `wrap-reverse`).
- `BlockLayout.Contents` hands flex containers to the algorithm. A flex item is laid out through
  `BlockLayout.Independent`; the parent can force the border-box height (`ConstraintSpace.ForcedHeight`, counts as
  definite for percentage children) and, for replaced boxes, the width (`ForcedWidth`).
- The box tree builder blockifies the children of a flex container, wraps contiguous text in anonymous items, drops
  white-space-only runs, neutralises floats and keeps positioned children as children of the container
  (`BoxTreeBuilder.FillFlex`).
- Intrinsic sizes (`FlexIntrinsic`) follow 9.9.1: desired flex fractions per item, the chosen fraction of the line, items
  that can shrink and meet a non-positive chosen fraction contribute their own contribution. This is the behaviour the
  WPT tests `intrinsic-size/row-005.html` and `row-wrap-001.html` (which Chromium passes) describe in their comments.
- (Checked in ADR-0033: Blink rounds with `FromDoubleRound`, but distributes the shares of the remaining free space item by item.) Remaining free space is rounded per item with `Math.Round(x * 64)` (round half away from zero) to the 1/64 px grid.
  This is the rounding Blink uses (`LayoutUnit::FromFloatRound`); it was **not** re-read in the Blink sources in this
  session (the sources could not be fetched), the CI comparison with Chromium is the evidence.
- Chromium serialises the computed values `flex-start` / `flex-end` of `align-content`, `align-items`, `align-self`,
  `justify-content`, `justify-items` and `justify-self` as `flow-start` / `flow-end` (seen in the capture of the
  conformance run of commit f95029d, 18 cases). `Kweb.Style` now does the same; layout reads both spellings.
- Free space with `space-around` / `space-evenly` that cannot be distributed falls back to *safe* center, i.e. the items
  start at the start edge (measured: scrollable overflow 190 in Chromium, 170 with plain center).
- `visibility: collapse` on a flex item does not change layout: Chromium (capture of commit f95029d, three cases) keeps the box and
  its main size, as for `visibility: hidden`, instead of removing it and leaving a strut as css-flexbox-1 4.4 says. Chromium wins.

## Justification

The algorithm text is the css-flexbox-1 Candidate Recommendation; it was implemented from knowledge of that text and
checked by (a) hand-computed unit tests (`FlexTests`), (b) 184 cases captured from Chromium in CI, and (c) 18 WPT
check-layout tests. The spec was not re-fetched in this session, so any rule not exercised by those three is unverified.

## Alternatives considered

- Wrapping Avalonia `FlexPanel`: rejected in ADR-0004.
- A separate layout pass type for flex items (new `LayoutResult` flavour): rejected, the existing `Independent` entry
  point plus two forced sizes was enough and keeps one place that creates fragments.

## Consequences

- Percentages of an indefinite container height behave as `auto`, as in the specification; Chromium may differ in rare cases
  (not observed in the 184 cases).
- (ADR-0033 replaced the column-wrap intrinsic width by Chromium's algorithm.) Not implemented: `writing-mode` other than horizontal-tb, fragmentation, `flex-wrap: balance`, insets of positioned
  boxes (positioning is prompt 13), `contain: size` beyond sizing the container to zero.

## Sources

- https://www.w3.org/TR/css-flexbox-1/ — section 9 (algorithm) and 9.9 (intrinsic sizes), used from memory of the text, not re-read (2026-12-28)
- https://github.com/web-platform-tests/wpt/tree/5967c3ce7f835c31e52b70f2e44d758095873353/css/css-flexbox — check-layout tests and their comments on 9.9.1 (retrieved 2026-12-28)
- Chromium behaviour: CI captures of the conformance workflow, run of commit f95029d (flow-start / flow-end, safe center fallback, collapsed items)
