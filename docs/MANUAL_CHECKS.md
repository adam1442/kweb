# Manual checks

Things a human must look at. Agents never tick these and never claim the feature works. Format: what to run, what to look for.

## From prompt 01

- [ ] **Rotate the GitHub token.** The fine-grained token used by the automation appeared in the prompt text of the working session. Revoke it in GitHub (Settings → Developer settings → Personal access tokens) and issue a new one for the next prompt. Confirm with `git log -p | grep -c ghp_` (should print 0) that no token is in history.
- [ ] **GitHub secret scanning and push protection.** In the repository, Settings → Code security: enable "Secret scanning" and "Push protection". (The automation token cannot be assumed to have administration rights.)
- [ ] **Branch protection.** Require the `ci` checks (build-test on ubuntu and windows, secret-scan, docs-check) on `main`.
- [ ] **SourceLink.** Build a package (`dotnet pack src/Kweb.Syntax -c Release -p:ContinuousIntegrationBuild=true`) and inspect the PDB's Source Link data with a tool such as `dotnet-sourcelink` (https://github.com/dotnet/sourcelink). Look for URLs of the form `raw.githubusercontent.com/adam1442/kweb/<commit>/*`. Not verified by prompt 01.
- [ ] **Legal read of ADR-0002.** The owner should confirm the conclusion "study only, copy nothing" about the HtmlML/WebScene licence (MIT with a Restricted Party Clause naming AvaloniaUI OÜ). The ADR records the licence text; it is not legal advice.
- [ ] **CI on Windows.** Open the latest `ci` run and confirm the `build-test (windows-latest)` job is green and that the test count equals the Ubuntu job.
- [ ] **Licence of `Microsoft.VisualStudio.LanguageServer.Protocol`.** The package nuspec carries no licence expression; read the licence on nuget.org before prompt 22 references it.

## Prompt 02 — Conformance harness

- [ ] **Read a determinism report.** Open the `determinism-report` artifact of the latest `conformance` run, open `report.html`, confirm 12 cases, all `pass`, zero findings. Look at two or three images (e.g. `text.noto-sans.wrapped`, `paint.border-style.basic`) and confirm the text is Noto Sans (not a fallback) and the borders look like the named styles.
- [ ] **Font licences.** Skim `tests/conformance/fonts/OFL-*.txt` against the upstream repositories named in ADR-0019; the SHA-256 values were pinned on first download (trust on first use).
- [ ] **Anti-aliasing heuristic.** Once kweb output exists (prompt 09), look at `diff` images of text cases and confirm yellow (ignored) pixels are only glyph edges, not missing strokes. The heuristic is an own implementation; its quality is judged visually.
- [ ] **Cross-machine behaviour.** The harness proves same-machine stability only. Run the capture on a second OS image/runner type and inspect how many pixels differ before relying on committed pixel baselines anywhere.
- [ ] **Paper constants.** Re-read Kotsarenko & Ramos (2010) and Vysniauskas (2009) and confirm the weights and the anti-aliasing rules quoted in ADR-0019.

## Prompt 03 — HTML parser

- [ ] **Spec drift review.** Re-read https://html.spec.whatwg.org/multipage/parsing.html (select handling, processing instructions) and confirm ADR-0020 still describes the standard; if the "in select" mode or the PI tokens changed again, move the corpus pin and review `tests/testdata.exclusions/html5lib.txt` line by line.
- [ ] **webkit02 select case.** Check `<font><select><option>a</option></font></select>` in a current Chromium/Firefox (`document.body.innerHTML` after `innerHTML` assignment) against the exclusion `tree:webkit02.dat#48` — the exclusion reasons that the current spec text yields the adoption-agency result; no browser was available to confirm.
- [ ] **Licence read.** `entities.json` and the specification tables are © WHATWG (CC BY 4.0 for the text); confirm the attribution in `THIRD_PARTY_NOTICES.md` is sufficient for a commercial product.
- [ ] **Performance on real hardware.** Run `dotnet run -c Release --project bench/Kweb.Syntax.Bench -- --quick` on a typical developer laptop and on the CI runner type; compare with the numbers in `docs/PERF.md` (the budget is 150 ms for 1 MB).
- [ ] **Deep nesting in consumers.** The parser accepts unbounded nesting (ADR-0020 item 9) and parses 400 000 nested `<div>` in under a second, but later consumers (DOM, layout, language server) must walk trees iteratively. When they exist, feed them `<div>` × 100 000 and confirm no stack overflow and acceptable time; decide whether a Blink-style depth cap (512) is wanted.

## Prompt 04 — CSS parser

- [ ] **Chromium serialization of selectors.** In current Chrome/Edge run `document.styleSheets[0].cssRules[0].selectorText` for: `:nth-child(odd)`, `:nth-child(2n+1 of .a, b)`, `a:before`, `.a { .b {} }` (nested rule's `selectorText`), `.a { > .b {} }`, `[a=b i]`, `#\31 23`; compare with the ADR-0022 item 9 (`2n+1`, `::before`, `& .b`, `& > .b`). Record differences before prompt 05/07 builds on them.
- [ ] **Chromium specificity of `&`.** Check `.foo, .foo::before { &:hover {} }` and `#a, b { & c {} }` against a competing `.foo c` rule in a real browser (expected: `& c` wins with (1,0,1)).
- [ ] **Chromium selector vocabulary.** Confirm in Chrome which pseudo-classes/elements make a rule invalid (`:bogus`, `::-moz-selection`, `:-webkit-any()`, `::before:first-child`, `::before::marker`) versus the lists in `CssSelectorVocabulary.cs`.
- [ ] **`:has()` / `:is()` forgiveness.** Confirm that `:has(:bogus, a)` drops the whole rule and `:is(:bogus, a)` keeps `a` in current Chrome (ADR-0022 item 7).
- [ ] **Media query edge cases.** Check in Chrome that `(width > 1px < 2px)` (general-enclosed, valid, unknown) and `screen and (min-width)` (valid, evaluates false) behave as `CssConditions` parses them.
- [ ] **Encodings.** Legacy multi-byte encodings (Shift_JIS, GBK, EUC-KR, Big5) are not mapped by `CssEncoding`; decide whether a product needs them.
- [ ] **Performance on real hardware.** Run `Two_megabyte_stylesheet_benchmark` (`dotnet test --project tests/Kweb.Syntax.Tests -c Release`) on a developer laptop and read `bin/Release/net11.0/css-perf.txt`; the PERF.md figure is from the sandbox only.


## Prompt 05 — DOM, selectors, events

None of these was run: no browser is available in the sandbox and there is no Chromium selector job in CI.

- [ ] **`:empty`.** In current Chrome, `<p> </p>` must not match `p:empty`; `<p><!--x--></p>` must (ADR-0023 item 3).
- [ ] **Selector matching against Chromium.** Run `document.querySelectorAll` in Chrome on the page and selector table in `tests/Kweb.Dom.Tests/SelectorTests.cs` and compare the ids. Pay attention to `:read-write`, `:disabled` with `<legend>`, `:checked`/`option`, `:lang()` wildcards, `:dir()` and `:defined`.
- [ ] **Event order.** Run the scenarios of `EventTests.cs` in Chrome (capture/bubble at target, listeners added or removed during dispatch, activation with `preventDefault` on a checkbox).
- [ ] **`dir=auto` with Persian text.** Compare `Directionality` for mixed Persian/Latin content, digits first and punctuation first with Chrome.
- [ ] **Matching performance.** Run `dotnet run -c Release --project bench/Kweb.Dom.Bench -- --quick` on a developer laptop and compare with `docs/PERF.md`.

## Style engine (prompt 06)

- [ ] **System colours.** In the pinned Chromium, compare `getComputedStyle` of every CSS system colour keyword with the table in `src/Kweb.Style/Values/ColorParser.cs` (only `canvastext`, `linktext`, `buttonface`, `graytext` are covered by a capture), including the dark colour scheme (not modelled).
- [ ] **Font-relative units.** When the text stack exists, check `ex ch cap ic lh` against Chromium with the bundled fonts (today: fixed fallback ratios).
- [ ] **Windows.** Chromium values are captured on Linux only.
- [ ] **Performance.** Run `dotnet run -c Release --project bench/Kweb.Style.Bench` on developer hardware and compare with `docs/PERF.md`.

## UA style sheet, states, counters, conditional rules (prompt 07)

- [ ] **Look of the UA defaults.** When painting exists (prompt 09/10), open a page with headings, lists, tables, form controls, `hr`, `fieldset` and `dialog` in Chrome and in kweb side by side; spacing, markers and control borders should look the same.
- [ ] **Host environment.** With the Avalonia host (prompt 09): switch the OS theme, reduced-motion and high-contrast settings, change DPI and resize the window; `@media` styled content must follow.
- [ ] **Pointer and keyboard states.** With the input pipeline (prompt 16): `:hover`/`:active` on ancestors, `:focus-visible` after Tab but not after a mouse click, `:target` after following a fragment link.
- [ ] **RTL lists.** Compare `<ol dir="rtl">` with `persian` and `arabic-indic` markers and a `<details dir="rtl">` disclosure triangle with Chrome (the RTL triangle is not implemented).
- [ ] **Windows.** Chromium expectations were captured on Linux only; repeat `capture.mjs` on Windows and compare the `ua.*` results (default fonts and font sizes may differ).

## Block layout (prompt 08)

- [ ] **Classic scrollbars.** In headed Chrome on Windows, open `tests/conformance/cases/layout-block/overflow-scroll.html`, `overflow-nested.html` and `overflow-viewport.html`; compare `clientWidth/Height` and `scrollWidth/Height` with kweb using `LayoutOptions.ScrollbarWidth` set to the measured thickness (the CI reference has none).
- [ ] **Windows geometry.** Chromium layout expectations were captured on Linux only; repeat `capture.mjs` on Windows and compare the `layout-block.*` results.
- [ ] **High DPI.** Capture a percentage-width case at `dpr` 1.25 and 1.5 in Chrome and compare (all current cases are `dpr` 1).

## Painting and Avalonia host (prompt 09)

- [ ] **Look of the paint cases.** Run the runner on `tests/conformance/cases/paint` and view the PNGs next to Chrome: corners of mixed and dashed/dotted borders, blurred shadows, conic and radial gradients.
- [ ] **Desktop window.** Host a `KwebView` in an `Avalonia.Desktop` app on Windows, resize it and move it between monitors with different scaling: borders stay crisp, content reflows, no stale frames. No sample app exists yet and this was never run in a real window.
- [ ] **Theme.** Switch the OS light/dark theme while the view is open; `prefers-color-scheme` rules must follow.

## Inline layout and text (prompt 10)

- [ ] **Text rasterisation.** View the runner PNGs of `tests/conformance/cases/text` and `inline` next to Chrome at 100% and 200%: glyph weight, anti-aliasing, underline and wavy decoration position and shape, text shadows.
- [ ] **Windows text.** Repeat `capture.mjs` on Windows and compare `text.*` and `inline.*`: default fonts, line heights and line breaks may differ; only Linux Chromium is verified.
- [ ] **Desktop window.** Host a `KwebView` with paragraphs on Windows, resize it and change display scaling: text reflows and stays sharp.
- [ ] **System font fallback.** Show emoji and CJK text with fonts that lack them: a system font must be used and nothing must crash (not covered by CI).

### Prompt 10, follow-up (first line, emphasis, disclosure)

- [ ] Show a paragraph with `p::first-line { font-size: 24px; background: #fe8 }` in `KwebView` and resize it: the styled
      text must follow whatever is on line one.
- [ ] Show `text-emphasis: filled sesame red` with `line-height: 2.5` and compare mark position and size with Chrome
      (the pixel cases use `filled circle` only).
- [ ] Show a closed and an open `details`: compare the triangle shape and size with Chrome.
- [ ] In `KwebView`, show a `details` without `summary`: it reads "Details" in English only (Chrome localises the label).
- [ ] Show `<center>` with a fixed-width block and a long list with `li::marker { font-size: 32px }` and resize.

## Flexbox (prompt 11)

- [ ] **Look of the flex cases.** Run the runner on `tests/conformance/cases/flex` and view the PNGs next to Chrome:
      colours, item edges and baselines of the text cases (`baseline-*`, `text-*`) must coincide.
- [ ] **Windows.** The Chromium capture is from Linux; repeat `capture.mjs` on Windows and compare the `flex.*` results
      (text cases depend on the bundled fonts only, the others on nothing).
- [ ] **Live resize.** Host a `KwebView` with a wrapping flex container (`flex-wrap: wrap; gap: 8px`) on Windows and resize
      the window: lines must re-wrap without flicker or stale geometry.
- [ ] **Scrolling items.** In a flex row with `overflow: auto` items, scroll with wheel and touch: the items must scroll, not
      the container.
- [ ] **Flex items as formatting contexts.** Open a page with a flex row whose items contain `<p style="margin:1em">`: the
      margins must stay inside the item (the item is as tall as p plus both margins) in kweb and Chrome.
- [ ] **Multi-line column container shrink-to-fit.** Open `float: left; display: flex; flex-flow: column wrap; height: 100px`
      with a few 40px-high items of different widths in kweb and Chrome: the container width must be the same.
- [ ] **Column baseline alignment.** `align-items: baseline` / `last baseline` in `flex-direction: column` containers with items of
      different widths and side margins (see `tests/conformance/cases/flex/baseline-column-margins-*.case.html`): compare kweb and
      Chrome (also with `direction: rtl` and `flex-wrap: wrap-reverse`); the border boxes must start (end) at the same x.

## Grid (prompt 12)

- [ ] **Look of the grid cases.** Run the runner on `tests/conformance/cases/grid` and view the PNGs next to Chrome: colours, item
      edges, gaps and the text baselines of `baseline-*` must coincide.
- [ ] **Windows.** Repeat the Chromium capture on Windows and compare the `grid.*` results (text cases depend on the bundled
      fonts only).
- [ ] **Live resize.** Host a `KwebView` with `grid-template-columns: repeat(auto-fill, minmax(120px, 1fr))` and resize the
      window: the number of columns must change without flicker or stale geometry.
- [ ] **Scrolling grid items.** In a grid with `overflow: auto` items and a `1fr` row, scroll with wheel and touch: the items
      scroll, not the container.
- [ ] **Subgrid diagnostic.** Open a page using `grid-template-columns: subgrid` in the previewer: the layout differs from Chrome
      (known gap) and `KWEB2310` is listed.
- [ ] **Positioned children in a grid.** Open a page with a `position: relative` grid and `position: absolute` children that use
      `grid-column: 2 / 3` and `width: 100%`: each child must fill its grid area in kweb and in Chrome (insets are prompt 13).

