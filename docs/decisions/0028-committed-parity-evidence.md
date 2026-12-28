# ADR-0028: Committed parity evidence for the support matrix

- **Status:** Accepted
- **Date:** 2026-12-28

## Context

The matrix is computed from comparer reports (ADR-0019), but `Kweb.Matrix.Tests` checks the committed files in a job
without a browser, and `lastVerified` (the date of the report) made every committed file stale on the next day.

## Decision

1. `tests/conformance/evidence/kweb-parity.json` holds the case ids, verdicts and features of the report the committed
   matrix was computed from (`tools/slim-report.py`). The unit tests verify against it.
2. The CI `compare` jobs still verify the committed files against their own fresh report, so edited evidence cannot
   promote a feature.
3. `matrix verify` accepts a committed `lastVerified` that is older than the report's date, and rejects a newer one.

## Justification

Statuses stay computed and CI-proven while the unit test stays hermetic. A date is not a capability claim.

## Alternatives considered

- Removing `lastVerified`: loses information the specification asks for.
- Skipping the committed-matrix test without a report: a disabled check.

## Consequences

Whenever cases or results change, the evidence and matrix must be regenerated together.

## Sources

- `tools/matrix/Verifier.cs`, `tools/matrix/StatusComputer.cs` in this repository (no external facts; retrieved 2026-12-28)
