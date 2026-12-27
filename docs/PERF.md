# Performance budgets

Budgets come from [SPEC §10](SPEC.md). A budget is "met" only with a measurement recorded below (tool, machine, date, commit). Nothing has been measured yet because the parser, layout engine and Avalonia host do not exist.

| Budget | Target | Measured | Environment | Date | Commit | Status |
|---|---|---|---|---|---|---|
| Parse 1 MB of HTML | < 150 ms | — | — | — | — | not measured |
| Layout of 5 000 boxes | < 30 ms | — | — | — | — | not measured |
| Steady-state memory of an empty window | < 120 MB | — | — | — | — | not measured |

Measurements will use BenchmarkDotNet (pinned in `Directory.Packages.props`, see [ADR-0001](decisions/0001-dotnet-avalonia-pinning-licence.md)) and are recorded by the prompt that implements the measured component (parse: prompts 03/04, layout: prompt 08 onwards, memory: prompt 09; hardening in prompt 26).
