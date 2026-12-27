# ADR-0010: Release = generated C# builders; Debug/Preview = runtime interpreter

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

Fast hot reload needs no C# compile for markup/style edits; shipped apps should not parse at runtime and must be AOT/trim friendly (SPEC §8).

## Decision

Two modes feed the same DOM builder API: Release uses compiler-generated C# (no reflection); Debug/Preview interprets the same Syntax trees. A test asserts both build identical DOMs.

## Justification

Both goals are met without compromising either. Native AOT restricts reflection, so generated code is required for Release.

## Alternatives considered

Interpreter only (startup cost, trimming issues); compile only (slow edit loop).

## Consequences

None beyond the decision itself.

## Sources

- <https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/> — Native AOT deployment and its limits (reflection) (retrieved 2026-12-27)
