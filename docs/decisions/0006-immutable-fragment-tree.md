# ADR-0006: Immutable fragment tree between layout and paint

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

Layout output is consumed by painting, hit testing, accessibility and the conformance comparer.

## Decision

`Kweb.Layout` produces an immutable `Fragment` tree (never mutated after publication). `Kweb.Paint` and hit testing read it; scroll offsets live outside it in `ScrollState`.

## Justification

Immutability makes repaint thread-safe, hit testing cheap, the fragment rects directly comparable to Chromium's `getBoundingClientRect` values, and allows layout on a background thread later without an API change. The study of WebScene (ADR-0002) shows the same separation (presenters traverse immutable scene tables, never live DOM objects).

## Alternatives considered

Mutating boxes during paint: races, no stable snapshot for comparison.

## Consequences

Incremental layout must produce new fragments by structural sharing; this has to be measured against the PERF budgets.

## Sources

- <https://raw.githubusercontent.com/SceneTech/WebScene/main/README.md> — architecture section: immutable scene diffs and presenters (idea only, ADR-0002) (retrieved 2026-12-27)
