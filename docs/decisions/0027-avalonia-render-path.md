# ADR-0027: Avalonia render path and headless rendering

- **Status:** Accepted
- **Date:** 2026-12-28

## Context

`KwebView` must paint CSS boxes (mitred mixed borders, elliptical radii, blurred inset shadows, premultiplied repeating
and conic gradients, group opacity, ring and polygon clips) and CI must capture the same pixels without a window.
(Prompt 09 names this record 0021; that number was already taken, so it is 0027.)

## Decision

1. `KwebView : Control` overrides `Render` and submits **one** `ICustomDrawOperation`. The operation leases the Skia
   canvas (`ISkiaSharpApiLeaseFeature`) and replays the whole kweb display list. No `Border`, `Panel` or
   `DrawingContext` primitive draws any box. Without a Skia lease nothing is drawn.
2. Layout runs in `ArrangeOverride`; the display list is built there in device pixels (render scaling), so snapping
   happens in one place and the canvas is scaled by `1/scale`.
3. Headless capture uses `UseSkia()` + `UseHeadless(UseHeadlessDrawing = false)` and `Window.CaptureRenderedFrame()`.
4. The conformance runner is a **console application** (`Kweb.Conformance.Runner`) around
   `HeadlessUnitTestSession`, not an xUnit test: it takes `--cases/--out/--only`, keeps one output file pair per case
   and reports a broken case without stopping the others. `tests/Kweb.Avalonia.Tests` uses the same session type
   directly, so `Avalonia.Headless.XUnit` is not needed.
5. The session is deliberately not disposed. With Avalonia 12.2.2 `Dispose` did not return after all frames were
   written (observed in this repository); the runner ends the process explicitly.

## Justification

`DrawingContext` alone cannot express several required features (for example per-pixel conic gradients with our stop
rules, ring clips and shadow blur sigma). One replayed list gives a single paint order (CSS 2.1 Appendix E), is testable
without rendering, and drives hit testing from the same data. The Avalonia documentation states that real pixels need
`UseSkia` with `UseHeadlessDrawing = false`. Two runs of the runner are compared byte for byte in CI.

## Alternatives considered

- Mapping boxes to `DrawingContext` calls plus custom operations only for hard features: two renderers whose
  anti-aliasing and ordering would have to be kept consistent.
- Avalonia controls per box: forbidden by the prompt and unable to express CSS paint order.
- xUnit v3 as the runner: command-line case selection and artifact output would be test-framework workarounds.

## Consequences

Painting requires the Skia backend. Text (prompt 10) must add glyph-run items to the display list and rasterizer.
Scrolling (prompt 13) will need retained layers or list re-building on scroll.

## Sources

- https://docs.avaloniaui.net/docs/concepts/headless/ — `UseSkia`, `UseHeadlessDrawing = false`, `CaptureRenderedFrame`, `HeadlessUnitTestSession` (retrieved 2026-12-28)
- https://github.com/AvaloniaUI/Avalonia — `ICustomDrawOperation` and `ISkiaSharpApiLeaseFeature` API of the pinned 12.2.2 packages (compiled against; retrieved 2026-12-28)

## Appendix: Chromium colour of `currentcolor` 3D borders

The Chromium captures of `ua.hr` and `paint.border.currentcolor` show rgb(154) / rgb(238) for inset, outset, groove
and ridge borders whose colour is `currentcolor`, whatever `color` is; an explicit colour is shaded from itself. kweb
therefore shades from `#eeeeee` in that case. The evidence is the CI capture (official engine behaviour). The internal
Blink code path was not read; outlines were not measured and keep their previous shading.
