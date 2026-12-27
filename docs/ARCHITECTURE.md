# kweb — Architecture (docs/ARCHITECTURE.md)

## 1. Pipeline

```
.khtml/.kcss text
   │  Kweb.Syntax      error-tolerant HTML5 tree builder + CSS parser (spans, diagnostics; no I/O, no Avalonia)
   ▼
Syntax trees ───────────────► Kweb.LanguageServer / Kweb.Preview.Host / Kweb.Compiler (all share Kweb.Syntax)
   │  Kweb.Dom         DOM-lite: Document, Element, Text, attributes, classList, events, selector matching
   ▼
DOM
   │  Kweb.Style       cascade (origins, layers, specificity, order), inheritance, var(), calc(), units, media/supports/container, pseudo, transitions & animations engine → ComputedStyle
   ▼
ComputedStyle per element/pseudo
   │  Kweb.Layout      box tree → formatting contexts (block, inline, flex, grid, table, positioned, scroll) → immutable Fragment tree (LayoutUnit = 1/64 px)
   ▼
Fragment tree
   │  Kweb.Paint       stacking contexts, display list (rects, borders, shadows, gradients, text runs, images, clips, transforms, filters)
   ▼
DisplayList ──► Kweb.Avalonia (KwebView : Control) draws with DrawingContext/Skia; also headless renderer for conformance
```

Layers below `Kweb.Avalonia` do not reference Avalonia. Text measurement crosses the boundary through `ITextShaper`/`IFontProvider`, implemented once by `Kweb.Avalonia.Text` (Avalonia's HarfBuzz shaper and Skia typefaces) and by a deterministic test double in unit tests.

## 2. Repository layout (created by prompt 01, filled by later prompts)

```
global.json  Directory.Build.props  Directory.Packages.props  nuget.config  kweb.slnx  LICENSE  THIRD_PARTY_NOTICES.md
src/Kweb.Syntax/            tokenizer, HTML tree builder, CSS parser, selectors parser, spans, diagnostics
src/Kweb.Dom/               DOM, events, selector matching, mutation observation (internal) for invalidation
src/Kweb.Style/             property registry (generated from data), values, cascade, computed style, animations
src/Kweb.Layout/            LayoutUnit, box tree, formatting contexts, fragments, text/inline layout, bidi
src/Kweb.Paint/             display list builder, stacking, hit testing
src/Kweb.Avalonia/          KwebView, text/font providers, input/IME, scrolling, accessibility peers, headless capture
src/Kweb.Runtime/           typed elements (KElement…), components, binding engine, code-behind base classes
src/Kweb.Compiler/          khtml/kcss → C# (builders, ids, bindings), stylesheet serialization, MSBuild tasks
src/Kweb.SourceGenerators/  Roslyn incremental generator wrapping Kweb.Compiler for the IDE inner loop
src/Kweb.Build/             MSBuild props/targets package (Kweb.Build)
src/Kweb.LanguageServer/    LSP server (stdio), uses Syntax + Style schema + Roslyn workspace for C# symbols
src/Kweb.Preview.Host/      out-of-process previewer + hot reload agent
src/Kweb.Cli/               `kweb` dotnet tool (new, watch, preview, matrix, format)
templates/                  dotnet new templates
tests/Kweb.*.Tests/         xUnit v3 unit tests per project (one test project run at a time)
tests/conformance/          cases/, fonts/, chromium/ (Node+Playwright), runner (headless), compare, reports/
tools/matrix/               support-matrix generator (reads webref data + test results)
docs/                       SPEC, ARCHITECTURE, PROGRESS, MANUAL_CHECKS, PERF, decisions/, guide/, reference/, support-matrix/
.github/workflows/          ci.yml, conformance.yml, release.yml
```

## 3. Architectural decisions (each is an ADR in `docs/decisions/`)

| ADR | Decision | Why | Rejected alternatives |
|---|---|---|---|
| 0001 | .NET 11 + latest stable Avalonia, centrally pinned; MIT licence | Required by the brief; central pinning gives reproducible CI and one place to upgrade; MIT is compatible with Avalonia (MIT) and encourages adoption | floating versions (non-reproducible); GPL (blocks commercial use) |
| 0002 | Study HtmlML/WebScene, copy nothing | Its licence has a Restricted Party Clause naming AvaloniaUI OÜ; kweb sits on Avalonia and must stay unambiguously free. Its architecture (V8 + html5ever + Servo CSS → immutable scene diffs) differs: kweb has no JS, is pure .NET, and C# is the logic language. Lessons kept: immutable scene/fragment tree between engine and presenter, WPT subset as a gate with required/candidate/excluded classes, explicit bounded profile | forking it; embedding it (native V8/Rust build chain, JS runtime — violates "no JavaScript runtime") |
| 0003 | Feature order by real-world usage | Maximises early usefulness; avoids spending months on `writing-mode` before `flex` is exact | alphabetical / spec order |
| 0004 | Own CSS layout engine; Avalonia `FlexPanel`/`Grid` not used for CSS | Avalonia's Measure/Arrange contract is single-pass with min/desired size and cannot express CSS intrinsic sizing (min-content/max-content/fit-content, percentages against indefinite sizes, `flex-basis:content`, margin collapsing, baseline alignment, fragmentation of inline boxes). FlexPanel is documented by its maintainers as not exactly CSS. Own engine = testable, deterministic, 1:1 with spec algorithms | wrapping Avalonia panels (visible divergences, impossible to fix); porting Blink LayoutNG (licence, size) |
| 0005 | Property/element data comes from data, not hand-typed tables | w3c/webref and MDN browser-compat-data give complete lists; generating registry + matrix rows prevents omissions. Licence of each dataset is verified and recorded | hand-maintained lists |
| 0006 | Immutable fragment tree between layout and paint | Thread-safe repaint, cheap hit-testing, direct comparison with Chromium boxes, allows layout on a background thread later | mutating boxes during paint |
| 0007 | `LayoutUnit` fixed point 1/64 px (int32) | Chromium uses the same grid so rounding matches; no float drift | `double` layout |
| 0008 | kweb draws form controls and handles text editing itself, with Avalonia `TextInputMethodClient` for IME | CSS must style them like Chromium (UA stylesheet + `appearance`), Avalonia `TextBox` templates cannot be made to lay out as CSS boxes | embedding Avalonia controls as overlays (z-order, clipping, transforms break) |
| 0009 | Text: Avalonia/HarfBuzz shaping via `ITextShaper`, own line breaking (UAX #14), own bidi (UAX #9) at inline level, glyph runs painted via Avalonia | Line breaks and inline box geometry must follow CSS Text/Inline rules; shaping is the part Avalonia already does well. Bundled fonts make results reproducible | Avalonia `TextLayout` for whole paragraphs (hides line boxes, no CSS `line-height`/`vertical-align` model) |
| 0010 | Dual compile modes: Release = generated C# builders (no reflection, AOT-safe); Debug/Preview = runtime interpreter of the same Syntax trees | Fast hot reload without a C# compile for markup/style edits, shipping code without runtime parsing. Both feed the same DOM builder API so output is identical (tested) | interpreter only (slow startup, trimming issues); compile only (slow edit loop) |
| 0011 | Conformance: Playwright Chromium extracts JSON (boxes, computed style) + PNG; kweb headless produces the same JSON + PNG; .NET comparer produces report + matrix input | Proof of parity is data, repeatable, runs in Actions where Chromium exists; matrix status is computed from it | manual visual review |
| 0012 | Shared tolerant parser (`Kweb.Syntax`) for compiler, LSP, previewer | One truth for spans/diagnostics; editor features work on broken code; fuzz-tested | separate parsers per tool |
| 0013 | Typed ids via Roslyn incremental source generator wrapping `Kweb.Compiler` | Instant IntelliSense in any IDE; incremental caching keeps typing fast; MSBuild task is only used for resource embedding | T4/pre-build codegen files (stale, slow) |
| 0014 | Preview/hot reload in a separate process speaking LSP-style framed JSON on stdio | Crash isolation, IDE-agnostic (Kekenik, VS Code, Rider), same pattern as Kekenik's XamlPreviewHost (proven) | in-proc preview (a layout bug kills the editor) |
| 0015 | LSP server hand-built on StreamJsonRpc + `Microsoft.VisualStudio.LanguageServer.Protocol` types unless prompt 22 research shows a better maintained library | Fewer transitive dependencies, full control over incremental sync and cancellation | OmniSharp LSP framework (verify maintenance first) |
| 0016 | Kekenik integration as Tier-A built-in plugin + minimal host extensions | Keeps IDE core clean, follows its documented plugin architecture, can be disabled in safe mode | forking IDE core files everywhere |

## 4. Key runtime contracts

- `KwebDocument` owns DOM + `StyleEngine` + `LayoutEngine`. `Update(TimeSpan frameTime)` runs: animation tick → style recalc (dirty subtree) → layout (dirty) → paint → publish `Frame { Fragment root, DisplayList }`.
- Invalidation: DOM mutation sets `StyleDirty`/`LayoutDirty` bits up the tree (like Blink: self, children, descendants). State changes (`:hover`, `:focus`, checked) compute the minimal affected set via the selector index (ancestor/sibling "invalidation sets").
- `ComputedStyle` is an immutable, interned, structurally shared object grouped by property groups (inherited/non-inherited × box/text/visual) so equality is cheap.
- Property definitions: `PropertyDef { Name, Syntax(typed grammar), Initial, Inherited, Animatable, Shorthand?, Longhands, Logical mapping, ComputeFn }` generated from data plus hand-written compute functions.
- Values are typed (`Length`, `Percentage`, `Color`, `Calc`, `Keyword`, …); unresolved `var()` and `env()` are kept as token streams until computed value time (per css-variables-1 and css-values-4).
- Layout inputs: `ConstraintSpace` (available inline/block size, percentage resolution sizes, flags such as `IsFixedInline`, writing mode). Output: `LayoutResult { Fragment, Overflow, Baseline, MarginStrut }`. Intrinsic sizes cached per box.
- Hit testing walks the paint order of the fragment tree (reverse), honouring transforms, clips, `pointer-events`.
- Scrolling: scroll containers own an offset in `ScrollState` (outside the immutable fragment tree); paint applies it; `scroll`/`scrollend` events dispatched; wheel/touch/keyboard handled in `Kweb.Avalonia`.
- Threading: DOM/style/layout on the UI thread in v1; fragment/display-list immutability allows moving layout/paint off-thread later without API change. Animations of `transform`/`opacity` can run on the Avalonia composition thread in a later phase.
- Errors: parsers never throw; engine never crashes on bad input; unsupported features produce diagnostics with stable ids (`KWEBnnnn`, listed in `docs/reference/diagnostics.md`).

## 5. Conformance system (`tests/conformance`)

```
cases/<area>/<name>.case.html   one case = one self-contained HTML file + <script type="application/json" id="kweb-case"> metadata
   metadata: { id, features:["css:display","html:div"], viewport:{w,h,dpr}, probes:["#a",".item"], styles:["width","display"], tolerance:{...}, wpt?:"path" }
chromium/capture.mjs            Playwright (Node) loads each case, waits fonts/ready, outputs <id>.chromium.json + .png
Kweb.Conformance.Runner         Avalonia headless; loads the same HTML via Kweb.Syntax; outputs <id>.kweb.json + .png
Kweb.Conformance.Compare        applies tolerances, writes report.json + report.html + diffs; exit code != 0 on regression
tools/matrix                    maps features→cases→results, rewrites docs/support-matrix and fails on unproven "supported"
```

The case HTML is plain HTML+CSS and is loaded unchanged by Chromium. Cases that use kweb-only syntax live in `tests/kweb-only/` and have no browser twin. CI: job `chromium-capture` (ubuntu, Playwright browsers cached) uploads artifacts; job `kweb-run` (ubuntu + windows) runs the runner; job `compare` downloads both, compares, publishes report artifact and a step summary with the per-feature pass table. Web Platform Tests reftests are imported when their features are within scope (listed in `tests/conformance/wpt/manifest.json`; licence BSD-3).

## 6. Language server

`Kweb.LanguageServer` keeps a `Workspace` (documents, project graph from the .csproj, stylesheet links, component registry, code-behind symbols from a Roslyn `AdhocWorkspace`/MSBuildWorkspace loaded lazily). A `LanguageService` is pure (document + position → result) so every feature is unit-testable without LSP. The schema for elements/attributes/properties/values/pseudo/at-rules comes from the same generated registry as the style engine plus the support matrix (hover shows status; diagnostics warn on `not-supported`). Semantic tokens use LSP standard token types plus a small documented custom set. Heavy work is cancellable and debounced; responses are served from the last good tree while a new parse runs.

## 7. Preview and hot reload

`Kweb.Preview.Host` is an Avalonia app launched by the IDE/CLI. Protocol: LSP-style `Content-Length` frames carrying JSON messages `hello, open, update(text, version), setViewport, render, hitTest, close, shutdown` and notifications `frame(png|shared bitmap), diagnostics, elementMap, sourceMap`. It runs the interpreter mode of the runtime on in-memory buffers (unsaved text), keeps per-session state, supports latest-wins scheduling per session and a memory guard, like the proven Kekenik XamlPreviewHost design. Application hot reload: `kweb watch` runs the app in Debug with the interpreter loading khtml/kcss from disk (file watcher → re-style/re-layout, state kept) and delegates C# edits to `dotnet watch`/MetadataUpdater.

## 8. IDE integration architecture (Kekenik-Code)

Facts established from the IDE docs (re-verify in prompt 27): web UI (React/TS/Monaco) in a Tauri shell; plugin platform with tiers (A builtin TS, B declarative, C worker code); `ServerProfile` abstraction for language servers launched natively; run/build/NuGet services (`features/dotnet`, `features/build`, `features/run`); template system (`templates.json`); XAML preview with sessions, scheduler, framed stdio host. kweb adds: built-in plugin `kekenik.kweb` (languages `khtml`/`kcss`, grammars, configuration, snippets, commands), a `kweb-ls` server profile, project templates, a `Kweb Preview` tool window generalising the preview-session code, run configuration type `kweb-app`, hot reload integration, debugger wiring through the existing debug UI.

## 9. Documentation set

`docs/guide/` (tutorial, markup, styling, layout, forms, components, binding, RTL/Persian, testing), `docs/reference/` (elements, css properties, selectors, at-rules, events, C# API, diagnostics, CLI), `docs/support-matrix/` (generated), `docs/decisions/`, `docs/PERF.md`, `docs/MANUAL_CHECKS.md`, `docs/PROGRESS.md`.
