# ADR-0016: Kekenik integration as a Tier-A built-in plugin plus minimal host extensions

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

kweb should be supported in Kekenik-Code the way Visual Studio supports WPF (SPEC §9).

## Decision

Integration is a built-in plugin (`kekenik.kweb`) plus small host contributions reusing the existing LSP, run/build, template and preview-session layers. The facts about the plugin tiers come from ARCHITECTURE §8 (owner-supplied) and are **re-verified in prompt 27**; the IDE repository was not read in prompt 01.

## Justification

Keeps the IDE core clean and lets the plugin be disabled in safe mode.

## Alternatives considered

Forking IDE core files everywhere.

## Consequences

Unverified assumptions about Kekenik's plugin tiers could change this ADR.

## Sources

- <https://github.com/adam1442/Kekenik-Code> — IDE repository (retrieved 2026-12-27)
