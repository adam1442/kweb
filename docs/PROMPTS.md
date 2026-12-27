# kweb — Ordered prompt list (docs/PROMPTS.md)

| # | Prompt | Depends on | Kind |
|---|---|---|---|
| 01 | Bootstrap repository, central pinning, docs, HtmlML study, CI | — | build |
| 02 | Conformance harness: Chromium capture, comparer, matrix tool | 01 | build |
| 03 | Kweb.Syntax: error-tolerant HTML5 tokenizer and tree builder | 01 | build |
| 04 | Kweb.Syntax: CSS tokenizer, parser, selectors, at-rules | 01 | build |
| 05 | Kweb.Dom: DOM, selector matching, event dispatch | 03, 04 | build |
| 06 | Kweb.Style: property registry, values, cascade, computed style | 04, 05 | build |
| 07 | UA stylesheet, pseudo-classes/elements, counters, media/supports/container queries | 06 | build |
| 08 | Kweb.Layout: box tree, LayoutUnit, block layout, floats | 07 | build |
| 09 | Kweb.Paint, Kweb.Avalonia host and headless runner — first Chromium parity | 02, 08 | build |
| 10 | Inline formatting, text shaping, line breaking, text painting | 09 | build |
| 11 | Flexbox (CSS Flexible Box Layout) with Chromium parity | 10 | build |
| 12 | CSS Grid Layout with Chromium parity | 11 | build |
| 13 | Positioning, stacking, overflow and scrolling | 12 | build |
| 14 | Table layout (fixed and auto) with Chromium parity | 13 | build |
| 15 | Transforms, transitions, animations, filters, clip-path, masks | 13 | build |
| 16 | Input pipeline, focus, forms and form controls | 13 | build |
| 17 | Images, backgrounds, object-fit, SVG | 13 | build |
| 18 | Fonts, bidi, RTL and complete Persian text support | 16 | build |
| 19 | Compiler, MSBuild package, source generator, typed element ids, code-behind | 18 | build |
| 20 | Components, data binding, control flow, testing helpers | 19 | build |
| 21 | Out-of-process previewer, protocol and hot reload | 20 | build |
| 22 | Language server core: protocol, workspace, diagnostics, formatting, packaging | 04, 03, 20 | build |
| 23 | Language server intelligence: completion, hover, navigation, rename, semantic tokens | 22 | build |
| 24 | dotnet new templates, NuGet packages, CLI, release pipeline | 21, 23 | build |
| 25 | Complete documentation site and fully computed support matrix | 24 | build |
| 26 | Hardening: accessibility, performance budgets, fuzzing, AOT, cross-platform CI | 25 | build |
| 27 | Kekenik-Code: reconnaissance, integration design, kweb language plugin | 23, 24 | IDE (needs Kekenik-Code access) |
| 28 | Kekenik-Code: new kweb project, project model, build errors, run | 27 | IDE (needs Kekenik-Code access) |
| 29 | Kekenik-Code: kweb language server profile — completion, diagnostics, semantic highlighting | 28 | IDE (needs Kekenik-Code access) |
| 30 | Kekenik-Code: real-time kweb live preview, inspector and design surface | 29, 21 | IDE (needs Kekenik-Code access) |
| 31 | Kekenik-Code: debugging, run-time hot reload, polish, Windows release checklist | 30 | IDE (needs Kekenik-Code access) |
| 99 | Reusable audit: verify PROGRESS.md against reality, finish partials, refresh support matrix | — | reusable audit |

Dependency edges (A --> B means B needs A): 01; 01 --> 02; 01 --> 03; 01 --> 04; 03 --> 05; 04 --> 05; 04 --> 06; 05 --> 06; 06 --> 07; 07 --> 08; 02 --> 09; 08 --> 09; 09 --> 10; 10 --> 11; 11 --> 12; 12 --> 13; 13 --> 14; 13 --> 15; 13 --> 16; 13 --> 17; 16 --> 18; 18 --> 19; 19 --> 20; 20 --> 21; 04 --> 22; 03 --> 22; 20 --> 22; 22 --> 23; 21 --> 24; 23 --> 24; 24 --> 25; 25 --> 26; 23 --> 27; 24 --> 27; 27 --> 28; 28 --> 29; 29 --> 30; 21 --> 30; 30 --> 31

Run prompts in numeric order. Prompt 99 may be run at any time after 01.
