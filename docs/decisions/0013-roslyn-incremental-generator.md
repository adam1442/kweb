# ADR-0013: Typed ids through a Roslyn incremental source generator wrapping Kweb.Compiler

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

Typed element access (SPEC §7) must give instant IntelliSense in any IDE.

## Decision

`Kweb.SourceGenerators` is an `IIncrementalGenerator` referencing Microsoft.CodeAnalysis.CSharp 4.14.0 (ADR-0001) and wrapping `Kweb.Compiler`; the MSBuild task is only used for resource embedding.

## Justification

Incremental generators cache between keystrokes and run inside the compiler, so IDEs see generated members immediately.

## Alternatives considered

T4/pre-build codegen files: stale and slow.

## Consequences

None beyond the decision itself.

## Sources

- <https://github.com/dotnet/roslyn/blob/main/docs/features/incremental-generators.md> — incremental generator design (retrieved 2026-12-27)
