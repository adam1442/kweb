# ADR-0018: Tests run on Microsoft.Testing.Platform (xUnit v3) through `dotnet test --project`

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

With SDK 11.0.101 and xunit.v3 4.0.4 the first `dotnet test tests/...` failed with: 'Testing with VSTest target is no longer supported by Microsoft.Testing.Platform on .NET 10 SDK and later. If you use dotnet test, you should opt-in to the new dotnet test experience.'

## Decision

`global.json` contains `"test": { "runner": "Microsoft.Testing.Platform" }`. Test projects are executables (`OutputType Exe`) referencing only `xunit.v3`; `Microsoft.NET.Test.Sdk` and `xunit.runner.visualstudio` stay pinned in `Directory.Packages.props` but are not referenced. Test projects are run one at a time with `dotnet test --project <path> -c Release --no-build`.

## Justification

Microsoft's documentation describes MTP mode as the .NET 10+ experience that needs no VSTest packages, and the SDK enforces it for MTP applications. Verified by running 649 tests successfully (see PROGRESS).

## Alternatives considered

Legacy VSTest mode via `TestingPlatformDotnetTestSupport`: documented as legacy and removed in MTP v2 on .NET 10 SDK.

## Consequences

Later test projects (Avalonia.Headless.XUnit) must be checked for MTP compatibility when they are introduced.

## Sources

- <https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-with-dotnet-test> — VSTest vs MTP modes, global.json runner setting, --project syntax (retrieved 2026-12-27)
