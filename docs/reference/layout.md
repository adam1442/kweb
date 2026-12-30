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

Inline formatting contexts are described in [inline layout and text](text.md).

## Not implemented

- `position: relative|sticky` offsets and `absolute|fixed` insets and containing blocks: positioned boxes sit at their static position, shrink-to-fit.
- Flex, grid and table layout (laid out as block flow, reported as `unsupported-display:*`).
- Vertical writing modes, quirks mode, `text-align: -webkit-*` block alignment, form control intrinsic sizes, `contain-intrinsic-size`, `content-visibility`, fragmentation.
- `scrollbar-width: thin` is treated as `auto`.

## Known limitations

- Transferred `min-height` through `aspect-ratio` is applied to intrinsic contributions only.
- A formatting context root pushed below a float does not move a parent whose top margin had collapsed with it.
- Trees deeper than 512 elements are cut off (Blink's parser limit); deeper than 64 levels layout runs on a 16 MB thread.
- `LayoutEngine.Layout` is not thread safe for one document.

## Tests

- `tests/Kweb.Layout.Tests`: unit tests, the `layout-block` conformance cases against checked-in Chromium geometry, and imported WPT check-layout tests.
- Update the WPT copies: `dotnet run --project tools/wpt-import -- <wpt checkout> <commit> tests/Kweb.Layout.Tests/Wpt css/CSS2/normal-flow css/CSS2/margin-padding-clear css/CSS2/floats css/CSS2/floats-clear css/css-sizing css/css-flexbox css/css-grid`
  Add `--json=tests/wpt/css-flexbox.manifest.json --suite=css/css-flexbox` (before the checkout path) to regenerate the reviewed flexbox manifest. Text is measured with `AhemTextShaper` (a test-host simulation of the Ahem font), local style sheets are inlined; the pinned commit is in `tests/Kweb.Layout.Tests/Wpt/MANIFEST.txt`.
- Regenerate cases: `python3 tools/gen-layout-cases/generate.py`; refresh expectations from the `chromium-captures` artifact with `python3 tools/extract-chromium-layout.py <artifact>/run-a/chromium`.

Flex containers: see [flexbox](flexbox.md).
