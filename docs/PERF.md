# Performance budgets

Budgets come from [SPEC §10](SPEC.md). A budget is "met" only with a measurement recorded below (tool, machine, date, commit). Only the HTML parse budget has been measured so far (prompt 03).

| Budget | Target | Measured | Environment | Date | Commit | Status |
|---|---|---|---|---|---|---|
| Parse 1 MB of HTML | < 150 ms | **GitHub Actions ubuntu-latest (CI run of commit 9723d52): median 120.9 ms, min 101.5 ms, max 157.1 ms** (generated 1 000 555-char document, `bench/Kweb.Syntax.Bench -- --quick`, 15 runs after warm-up). Sandbox (2 CPUs, noisy): median 48–103 ms, min 40–50 ms; tokenizer alone 14 ms; with a 1.5 GB `DOTNET_GCHeapHardLimit` median 201 ms | CI: ubuntu-latest, Release, .NET 11.0.101 | 2026-12-27 | 9723d52 | met on CI by median and best run (latest CI run of commit 3df26b1: median 68.6 ms, min 36.2 ms, max 88.7 ms; the figures in this cell are from the earlier commit); the CI gate uses the best of 15 runs. Allocation-bound (~165k tokens, one object per token/node); plan: pool tokens/attribute lists and avoid per-node lists if the margin shrinks |
| Parse 1 MB, hostile nesting (`<div>`×400 000, no limit) | informational | 0.48 s sandbox (was 65 s for 100 000 before `OpenElementStack`) | sandbox 2 CPUs, Release | 2026-12-27 | see PROGRESS | recorded, no budget in SPEC |
| Parse 2 MB of CSS (tokenize + typed tree), prompt 04 | informational (SPEC has no CSS parse budget) | sandbox (2 CPUs, `DOTNET_GCHeapHardLimit=0x60000000`): tokenizer only min 92.3 ms, tokenizer + parse + typed tree min 399.1 ms for a generated 2 000 072-char sheet with nesting, `@media`, selectors and `url()` (test `Two_megabyte_stylesheet_benchmark`, best of 5 after warm-up); hostile repetitions (200 000 `(`, 100 000 `a{`, 50 000 `@media screen{` ...) finish in far less than the 10 s test limit | sandbox, Release, .NET 11.0.101 | 2026-12-27 | see PROGRESS | recorded; not measured on CI hardware |
| Layout of 5 000 boxes | < 30 ms | — | — | — | — | not measured |
| Steady-state memory of an empty window | < 120 MB | — | — | — | — | not measured |

Measurements will use BenchmarkDotNet (pinned in `Directory.Packages.props`, see [ADR-0001](decisions/0001-dotnet-avalonia-pinning-licence.md)) and are recorded by the prompt that implements the measured component (parse: prompts 03/04, layout: prompt 08 onwards, memory: prompt 09; hardening in prompt 26).
