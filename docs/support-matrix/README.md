# Support matrix

The matrix is **computed**, never hand-promoted ([SPEC §5–6](../SPEC.md)). Status values: `supported`, `partial`, `not-supported`. At this stage no feature has a conformance case, so no feature is `supported`; the generator (`tools/matrix`, prompt 02) does not exist yet and no matrix rows have been generated.

## Inputs that exist

- [`priority.json`](priority.json): ranked tiers P0–P3 for CSS properties (812 Chrome use counters), HTML elements, selectors, units, layout methods and at-rules, with cited sources. Method, limits and licences: [ADR-0003](../decisions/0003-usage-priority.md).

## Planned feature ids

`html:<element>`, `css:<property>`, `css-selector:<name>`, `css-at-rule:<name>`, `dom-event:<name>`; each row will link to conformance case ids (see [ARCHITECTURE §5](../ARCHITECTURE.md)).
