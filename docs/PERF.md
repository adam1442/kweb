# Performance budgets

Budgets come from [SPEC §10](SPEC.md). A budget is "met" only with a measurement recorded below (tool, machine, date, commit). Only the HTML parse budget has been measured so far (prompt 03).

| Budget | Target | Measured | Environment | Date | Commit | Status |
|---|---|---|---|---|---|---|
| Parse 1 MB of HTML | < 150 ms | median 48 ms (min 40 ms), generated 1 000 555-char document, `--quick` mode of `bench/Kweb.Syntax.Bench`; under a 1.5 GB `DOTNET_GCHeapHardLimit` (the sandbox setting) the same run takes median 201 ms | sandbox: linux x64, 2 CPUs, .NET 11.0.101, Release, workstation non-concurrent GC | 2026-12-27 | see git log of prompt 03 | met without GC heap limit; CI value to be read from the `ci` log; **missed under the sandbox heap limit** (allocation-bound: ~165k tokens, one object per token/node; plan: pool tokens and attribute lists, avoid per-node lists) |
| Layout of 5 000 boxes | < 30 ms | — | — | — | — | not measured |
| Steady-state memory of an empty window | < 120 MB | — | — | — | — | not measured |

Measurements will use BenchmarkDotNet (pinned in `Directory.Packages.props`, see [ADR-0001](decisions/0001-dotnet-avalonia-pinning-licence.md)) and are recorded by the prompt that implements the measured component (parse: prompts 03/04, layout: prompt 08 onwards, memory: prompt 09; hardening in prompt 26).
