# ADR-0003: Feature order by real-world usage

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

SPEC §5 orders work by real-world usage. This ADR records the sources actually read and how the ranked tiers in `docs/support-matrix/priority.json` were produced.

## Decision

Tiers P0–P3 are stored in `docs/support-matrix/priority.json` (schema 1, generated 2026-12-27). Later prompts and the support-matrix generator read that file.

**Method.** (1) Tier membership follows the explicit feature groups of SPEC §5. (2) CSS properties not named in SPEC §5 are tiered by Chrome use-counter share: >= 5 % of page loads P1, >= 0.5 % P2, otherwise P3 (a documented heuristic, not a measurement). (3) Vendor-prefixed properties are P3 except `-webkit-line-clamp` and `-webkit-box-orient` (P2) which Chromium still needs (SPEC §1). (4) Percentages are copied from the sources; unmeasured fields are `null` or absent, never estimated.

**Sources actually used.**
- Chrome Platform Status CSS property use counters: JSON `https://chromestatus.com/data/csspopularity`, most recent day in the file 2026-12-25; 812 properties/counters on that day. Counts per tier in the file: P0 106, P1 244, P2 285, P3 177. Top of the ranking: display 93.06 %, width 92.19 %, height 91.65 %, margin 90.71 %, position 90.42 %, padding 90.16 %, color 89.89 %, border 89.02 %.
- HTTP Archive Web Almanac **2022 CSS** chapter (selectors, units, `calc()`, colours, layout methods, media features, transitions). The CSS chapter of the 2025 Almanac exists in the repository only as an empty stub (front matter, no text), and the 2024 Almanac contains no CSS chapter, so 2022 is the newest CSS chapter with data. This is a limitation: 2022 figures are four years old (e.g. grid was used on 12 % of mobile pages then).
- HTTP Archive Web Almanac **2024 Markup** chapter (element frequencies, attributes, button types, custom elements). Only five per-element frequencies are given as numbers (div 28.7 %, a 12.6 %, span 11.2 %, li 7.7 %, script 3.9 % of all elements on mobile); the rest of the top 15 appears only as a range, which the file keeps as a range.
- The Almanac repository and chapters are licensed under Apache-2.0 (repository README, GitHub licence API). Only numeric facts are reproduced, with attribution; text is paraphrased. Chrome Platform Status terms of use were not reviewed: only numbers are used, with attribution.

**Observations that feed later prompts.** Flexbox was on 74 % of mobile pages in 2022 (grid 12 %), tables and floats are still on ~80–90 % of pages, so table and float layout are not optional for real pages. `::before`/`::after` are on ~40 % of pages although SPEC §5 lists them as P1; prompt 07 should schedule them early. Percentages in `calc()` (42 %) and `px` (71 %) show where `calc()` support matters first.

## Justification

Ordering by measured usage maximises early usefulness and avoids spending effort on rare features (`writing-mode`) before the common ones (`flex`, `position`) are exact.

## Alternatives considered

- Alphabetical or spec order: delays the features pages actually use.
- Only the Almanac: data are old for CSS and page-share based; combining with Chrome counters is more current.
- Estimating missing percentages: rejected; unmeasured stays unmeasured.

## Consequences

Refresh `priority.json` when a newer CSS chapter is published or yearly. The generator script is not committed in this prompt; regenerate by repeating the method above (listed under 'not done' in PROGRESS).

## Sources

- <https://chromestatus.com/metrics/css/popularity> — CSS property popularity (HTML page); JSON endpoint /data/csspopularity read (retrieved 2026-12-27)
- <https://chromestatus.com/data/csspopularity> — day_percentage per CSS property, 2026-12-25 data (retrieved 2026-12-27)
- <https://almanac.httparchive.org/en/2022/css> — CSS chapter 2022 (read from the Almanac repository source src/content/en/2022/css.md) (retrieved 2026-12-27)
- <https://almanac.httparchive.org/en/2024/markup> — Markup chapter 2024 (read from src/content/en/2024/markup.md) (retrieved 2026-12-27)
- <https://github.com/HTTPArchive/almanac.httparchive.org/tree/main/src/content/en/2025> — 2025 css.md is an unpublished stub; no 2024 css.md (retrieved 2026-12-27)
- <https://github.com/HTTPArchive/almanac.httparchive.org> — Apache-2.0 licence statement (retrieved 2026-12-27)
