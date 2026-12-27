# Support matrix

The matrix is **computed**, never hand-promoted ([SPEC §5–6](../SPEC.md), [ADR-0019](../decisions/0019-conformance-harness.md)). Status values: `supported`, `partial`, `not-supported`.

## Files

- [`features.json`](features.json): one row per HTML element, CSS property, pseudo-class, pseudo-element, combinator and at-rule of the w3c/webref snapshot, with `tier` (from [`priority.json`](priority.json)), `status`, linked `tests[]`, generated `notes`, `lastVerified`.
- [`behaviours.json`](behaviours.json): documented behaviour ids per feature (input; added by feature prompts).
- Generated tables: [matrix.md](matrix.md), [html-elements.md](html-elements.md), [css-properties.md](css-properties.md), [css-selectors.md](css-selectors.md), [css-at-rules.md](css-at-rules.md).

## Feature ids

`html:<element>`, `css:<property>`, `css-pseudo-class:<name>`, `css-pseudo-element:<name>`, `css-combinator:<symbol>`, `css-at-rule:<name>`. A conformance case links a feature in `features[]`; `id#behaviour` links a documented behaviour.

## Commands

`dotnet run --project tools/matrix -- import-webref | compute [--reports r.json...] | render | verify [--reports r.json...]`. Only reports whose candidate engine is `kweb` count. At the end of prompt 02 no kweb run exists, so every row is `not-supported`; the seed cases only appear in `tests[]` as linked, not run.
