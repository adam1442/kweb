# ADR-0015: LSP server built on StreamJsonRpc and LSP protocol types

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

The language server (prompt 22/23) needs cancellation, incremental sync and few dependencies.

## Decision

Hand-built server over `StreamJsonRpc` with `Microsoft.VisualStudio.LanguageServer.Protocol` types, unless research in prompt 22 shows a better maintained library. Both are pinned in `Directory.Packages.props` (ADR-0001). StreamJsonRpc is MIT (nuspec). The protocol-types package nuspec declares no licence expression (only the deprecated licenseUrl marker), so its licence must be read before it is referenced.

## Justification

Control over cancellation and incremental sync; fewer transitive dependencies. Maintenance status of the alternative framework was **not** assessed in prompt 01.

## Alternatives considered

OmniSharp C# LSP framework: maintenance to be verified in prompt 22.

## Consequences

None beyond the decision itself.

## Sources

- <https://github.com/microsoft/vs-streamjsonrpc> — StreamJsonRpc repository (retrieved 2026-12-27)
- <https://www.nuget.org/packages/Microsoft.VisualStudio.LanguageServer.Protocol> — protocol types package (retrieved 2026-12-27)
- <https://github.com/OmniSharp/csharp-language-server-protocol> — alternative to evaluate in prompt 22 (retrieved 2026-12-27)
- <https://microsoft.github.io/language-server-protocol/specifications/lsp/3.17/specification/> — LSP 3.17 (retrieved 2026-12-27)
