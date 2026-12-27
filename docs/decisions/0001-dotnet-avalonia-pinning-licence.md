# ADR-0001: .NET 11 and newest stable Avalonia, centrally pinned; MIT licence

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

SPEC §2 requires .NET 11 and the newest stable Avalonia with reproducible builds. SPEC statements about versions were written earlier and must be re-checked, not trusted. Floating versions make CI results depend on the day a build runs.

## Decision

1. `global.json` pins SDK **11.0.101** with `rollForward: latestPatch` and `allowPrerelease: false`. Release metadata (`releases.json` for channel 11.0) reported `latest-sdk` 11.0.101, `support-phase` active, release-type STS, release date 2026-12-08, EOL 2028-11-14.
2. All package versions live in `Directory.Packages.props` (`ManagePackageVersionsCentrally`, `CentralPackageTransitivePinningEnabled`). A project never puts `Version=` on a `PackageReference`.
3. `Directory.Build.props` sets `net11.0`, nullable, warnings as errors, `AnalysisLevel=latest-all`, deterministic builds, `ContinuousIntegrationBuild` on GitHub Actions, `PublishRepositoryUrl` and `EmbedUntrackedSources` (SourceLink inputs). Whether SDK-bundled SourceLink produces a correct source link in the embedded PDB was **not verified** in prompt 01 (listed in `docs/MANUAL_CHECKS.md`).
4. `nuget.config` clears all sources and uses only nuget.org with package source mapping (`*` -> nuget.org).
5. kweb is licensed **MIT** (Avalonia, SkiaSharp, StreamJsonRpc, Roslyn and BenchmarkDotNet are MIT per their nuspec `license` expression; xUnit is Apache-2.0).
6. The test runner is Microsoft.Testing.Platform (ADR-0018).

Pinned versions (newest stable on nuget.org on 2026-12-27, each from the flat-container index `https://api.nuget.org/v3-flatcontainer/<lowercase id>/index.json`):

| Package | Pinned | Newest stable seen | Note |
|---|---|---|---|
| `Avalonia` | 12.2.2 | 12.2.2 (stable = latest) | UI platform |
| `Avalonia.Skia` | 12.2.2 | 12.2.2 | Skia renderer; depends on SkiaSharp 3.119.4 |
| `Avalonia.Headless` | 12.2.2 | 12.2.2 | headless rendering for the conformance runner |
| `Avalonia.Headless.XUnit` | 12.2.2 | 12.2.2 | xUnit integration for headless UI tests (pinned for later prompts, not referenced yet) |
| `Avalonia.Themes.Fluent` | 12.2.2 | 12.2.2 | theme for sample/preview apps |
| `Avalonia.Desktop` | 12.2.2 | 12.2.2 | desktop head for apps |
| `SkiaSharp` | 3.119.4 | 4.159.0 (stable on NuGet) | the version declared as a dependency in the Avalonia.Skia 12.2.2 nuspec; the newer 4.x line is not used because Avalonia.Skia 12.2.2 is built against 3.119.4 (4.x compatibility was not verified) |
| `Microsoft.CodeAnalysis.CSharp` | 4.14.0 | 5.13.0 | generator-compatible: Roslyn 4.14 is the version shipped with Visual Studio 2022 17.14 / .NET 9 SDK; Roslyn 5.0 ships with VS 2026 / .NET 10. A source generator compiled against 4.14 loads in both; one compiled against 5.x does not load in 4.14 hosts |
| `Microsoft.CodeAnalysis.PublicApiAnalyzers` | 5.6.0 | 5.6.0 (a 5.11.0 pre-release exists and is not used) | public API tracking |
| `StreamJsonRpc` | 2.26.154 | 2.26.154 | JSON-RPC for LSP server and preview host |
| `Microsoft.VisualStudio.LanguageServer.Protocol` | 17.2.8 | 17.2.8 | LSP type definitions (not requested by the prompt text list but required by ADR-0015) |
| `BenchmarkDotNet` | 0.15.8 | 0.15.8 (0.16.0-preview.2 exists, not used) | micro-benchmarks for PERF budgets |
| `xunit.v3` | 4.0.4 | 4.0.4 | unit tests (Apache-2.0) |
| `xunit.runner.visualstudio` | 4.0.2 | 4.0.2 | pinned; not referenced because tests run in Microsoft.Testing.Platform mode (ADR-0018) |
| `Microsoft.NET.Test.Sdk` | 18.13.0 | 18.13.0 | pinned; not referenced because tests run in Microsoft.Testing.Platform mode (ADR-0018) |

`Avalonia.Skia` 12.2.2 declares dependencies SkiaSharp 3.119.4, SkiaSharp.NativeAssets.Linux 3.119.4, SkiaSharp.NativeAssets.WebAssembly 3.119.4 and Avalonia 12.2.2 (nuspec). `Avalonia.Headless` 12.2.2 depends on Avalonia.Fonts.Inter and Avalonia.HarfBuzz 12.2.2.

## Justification

Central pinning gives one place to upgrade and identical results locally and in CI. The SPEC expected Avalonia 12.2.2 and that is what NuGet reports as newest stable today, so the SPEC value was confirmed rather than assumed. Choosing the Roslyn version by host compatibility (not "newest") avoids generators that fail to load in older IDE hosts. MIT is compatible with all runtime dependencies and encourages adoption.

## Alternatives considered

- Floating versions (`*`): non-reproducible.
- Roslyn 5.13.0 for generators: would not load in hosts that ship Roslyn 4.x (see table).
- SkiaSharp 4.159.0: newer, but not the version Avalonia.Skia 12.2.2 was built against.
- GPL/AGPL: blocks commercial use of apps built with kweb.

## Consequences

Upgrades must re-run the version lookup and update this ADR (or add a superseding one). NuGet audit warnings are errors because of `TreatWarningsAsErrors`; a newly published advisory can turn CI red and must be handled by upgrading or recording a justified suppression.

## Sources

- <https://builds.dotnet.microsoft.com/dotnet/release-metadata/11.0/releases.json> — SDK 11.0.101, runtime 11.0.1, release dates, support phase (retrieved 2026-12-27)
- <https://builds.dotnet.microsoft.com/dotnet/release-metadata/releases-index.json> — channel list (11.0 active STS, 10.0 active) (retrieved 2026-12-27)
- <https://api.nuget.org/v3-flatcontainer/avalonia/index.json> — newest stable Avalonia 12.2.2; same for Skia, Headless, Headless.XUnit, Themes.Fluent, Desktop (retrieved 2026-12-27)
- <https://api.nuget.org/v3-flatcontainer/skiasharp/index.json> — newest stable 4.159.0 (3.119.4 chosen, see table) (retrieved 2026-12-27)
- <https://api.nuget.org/v3-flatcontainer/xunit.v3/index.json> — 4.0.4 (retrieved 2026-12-27)
- <https://api.nuget.org/v3-flatcontainer/xunit.runner.visualstudio/index.json> — 4.0.2 (retrieved 2026-12-27)
- <https://api.nuget.org/v3-flatcontainer/microsoft.net.test.sdk/index.json> — 18.13.0 (retrieved 2026-12-27)
- <https://api.nuget.org/v3-flatcontainer/microsoft.codeanalysis.csharp/index.json> — newest 5.13.0; 4.14.0 chosen (retrieved 2026-12-27)
- <https://api.nuget.org/v3-flatcontainer/microsoft.codeanalysis.publicapianalyzers/index.json> — 5.6.0 stable (retrieved 2026-12-27)
- <https://api.nuget.org/v3-flatcontainer/streamjsonrpc/index.json> — 2.26.154 (retrieved 2026-12-27)
- <https://api.nuget.org/v3-flatcontainer/benchmarkdotnet/index.json> — 0.15.8 stable (retrieved 2026-12-27)
- <https://api.nuget.org/v3-flatcontainer/microsoft.visualstudio.languageserver.protocol/index.json> — 17.2.8 (retrieved 2026-12-27)
- <https://api.nuget.org/v3-flatcontainer/avalonia.skia/12.2.2/avalonia.skia.nuspec> — Avalonia.Skia dependency list, MIT licence expression (retrieved 2026-12-27)
- <https://github.com/dotnet/roslyn/blob/main/docs/wiki/NuGet-packages.md> — Roslyn 4.14 = VS 2022 17.14 / .NET 9; Roslyn 5.0 = VS 2026 18.0 / .NET 10 (retrieved 2026-12-27)
- <https://learn.microsoft.com/en-us/nuget/consume-packages/central-package-management> — central package management and transitive pinning (retrieved 2026-12-27)
- <https://avaloniaui.net/blog/release-12-2> — Avalonia 12.2 release notes (FlexPanel moved into core) (retrieved 2026-12-27)
