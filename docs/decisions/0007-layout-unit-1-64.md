# ADR-0007: LayoutUnit is fixed point 1/64 px stored in int32

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

Box positions must round like Chromium to meet the 0.5 px tolerance (SPEC §4) and avoid floating-point drift.

## Decision

`LayoutUnit` is an `int32` with 6 fractional bits (1/64 px), saturating on overflow.

## Justification

Verified in Chromium's source: `layout_unit.h` contains the comment 'of 1/64 of a pixel in an `int32_t` storage.' and `using LayoutUnit = FixedPoint<6, int32_t>;` (main branch, mirrored on GitHub and googlesource). Using the same grid makes rounding match.

## Alternatives considered

`double` layout: drift and mismatching rounding.

## Consequences

Chromium also has `TextRunLayoutUnit` (16 fractional bits) and `InlineLayoutUnit` (16 bits, int64) in the same file; inline layout (prompt 10) must decide whether to follow them and record an ADR.

## Sources

- <https://raw.githubusercontent.com/chromium/chromium/main/third_party/blink/renderer/platform/geometry/layout_unit.h> — LayoutUnit = FixedPoint<6, int32_t>; 1/64 px (retrieved 2026-12-27)
- <https://chromium.googlesource.com/chromium/src/+/main/third_party/blink/renderer/platform/geometry/layout_unit.h> — same file on the canonical host (retrieved 2026-12-27)
