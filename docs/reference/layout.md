# Layout engine (`Kweb.Layout`)

## Use

```csharp
var engine = new LayoutEngine(new LayoutOptions { ScrollbarWidth = 0 });
LayoutTree tree = engine.Layout(document, new Viewport(800, 600));
var geometry = new ElementGeometry(tree);          // getClientRects, offset*, client*, scroll*
string json = FragmentDump.Write(document, tree, new DumpRequest(id, caseMetadata, version, screenshotFile));
```

`tree.Root` is an immutable `Fragment` tree (border boxes relative to the parent, in `LayoutUnit`). `tree.Diagnostics` lists features met in the document that are not implemented; a tree with diagnostics must not be trusted to match a browser.

## Implemented (block layout)

- Box tree: `display` (block/inline, `contents`, `none`, `flow-root`), anonymous block boxes, block-in-inline splitting, white-space pruning, `::before`/`::after` (inside `::marker`), `br`/`wbr` placeholders, replaced elements with natural size via `IReplacedSizeProvider`.
- Widths and heights: `auto`, lengths, percentages, `calc()`, `min-*`/`max-*`, `box-sizing`, `min-content`, `max-content`, `fit-content`, `stretch`, `aspect-ratio`, auto margins, `direction`.
- Margin collapsing, floats, `clear`/clearance, formatting context roots beside floats, shrink-to-fit.
- Scrollable overflow, scroll containers, viewport overflow propagation, classic scrollbar gutters, `contain`, `isolation`.

## Not implemented

- Line boxes and text (`inline-content-not-laid-out`): inline content has no height and inline elements have no rectangles. `ITextShaper` is defined for it; `ExclusionSpace.Band` is the line shortening hook.
- `position: relative|sticky` offsets and `absolute|fixed` insets and containing blocks: positioned boxes sit at their static position, shrink-to-fit.
- Flex, grid and table layout (laid out as block flow, reported as `unsupported-display:*`).
- Vertical writing modes, quirks mode, `text-align: -webkit-*` block alignment, outside list markers, form control intrinsic sizes, `contain-intrinsic-size`, `content-visibility`, fragmentation.
- `scrollbar-width: thin` is treated as `auto`.

## Known limitations

- Transferred `min-height` through `aspect-ratio` is applied to intrinsic contributions only.
- A formatting context root pushed below a float does not move a parent whose top margin had collapsed with it.
- Trees deeper than 512 elements are cut off (Blink's parser limit); deeper than 64 levels layout runs on a 16 MB thread.
- `LayoutEngine.Layout` is not thread safe for one document.

## Tests

- `tests/Kweb.Layout.Tests`: unit tests, the `layout-block` conformance cases against checked-in Chromium geometry, and imported WPT check-layout tests.
- Update the WPT copies: `dotnet run --project tools/wpt-import -- <wpt checkout> <commit> tests/Kweb.Layout.Tests/Wpt css/CSS2/normal-flow css/CSS2/margin-padding-clear css/CSS2/floats css/CSS2/floats-clear css/css-sizing`
- Regenerate cases: `python3 tools/gen-layout-cases/generate.py`; refresh expectations from the `chromium-captures` artifact with `python3 tools/extract-chromium-layout.py <artifact>/run-a/chromium`.
