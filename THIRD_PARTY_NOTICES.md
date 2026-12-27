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
