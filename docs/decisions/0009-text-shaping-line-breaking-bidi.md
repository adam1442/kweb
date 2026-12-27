# ADR-0009: Text: Avalonia/HarfBuzz shaping via ITextShaper; own UAX #14 line breaking and UAX #9 bidi

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

CSS line boxes, `line-height`, `vertical-align` and break opportunities must follow CSS Text/Inline rules.

## Decision

Shaping and font access cross an `ITextShaper`/`IFontProvider` boundary implemented with Avalonia's HarfBuzz shaping; kweb implements line breaking (UAX #14) and the bidi algorithm (UAX #9) at inline level; glyph runs are painted through Avalonia. Conformance fonts are bundled.

## Justification

Whole-paragraph layout by Avalonia hides line boxes and lacks the CSS inline box model.

## Alternatives considered

Avalonia `TextLayout` for paragraphs: no per-line box access.

## Consequences

None beyond the decision itself.

## Sources

- <https://www.unicode.org/reports/tr14/> — UAX #14 Line Breaking Algorithm (retrieved 2026-12-27)
- <https://www.unicode.org/reports/tr9/> — UAX #9 Bidirectional Algorithm (retrieved 2026-12-27)
- <https://www.w3.org/TR/css-text-3/> — CSS Text Module Level 3 (retrieved 2026-12-27)
