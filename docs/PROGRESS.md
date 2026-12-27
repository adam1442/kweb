# Progress ledger (docs/PROGRESS.md)

One section per prompt. State is `not-started | done | partial | blocked`. "Verified" means a command output or CI run proves it; anything else is "not verified". See [PROMPTS.md](PROMPTS.md) for the plan and dependencies.

## Prompt 01 — Bootstrap repository, central pinning, docs, HtmlML study, CI

- State: `partial` (work in progress: first CI run not yet read; this section is rewritten before the prompt ends)


## Prompt 02 — Conformance harness: Chromium capture, comparer, matrix tool

- State: `not-started`
- Depends on: 01

## Prompt 03 — Kweb.Syntax: error-tolerant HTML5 tokenizer and tree builder

- State: `not-started`
- Depends on: 01

## Prompt 04 — Kweb.Syntax: CSS tokenizer, parser, selectors, at-rules

- State: `not-started`
- Depends on: 01

## Prompt 05 — Kweb.Dom: DOM, selector matching, event dispatch

- State: `not-started`
- Depends on: 03, 04

## Prompt 06 — Kweb.Style: property registry, values, cascade, computed style

- State: `not-started`
- Depends on: 04, 05

## Prompt 07 — UA stylesheet, pseudo-classes/elements, counters, media/supports/container queries

- State: `not-started`
- Depends on: 06

## Prompt 08 — Kweb.Layout: box tree, LayoutUnit, block layout, floats

- State: `not-started`
- Depends on: 07

## Prompt 09 — Kweb.Paint, Kweb.Avalonia host and headless runner — first Chromium parity

- State: `not-started`
- Depends on: 02, 08

## Prompt 10 — Inline formatting, text shaping, line breaking, text painting

- State: `not-started`
- Depends on: 09

## Prompt 11 — Flexbox (CSS Flexible Box Layout) with Chromium parity

- State: `not-started`
- Depends on: 10

## Prompt 12 — CSS Grid Layout with Chromium parity

- State: `not-started`
- Depends on: 11

## Prompt 13 — Positioning, stacking, overflow and scrolling

- State: `not-started`
- Depends on: 12

## Prompt 14 — Table layout (fixed and auto) with Chromium parity

- State: `not-started`
- Depends on: 13

## Prompt 15 — Transforms, transitions, animations, filters, clip-path, masks

- State: `not-started`
- Depends on: 13

## Prompt 16 — Input pipeline, focus, forms and form controls

- State: `not-started`
- Depends on: 13

## Prompt 17 — Images, backgrounds, object-fit, SVG

- State: `not-started`
- Depends on: 13

## Prompt 18 — Fonts, bidi, RTL and complete Persian text support

- State: `not-started`
- Depends on: 16

## Prompt 19 — Compiler, MSBuild package, source generator, typed element ids, code-behind

- State: `not-started`
- Depends on: 18

## Prompt 20 — Components, data binding, control flow, testing helpers

- State: `not-started`
- Depends on: 19

## Prompt 21 — Out-of-process previewer, protocol and hot reload

- State: `not-started`
- Depends on: 20

## Prompt 22 — Language server core: protocol, workspace, diagnostics, formatting, packaging

- State: `not-started`
- Depends on: 04, 03, 20

## Prompt 23 — Language server intelligence: completion, hover, navigation, rename, semantic tokens

- State: `not-started`
- Depends on: 22

## Prompt 24 — dotnet new templates, NuGet packages, CLI, release pipeline

- State: `not-started`
- Depends on: 21, 23

## Prompt 25 — Complete documentation site and fully computed support matrix

- State: `not-started`
- Depends on: 24

## Prompt 26 — Hardening: accessibility, performance budgets, fuzzing, AOT, cross-platform CI

- State: `not-started`
- Depends on: 25

## Prompt 27 — Kekenik-Code: reconnaissance, integration design, kweb language plugin

- State: `not-started`
- Depends on: 23, 24

## Prompt 28 — Kekenik-Code: new kweb project, project model, build errors, run

- State: `not-started`
- Depends on: 27

## Prompt 29 — Kekenik-Code: kweb language server profile — completion, diagnostics, semantic highlighting

- State: `not-started`
- Depends on: 28

## Prompt 30 — Kekenik-Code: real-time kweb live preview, inspector and design surface

- State: `not-started`
- Depends on: 29, 21

## Prompt 31 — Kekenik-Code: debugging, run-time hot reload, polish, Windows release checklist

- State: `not-started`
- Depends on: 30

## Audit (prompt 99) — Reusable audit: verify PROGRESS.md against reality, finish partials, refresh support matrix

- State: `not-started`
