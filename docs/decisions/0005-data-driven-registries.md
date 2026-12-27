# ADR-0005: Property and element data come from data, not hand-typed tables

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

SPEC §5 requires a matrix row for every element, property, pseudo-class, at-rule and event. Hand-typed lists omit things.

## Decision

Property, element, selector and at-rule inventories are generated from machine-readable data (w3c/webref; MDN browser-compat-data as a cross-check) by `tools/matrix` and the registry generator in later prompts. Each imported dataset's licence is read and recorded in `THIRD_PARTY_NOTICES.md` before the first import. Nothing from these datasets is imported in prompt 01.

## Justification

GitHub's licence API reports **w3c/webref: MIT** and **mdn/browser-compat-data: CC0-1.0** (checked today). These are repository-level declarations; the exact licence text and per-file notices must be read again at import time (not done yet). The Web Platform Tests repository reported `NOASSERTION` in the API (the BSD-3 statement in ARCHITECTURE §5 was not verified here and must be checked before importing any WPT file).

## Alternatives considered

Hand-maintained lists: incomplete and not auditable.

## Consequences

Prompts that import data must add a notice entry and verify the licence text first.

## Sources

- <https://github.com/w3c/webref> — data source; licence MIT per GitHub API (retrieved 2026-12-27)
- <https://github.com/mdn/browser-compat-data> — cross-check data; CC0-1.0 per GitHub API (retrieved 2026-12-27)
- <https://github.com/web-platform-tests/wpt> — reftest source; licence to be verified before import (retrieved 2026-12-27)
