# Conformance guide

How parity with Chromium is proven ([SPEC §4 and §6](../SPEC.md), [ADR-0011](../decisions/0011-conformance-chromium-capture.md), [ADR-0019](../decisions/0019-conformance-harness.md)).

## Write a case

1. Create `tests/conformance/cases/<group>/<name>.html` (copy a seed case). Keep it text-free unless text is the point.
2. Fill the `kweb-case` block ([format](../reference/conformance-format.md)): unique `id`, `features[]` (use `#behaviour` suffixes for documented behaviours), `probes`, `styles`.
3. For text use the bundled fonts only (`@font-face` with `../../fonts/...`). Never rely on system fonts. Give `line-height` explicitly unless line-height is what you test.
4. Validate: `cd tests/conformance/chromium && npm ci && node validate.mjs`.
5. Never edit expected results to make a case pass. Loosening a tolerance needs an ADR and an `adr` field; a known divergence becomes an `expectedFailure` case.

## Run

Browser runs are intended for GitHub Actions (`.github/workflows/conformance.yml`): `chromium-capture` captures every case twice (`run-a`, `run-b`), `determinism` compares them with zero tolerance. Locally, where Chromium and its system libraries are installed:

```bash
cd tests/conformance/chromium && npm ci && npx playwright install chromium
node capture.mjs --out ../../../artifacts/run-a/chromium            # optional: --only <id>,<id>
dotnet run --project src/Kweb.Conformance.Compare -c Release -- --reference artifacts/run-a/chromium --candidate artifacts/run-b/chromium --out artifacts/report --strict
```

The agent sandbox has no Chromium by default.

## Read the report

Open `report.html` (artifact `determinism-report`, later `parity-report`): per case the verdict, findings with deltas and limits, per-probe maximum box deltas, and reference / candidate / diff images (red = counted pixel, yellow = anti-aliasing only). The same table appears in the job's step summary.

## How a feature becomes `supported`

`tools/matrix` computes statuses; hand-edited statuses are rejected by `verify`.

1. Cases link features through `features[]`. `docs/support-matrix/behaviours.json` lists the documented behaviour ids per feature (added by the feature's prompt).
2. A kweb run produces a report with candidate engine `kweb` (job `kweb-run`, prompt 09+). Chromium-vs-Chromium reports never promote anything.
3. `dotnet run --project tools/matrix -- compute --reports <report.json>` then `render`. `supported` = at least one linked case, all linked cases pass, behaviour list non-empty and every behaviour has a passing case; `partial` = some pass; otherwise `not-supported`. An expected-failure case that unexpectedly passes is an error.
4. `verify --reports ...` runs in CI and fails when any file claims more than the results prove.

To refresh the inventory from webref: change `tools/matrix/snapshot/VERSIONS.json`, run `tools/matrix/update-snapshot.sh`, then `import-webref`, `compute`, `render` (see [ADR-0019](../decisions/0019-conformance-harness.md)).

## Adding the kweb job

Comments at the top of `conformance.yml` show the `kweb-run` job: download `chromium-captures`, run the kweb runner into `artifacts/kweb`, run the comparer with `--reference artifacts/run-a/chromium --candidate artifacts/kweb`, then `compute` and `verify` with the report.

## Local parity without a browser

Download the `chromium-captures` artifact of a CI run of the same cases, then run the runner (see
`docs/reference/painting.md`), the comparer (`--reference <artifact>/run-a/chromium --candidate <dir> --out <report dir>`)
and `python3 tools/parity-gate.py <report dir>/report.json tests/conformance/known-gaps/kweb.txt`.

## Web fonts and determinism

After `document.fonts.ready` the capture rebuilds the layout tree once, so that no Blink decision made with a fallback
font survives into the measurements.

The capture also writes `font-metrics-chromium.txt` and the kweb runner `font-metrics.txt` (ascent, descent, line gap of
every bundled font). They are diagnostics for 1px differences, printed side by side by the `compare` job, never compared.

## Updating the committed support matrix

Take `parity/report.json` of a CI `compare` job, run `python3 tools/slim-report.py <report.json>
tests/conformance/evidence/kweb-parity.json`, then `matrix compute --reports <report.json>` and `matrix render`. CI
verifies the committed files against its own fresh report; `lastVerified` may be older than that run, never newer.
