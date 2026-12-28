# ADR-0030: `::first-line` copy and font-relative units

Status: accepted. Date: 2026-12-28.

## Context

`::first-line` restyles whatever ends up on the first line, which is only known during line breaking, and the style itself
changes where the line breaks. Separately, `ex`, `ch` and `cap` are computed values, so the style engine needs font
metrics, but `Kweb.Style` must not depend on a text stack.

## Decision

- The cascade implements the fictional tag sequence of css-pseudo-4: `StyleEngine.GetStyleInheritingFrom` recascades
  each inline box with the first-line style as its parent.
- The box tree keeps a shadow copy of the inline subtree with those styles (`LayoutBox.FirstLine`). Inline layout builds
  line one from the copy, maps the break position back by (kind, box, source offset) and continues with the real items.
  Only text properties are taken from the pseudo-element (font, line height, spacing, transform, features, paint).
- Font-relative units go through the existing `IFontMetrics`, now supplied per font by
  `StyleEngineOptions.FontMetrics`. `KwebDocument` implements it with the text shaper and restyles when a face is added.
  Without any font the css-values-4 fallbacks apply.

## Consequences

Inline content of a block with `::first-line` is shaped twice. Nested first-line rules on one line are not layered.
Adding a font after layout marks all styles stale.

## Sources

- https://drafts.csswg.org/css-pseudo-4/#first-line-pseudo (read 2026-12-28)
- https://drafts.csswg.org/css-values-4/#font-relative-lengths (fallback values)
- https://drafts.csswg.org/css-text-decor-4/#emphasis-marks (read 2026-12-28)
- Chromium captures of `inline.first-line.*`, `text.units.font-relative` and `inline.list.disclosure` (CI run 52389865590)
