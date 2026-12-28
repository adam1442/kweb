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

`tests/Kweb.Layout.Tests/Wpt/*.html` are copies (with an added provenance comment) of check-layout tests from the same
repository at commit `5967c3ce7f835c31e52b70f2e44d758095873353`, listed in `MANIFEST.txt` there. BSD 3-Clause; full text in
[`tests/Kweb.Layout.Tests/Wpt/LICENSE.md`](tests/Kweb.Layout.Tests/Wpt/LICENSE.md). Not shipped in any package.

## @webref/css (generated registry)

`src/Kweb.Style/Generated/PropertyRegistry.g.cs` is generated from the committed snapshot of @webref/css 8.8.4 (MIT, see
`tools/matrix/snapshot/LICENSE-webref.txt`) by `tools/gen-properties`, with the overrides in `tools/gen-properties/overrides.json`.

## User agent style sheet and predefined counter styles (prompt 07)

`src/Kweb.Style/ua/html.css` is embedded in Kweb.Style and contains rules derived from the Rendering section of the WHATWG
HTML Standard (https://html.spec.whatwg.org/multipage/rendering.html), modified to match Chromium's computed values.
The standard is CC BY 4.0; portions incorporated into source code are under the BSD 3-Clause License:

Copyright © WHATWG (Apple, Google, Mozilla, Microsoft). Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions are met: (1) redistributions of source code must retain
the above copyright notice, this list of conditions and the following disclaimer; (2) redistributions in binary form must
reproduce the above copyright notice, this list of conditions and the following disclaimer in the documentation and/or other
materials provided with the distribution; (3) neither the name of the copyright holder nor the names of its contributors may
be used to endorse or promote products derived from this software without specific prior written permission.
THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES,
INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL,
EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF
USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT
LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED
OF THE POSSIBILITY OF SUCH DAMAGE.

`src/Kweb.Style/ua/counter-styles.css` includes material copied from and derived from "CSS Counter Styles Level 3"
(https://www.w3.org/TR/css-counter-styles-3/). Copyright © 2021 World Wide Web Consortium.
https://www.w3.org/copyright/software-license-2023/. It was modified (armenian range, hebrew zero, square symbol,
fallbacks, rules for the algorithmic styles). Licence text: permission to copy, modify and distribute this work, with or
without modification, for any purpose and without fee or royalty is granted provided this notice, pre-existing notices and
a notice of changes are included on all copies. THIS WORK IS PROVIDED "AS IS," AND COPYRIGHT HOLDERS MAKE NO
REPRESENTATIONS OR WARRANTIES, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO, WARRANTIES OF MERCHANTABILITY OR FITNESS
FOR ANY PARTICULAR PURPOSE OR THAT THE USE OF THE SOFTWARE OR DOCUMENT WILL NOT INFRINGE ANY THIRD PARTY PATENTS,
COPYRIGHTS, TRADEMARKS OR OTHER RIGHTS. COPYRIGHT HOLDERS WILL NOT BE LIABLE FOR ANY DIRECT, INDIRECT, SPECIAL OR
CONSEQUENTIAL DAMAGES ARISING OUT OF ANY USE OF THE SOFTWARE OR DOCUMENT. The name and trademarks of copyright holders may
NOT be used in advertising or publicity pertaining to the work without specific, written prior permission.
