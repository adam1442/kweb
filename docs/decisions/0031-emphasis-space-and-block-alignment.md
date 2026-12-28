# ADR-0031: Room for emphasis marks, tall list markers and `-webkit-` block alignment

- **Status:** Accepted
- **Date:** 2026-12-28

## Context

`text-emphasis` marks were painted without making room, `<center>` did not centre block children and a list marker
larger than its text did not grow the line. None of these is fully defined by a specification in the form Chromium
implements it, and parity with Chromium is the target (SPEC §4).

## Decision

- Lines of an inline formatting context that contains emphasis follow Blink's annotation overflow: a mark (an em box of
  half the font size) sits outside the **em box** of its text (OS/2 typographic ascender and descender scaled to the
  font size). What does not fit moves the line down (over) or the next line (under), after using the free space of the
  neighbouring line or, for the first line, the padding and collapsed margin above.
- A block child whose inline margins are not `auto` is offset according to `text-align: -webkit-left|center|right` of
  its containing block. The user agent sheet gives `center` the value `-webkit-center`.
- A text list marker that rises above the content box pushes the content down.

## Justification

The structure was read from the Blink sources below. Applying the adjustment to the em box (rather than to the font
ascent and descent) was chosen because it reproduces the line positions Chromium captured in CI for the
`text.emphasis.*` cases (over, under, `line-height: normal`, roomy, partial line); those cases are the evidence.

## Alternatives considered

- Adding the mark height to the font ascent: gave 89px instead of Chromium's 74px for three lines.
- Implementing `justify-self` together with `-webkit-` alignment: the property is not otherwise supported.

## Consequences

Space left by a preceding sibling block is not carried into the next block, and floats on a moved line are not moved.
Ruby (not implemented) will have to share the same annotation space.

## Sources

- https://chromium.googlesource.com/chromium/src/+/main/third_party/blink/renderer/core/layout/inline/ruby_utils.cc — ComputeAnnotationOverflow (retrieved 2026-12-28)
- https://chromium.googlesource.com/chromium/src/+/main/third_party/blink/renderer/core/layout/inline/inline_layout_algorithm.cc — SetAnnotationOverflow (retrieved 2026-12-28)
- https://chromium.googlesource.com/chromium/src/+/main/third_party/blink/renderer/core/layout/block_layout_algorithm.cc — ComputeInitialBlockStartAnnotationSpace, WebkitTextAlignAndJustifySelfOffset (retrieved 2026-12-28)
- https://chromium.googlesource.com/chromium/src/+/main/third_party/blink/renderer/platform/fonts/simple_font_data.cc — normalized typographic ascent and descent, emphasis mark font (retrieved 2026-12-28)
- https://chromium.googlesource.com/chromium/src/+/main/third_party/blink/renderer/core/html/resources/html.css — `center` rule (retrieved 2026-12-28)
- https://chromium.googlesource.com/chromium/src/+/main/third_party/blink/renderer/core/html/html_details_element.cc — default summary (retrieved 2026-12-28)
