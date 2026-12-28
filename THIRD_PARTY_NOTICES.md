# Third-party notices

kweb itself is MIT licensed (see [LICENSE](LICENSE)). This file lists third-party components, their licences and how they are used. Licence expressions were read from each package's nuspec on 2026-12-27.

## Components used by the current build

| Component | Version | Licence | Use |
|---|---|---|---|
| xunit.v3 | 4.0.4 | Apache-2.0 | unit tests only; not redistributed |
| Microsoft.CodeAnalysis.PublicApiAnalyzers | 5.6.0 | MIT | build-time analyzer (`PrivateAssets=all`); not redistributed |
| Microsoft.Testing.Platform (transitive of xunit.v3) | 2.5.3 | MIT | test host; not redistributed |

`Kweb.Syntax` has no runtime package dependencies.

## Pinned for later prompts (not yet referenced by any project)

Avalonia family 12.2.2, SkiaSharp 3.119.4, StreamJsonRpc 2.26.154, BenchmarkDotNet 0.15.8, Microsoft.CodeAnalysis.CSharp 4.14.0: MIT per nuspec. Microsoft.VisualStudio.LanguageServer.Protocol 17.2.8: licence expression absent in the nuspec; read the licence before referencing it (ADR-0015). xunit.runner.visualstudio 4.0.2: Apache-2.0. Microsoft.NET.Test.Sdk 18.13.0: MIT.

## Data and code studied but not copied

- HtmlML / SceneTech WebScene: MIT with a Restricted Party Clause naming AvaloniaUI OÜ. **No code, tests or text copied** ([ADR-0002](docs/decisions/0002-htmlml-study-copy-nothing.md)).
- Chrome Platform Status use counters and the HTTP Archive Web Almanac (Apache-2.0): only numeric facts and property names are reproduced in `docs/support-matrix/priority.json`, with attribution ([ADR-0003](docs/decisions/0003-usage-priority.md)).
- w3c/webref (MIT per GitHub) and mdn/browser-compat-data (CC0-1.0 per GitHub): not imported yet ([ADR-0005](docs/decisions/0005-data-driven-registries.md)).

## Conformance harness (prompt 02)

| Component | Version | Licence | Use |
|---|---|---|---|
| @playwright/test (Playwright) | 1.66.1 | Apache-2.0 | Chromium capture in CI and local runs; not redistributed |
| ajv | 8.21.0 | MIT | JSON schema validation of cases/results; not redistributed |
| SkiaSharp + SkiaSharp.NativeAssets.Linux.NoDependencies | 3.119.4 | MIT | PNG decode/encode in `Kweb.Conformance.Compare` (internal tool) |
| Noto Sans (Regular, Bold, Italic), Noto Sans Mono (Regular) | NotoSans-v2.015, NotoSansMono-v2.015 (notofonts/latin-greek-cyrillic) | SIL OFL 1.1 | test fonts in `tests/conformance/fonts/` (licence files `OFL-*.txt` next to them) |
| Vazirmatn Regular | v33.003 (rastikerdar/vazirmatn) | SIL OFL 1.1 | test font in `tests/conformance/fonts/` |
| w3c/webref data via @webref/css 8.8.4 and @webref/elements 2.9.2 | snapshot in `tools/matrix/snapshot/` | MIT (`LICENSE-webref.txt`) | feature inventory of the support matrix |

Licence expressions are those declared by the packages/repositories (npm manifests, GitHub licence API) and the licence files shipped with the fonts, read on 2026-12-27. Playwright and ajv licences are from their npm manifests and were not re-read in their repositories.

## HTML parser data and test corpus (prompt 03)

- `src/Kweb.Syntax/Html/NamedCharacterReferences.Generated.cs`, `HtmlForeignTables.Generated.cs` and `HtmlQuirks.Generated.cs` are generated from tables of the WHATWG HTML Living Standard (https://html.spec.whatwg.org/, including `entities.json`), Copyright © WHATWG (Apple, Google, Mozilla, Microsoft), licensed under CC BY 4.0 (see https://whatwg.org/ and the licence notice of the standard).
- The html5lib-tests corpus (https://github.com/html5lib/html5lib-tests, MIT licence) is downloaded by `tools/fetch-testdata.sh` into the gitignored `tests/testdata/`; it is not redistributed in this repository.

## CSS parser test corpus (prompt 04)

- The css-parsing-tests corpus (https://github.com/SimonSapin/css-parsing-tests, Simon Sapin, dedicated to the public domain under CC0 1.0; the repository `LICENSE` reads "Written in 2013 by Simon Sapin ... dedicated ... to the public domain worldwide") is downloaded at a pinned commit by `tools/fetch-testdata.sh` into the gitignored `tests/testdata/`; it is not redistributed in this repository.


## web-platform-tests (test data only)

`tests/Kweb.Style.Tests/wpt/layer-basic.html`, `layer-important.html` and `layer-vs-inline-style.html` are unmodified
copies from `css/css-cascade/` of https://github.com/web-platform-tests/wpt at commit
`afc95417eede8a4adacc640c8e6434f409cf257a`. BSD 3-Clause, Copyright web-platform-tests contributors; full text in
[`tests/Kweb.Style.Tests/wpt/LICENSE.md`](tests/Kweb.Style.Tests/wpt/LICENSE.md). Not shipped in any package.

## @webref/css (generated registry)

`src/Kweb.Style/Generated/PropertyRegistry.g.cs` is generated from the committed snapshot of @webref/css 8.8.4 (MIT, see
`tools/matrix/snapshot/LICENSE-webref.txt`) by `tools/gen-properties`, with the overrides in `tools/gen-properties/overrides.json`.
