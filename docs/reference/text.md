# Inline layout and text

What `Kweb.Layout` (inline formatting), `Kweb.Avalonia.Text` (shaping) and `Kweb.Paint` (glyphs) implement. Whether a
feature counts as *supported* is decided only by the computed [support matrix](../support-matrix/matrix.md).

## Pipeline

1. White space processing and `text-transform` flatten an inline formatting context into items (one per UTF-16 unit).
2. Runs of one face are shaped with HarfBuzz through `ITextShaper`.
3. UAX #14 (Unicode 17.0.0) gives the break opportunities; lines are filled greedily.
4. Each line box is aligned, justified, truncated if needed and turned into fragments.

Font and metric choices are recorded in [ADR-0029](../decisions/0029-font-metrics-and-text-rendering.md).

## Implemented

- White space: `white-space`, `white-space-collapse`, `text-wrap-mode`, preserved breaks, `tab-size`, hanging spaces.
- Breaking: `word-break`, `overflow-wrap`, `line-break`, soft hyphens (`hyphens: manual|none`), `<br>`, `<wbr>`,
  `text-wrap: balance` (up to six lines).
- Line boxes: strut, `line-height`, `vertical-align` (keywords, lengths, percentages), inline-block and replaced
  baselines, floats, `box-decoration-break`, outside and inside list markers, `sub`, `sup`, `q`.
- Alignment: `text-align`, `text-align-last`, inter-word `justify`, `text-indent` with `hanging` and `each-line`.
- Text: `letter-spacing`, `word-spacing`, `text-transform` (Turkish, Azeri, Lithuanian), `text-overflow: ellipsis`,
  line clamping, `font-feature-settings`, `font-kerning`, ligature, small-caps and tabular-number variants.
- `font-size-adjust` with a number (ex-height) or `ex-height`, `cap-height`, `ch-width`, `ic-width` and a number.
- `::first-letter`, including floated drop caps.
- `::first-line`, including the first formatted line of a descendant block, inline boxes on that line, and its
  background and decorations (the restyled copy of the line is described in
  [ADR-0030](../decisions/0030-first-line-and-font-relative-units.md)).
- `ex`, `ch`, `cap`, `ic` and `lh` from the metrics of the element's primary font (`StyleEngineOptions.FontMetrics`).
- Disclosure markers of `summary` (0.66em wide, 0.4em end margin, as Blink); closed `details` hides its content.
- `text-emphasis`: marks over or under, with room made in the line as Chromium does
  ([ADR-0031](../decisions/0031-emphasis-space-and-block-alignment.md)).
- `<center>` and `text-align: -webkit-left|center|right` also align block children.
- A `details` element without a `summary` child shows a default "Details" line.
- A list marker taller than its text pushes the content of the item down. Empty inline elements keep an empty box.
- Painting: decorations (line, style, colour, thickness, underline offset and position, skip-ink), `text-shadow`,
  `-webkit-text-stroke`, synthetic bold and oblique.

## Caret, hit testing and selection geometry

- `TextContent.PositionAt(x)` returns the nearest caret index inside one text fragment.
- `TextContent.RangeExtent(start, end)` returns the horizontal extent of characters of one fragment.
- `ElementGeometry.RectsForRange(textNode, start, end)` returns one rectangle per fragment for a DOM text range.
- `DisplayListBuilder.BuildWithHighlights(tree, scale, highlights)` paints `TextHighlight` ranges behind their glyphs.

Creating and changing a selection from user input is prompt 16.

## Not implemented

- `initial-letter`.
- `text-wrap: pretty` (laid out as `wrap`), `hyphens: auto`.
- `text-emphasis-skip`, `text-orientation`, vertical writing modes.
- `font-size-adjust: ... from-font` (leaves the size unchanged), `ic-height`.
- Right-to-left and bidirectional text (prompt 18), `@font-face` loading by the engine (prompt 18).

## Known limitations

- `::first-letter` takes its inherited values from the block, not from an inline element that wraps the first letter.
- `text-rendering` has no effect.
- When two ancestors style the same first line, only the innermost `::first-line` applies (the specification layers both).
- `text-wrap: balance` measures with the element's font even when `::first-line` changes it.
- The hidden content of a closed `details` has no geometry (Chromium reports boxes for it).
- Space left free by a preceding block is not used by emphasis marks of the next block.
