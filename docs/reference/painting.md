# Painting

Pipeline: `KwebDocument` → style → `LayoutEngine` → fragment tree → `DisplayListBuilder.Build(tree, scale)` →
`SkiaRasterizer.Draw(list, canvas)`. Render path: ADR-0027.

## Display list (`Kweb.Paint`)

Coordinates are device pixels. Items: `SaveItem`/`RestoreItem`, `OpacityItem` (group layer), `ClipItem`,
`ClipPolygonItem`, `FillItem`, `RingItem`, `PolygonItem`, `StrokeItem` (dashed and dotted sides), `ShadowItem`,
`GradientItem`. `DisplayList.HitRegions` keeps element shapes with their clips for `HitTest`; `Diagnostics` lists what
was requested but not drawn. Stacking order follows CSS 2.1 Appendix E.

## What is painted

Backgrounds (colour, linear, radial, conic and repeating gradients; layers, position, size, repeat, origin, clip),
all border line styles with per-side widths and colours and elliptical radii, outer and inset box shadows, outlines with
offset, opacity, `visibility`, overflow clipping. A 3D border whose colour is `currentcolor` is shaded from
`#eeeeee`, as Chromium does.

Not painted: text (prompt 10), images and `url()` backgrounds (prompt 17), scrollbars (prompt 13), form control
appearance (prompt 16), `outline-style: auto` focus rings. Statuses per feature: `docs/support-matrix/`.

## Hosting (`Kweb.Avalonia`)

`KwebView.Document` takes a `KwebDocument` (`Parse` or `Load`). Size, render scaling and theme variant are passed to
media queries; document changes (including hover and focus state) repaint. `HitTest(point)` returns the element.
`BundledFontCollection` registers font files with Avalonia's `FontManager` (used by text layout from prompt 10).

## Conformance runner

`dotnet run --project src/Kweb.Conformance.Runner -c Release -- --cases tests/conformance/cases --out <dir> [--only a,b]`
writes `<id>.json` and `<id>.png` per case. `actions[]`: `hover`, `focus` and `click` set element state; other types are
reported as `action-not-supported` diagnostics.
