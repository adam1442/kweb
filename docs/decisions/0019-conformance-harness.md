# ADR-0019: Conformance harness — capture flags, comparer algorithm, fonts, webref snapshot

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

Prompt 02 builds the proof-of-parity foundation required by SPEC §4 and §6 and ADR-0011: Playwright/Chromium capture, a .NET comparer, bundled fonts and a matrix generator. Chromium exists only in GitHub Actions for the real runs; the authoring sandbox happened to allow a local Playwright Chromium after installing system libraries, which was used for an additional local check (see PROGRESS).

## Decision

1. **Playwright 1.66.1** (exact pin in `tests/conformance/chromium/package.json` plus lockfile; `npm view @playwright/test dist-tags` showed `latest = 1.66.1` on 2026-12-27). Chromium build recorded in every result (`engine.version`, locally 161.0.8219.4). `ajv` 8.21.0 validates the JSON schemas.
2. **Launch flags:** `--font-render-hinting=none --disable-lcd-text --force-color-profile=srgb --disable-gpu --disable-skia-runtime-opts --disable-field-trial-config --disable-background-networking`. `--hide-scrollbars` is not used (scrollbar geometry is part of the box model). `--disable-font-subpixel-positioning` is deliberately **not** used: kweb must reproduce fractional glyph advances, so the reference keeps Chromium's default positioning. Context: DPR from the case, `colorScheme: light`, `reducedMotion: no-preference`, locale `en-US`, timezone UTC, service workers blocked. Cases are served from a loopback static server (not `file:`) so `@font-face` loading has normal origin semantics. The flags are the commonly used determinism set reported by Playwright users; their effect is proven here only by the run-versus-run determinism check, not by a cross-machine claim.
3. **Animations** are frozen with an injected style (`animation/transition: none`) unless the case sets `"animations": true`; screenshots use `animations: "disabled"` and `caret: "hide"`.
4. **Comparer (own implementation).** Perceptual distance: squared YIQ distance with the weights of Kotsarenko & Ramos, "Measuring perceived color difference using YIQ NTSC transmission color space in mobile applications", Programación Matemática y Software 2(2), 2010 (0.5053·ΔY² + 0.299·ΔI² + 0.1957·ΔQ²); the YIQ rows are the NTSC transform; alpha is composited on white; the normaliser (maximum over the ±255 cube corners) is derived, and a unit test checks it lies within 35000–35400, consistent with the 35215 quoted for that paper. The SPEC contract is applied literally: a pixel differs when any channel differs by more than the channel delta (24). Anti-aliasing detection follows the idea of V. Vysniauskas, "Anti-aliased pixel and intensity slope detector" (2009): ≤ 2 equal neighbours, both a darker and a brighter neighbour, and the extreme neighbour lies in a flat area in both images; applied only to text cases ("AA-only differences ignored"). No library code was read or copied. The paper and the technique descriptions were not re-fetched in this session; the constants above are from memory of the publications and are validated only by the consistency test above (recorded as an open item in PROGRESS).
5. **Tolerances:** SPEC §4 defaults; a case may tighten freely; any looser value requires an `adr` field (`ADR-NNNN`) else the case fails with category `tolerance`. Strict mode (determinism) is zero tolerance, no AA allowance, expected-failure ignored.
6. **Status rules:** only reports whose candidate engine is `kweb` can promote a status. `supported` needs: ≥ 1 linked case, all linked cases pass, a non-empty documented behaviour list in `docs/support-matrix/behaviours.json`, and a passing case for every behaviour. `unexpected-pass` is an error. Chromium-versus-Chromium reports are ignored by `compute`/`verify`.
7. **Fonts:** Noto Sans Regular/Bold/Italic (unhinted TTF) from release `NotoSans-v2.015` and Noto Sans Mono Regular from `NotoSansMono-v2.015` of `notofonts/latin-greek-cyrillic`; Vazirmatn Regular from `rastikerdar/vazirmatn` tag `v33.003`. All OFL-1.1 (GitHub licence API, and the `OFL.txt` files shipped next to the fonts). SHA-256 values are pinned in `tools/fetch-fonts.sh` (trust on first use: computed on 2026-12-27 from the tagged artefacts; the release zips are pinned too). Noto Sans italic/bold exist as separate files; variable fonts are avoided.
8. **webref data:** committed snapshot `tools/matrix/snapshot/` of `@webref/css` 8.8.4 (`css.json`) and `@webref/elements` 2.9.2 (`html.json`, `html-ruby-extensions.json`), npm integrity values in `VERSIONS.json`. Chosen over fetching at generation time so that the matrix and its tests are reproducible offline and the count test compares against a fixed snapshot; over raw GitHub data because the npm packages are versioned and their guarantees (parseable syntaxes, interfaces) are documented. Licence: MIT (w3c/webref `LICENSE`, copied next to the snapshot; the package manifests also say MIT). Coverage: 142 HTML elements (SVG/MathML elements are out of scope here and will get their own prefixes), 842 properties, 108 pseudo-classes, 49 pseudo-elements, 5 combinators, 55 at-rules. Rows not listed in `priority.json` get tier P3 with `tierBasis` saying so.
9. **Feature id prefixes:** `html:`, `css:`, `css-pseudo-class:`, `css-pseudo-element:`, `css-combinator:`, `css-at-rule:` (supersedes the placeholder `css-selector:` of the matrix README). Case links may carry `#behaviour`. Other prefixes (e.g. `css-unit:`) are accepted in cases but have no matrix row yet.
10. **SkiaSharp** stays at 3.119.4 (ADR-0001); `SkiaSharp.NativeAssets.Linux.NoDependencies` 3.119.4 supplies the Linux native library without fontconfig. NuGet lists newer 4.x versions; they are not used because Avalonia 12.2.2 (still newest stable, re-checked 2026-12-27) depends on 3.119.4.

## Alternatives considered

Playwright's built-in `toHaveScreenshot` comparator (not usable for kweb as candidate and gives no box data); pixelmatch (copying library code is excluded by the prompt; own implementation written); fetching webref at run time (non-reproducible).

## Consequences

Cross-machine pixel identity is not claimed; the determinism job proves same-machine stability only. A Playwright upgrade changes the Chromium build and requires a new ADR note. Behaviour lists must be authored per feature before anything can become `supported`.

## Sources

- <https://www.npmjs.com/package/@playwright/test> and `npm view` dist-tags — version 1.66.1 (retrieved 2026-12-27)
- <https://playwright.dev/docs/api/class-page#page-screenshot> — `animations`, `caret`, `scale` options (checked against the installed `types.d.ts` 2026-12-27)
- <https://github.com/notofonts/latin-greek-cyrillic/releases> — Noto Sans / Noto Sans Mono release assets (retrieved 2026-12-27)
- <https://github.com/rastikerdar/vazirmatn/tree/v33.003> — Vazirmatn font and OFL.txt (retrieved 2026-12-27)
- <https://github.com/w3c/webref/blob/main/LICENSE> — MIT licence text (retrieved 2026-12-27)
- <https://www.npmjs.com/package/@webref/css> and <https://www.npmjs.com/package/@webref/elements> — data packages (retrieved 2026-12-27)
- <https://www.nuget.org/packages/SkiaSharp.NativeAssets.Linux.NoDependencies> — package version list via the NuGet flat container API (retrieved 2026-12-27)
