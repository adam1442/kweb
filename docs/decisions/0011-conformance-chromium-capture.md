# ADR-0011: Conformance by Chromium capture and kweb capture compared in .NET

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

Parity (SPEC §4) must be proven by data that CI can regenerate.

## Decision

Playwright Chromium extracts boxes, computed style and a PNG; the kweb headless runner produces the same JSON and PNG; a .NET comparer applies tolerances and writes the report; `tools/matrix` computes support status from results. Runs only in GitHub Actions (no browser in the authoring sandbox).

## Justification

Repeatable data instead of manual review; Chromium version is pinned by the Playwright version.

## Alternatives considered

Manual visual review: not repeatable.

## Consequences

Unlike WebScene (ADR-0002), the Chromium comparison gates support claims here.

## Sources

- <https://playwright.dev> — browser automation used for capture (retrieved 2026-12-27)
- <https://github.com/web-platform-tests/wpt> — source of imported reftests (licence verified before import, see ADR-0005) (retrieved 2026-12-27)
