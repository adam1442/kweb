# ADR-0002: HtmlML / WebScene: study only, copy nothing

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

The brief asks for a study of HtmlML (wieslawsoltes), a project with a similar goal (web markup/CSS in native Avalonia apps). Findings below come from the sources listed; anything not readable is said to be unread.

**What could and could not be read.** `https://wieslawsoltes.github.io/Home/projects/htmlml/` was **unreachable** (the fetch tool reported an error). `https://github.com/wieslawsoltes/HtmlML` resolves to the repository **SceneTech/WebScene** ("WebScene: Web components. Native performance."). Its README states that the former managed ClearScript/Avalonia engine, its fallback, packages, templates and samples have been removed and that there is now one engine, a native V8 scene engine. Older revisions (the earlier Avalonia/XAML-HTML experiments) were **not** read beyond that statement.

## Decision

**Licence — accurate terms.** The repository `LICENSE` is titled "MIT License with Restricted Party Clause". It is the standard MIT text followed by:

> Restricted Party Clause
>
> Notwithstanding any permission above, no license or rights are granted to:
> - AvaloniaUI OÜ, and
> - any entity controlling, controlled by, or under common control with AvaloniaUI OÜ, and
> - their employees, contractors, or agents acting on their behalf.
>
> The restricted parties listed above may not use, copy, modify, merge, publish, distribute, sublicense, sell, or otherwise exploit the Software in any form.
>
> This clause is a material condition of this license.

The README itself says to describe it as a custom source-available license, not unqualified MIT or an OSI-approved open-source licence.

**Decision: study only. No code, tests, data, text or assets are copied from HtmlML/WebScene.** kweb is built on Avalonia and must stay unambiguously open and usable by everyone, including people who work for AvaloniaUI OÜ; copying code under this clause would taint kweb's MIT licence. Ideas and architecture are not copyrightable expression, so they are studied and re-implemented independently.

**(a) What to learn (adopt as ideas):**
- Immutable scene tables between the engine and the presenter: presenters never receive live DOM objects (README architecture section). kweb equivalent: immutable fragment tree and display list (ADR-0006).
- A bounded, versioned compatibility profile rather than a claim of full browser conformance; entries are `required`, `candidate`, `harnessBlocked` or `excluded`; required tests are release gates and the required set is kept small enough to be a credible promise; promotion rules (belongs in the profile, deterministic, passes on every released RID, diagnosable, metadata updated) (`tests/WebPlatformSubset/README.md`). kweb equivalent: support matrix + conformance cases + `known-gaps` (SPEC §6).
- A WPT subset as a release gate with pinned upstream revision and file hashes, and discovery runs kept separate from the gate. kweb: `tests/conformance/wpt/manifest.json` (ARCHITECTURE §5).
- A machine-readable CSS capability ledger in which a supported row cannot contain a non-passing assertion and partial rows keep failures visible. kweb: `tools/matrix` computes status from results (SPEC §5).
- Chromium pixel comparison as an optional, **non-gating** diagnostic for static reftests. (kweb differs, see below.)
- Typed interop generation (TypeScript-to-.NET there; kweb: typed element ids and handlers from a source generator, ADR-0013).
- Per-RID packaging of native runtimes with hashes and a cross-RID verification of evidence artifacts. kweb has no native engine but will need per-RID evidence checks for Skia-dependent output.

**(b) How kweb differs:**
- No JavaScript and no V8: C# is the logic language (SPEC §1). WebScene's architecture is V8 + DOM + CSS + layout + Canvas/SVG in one native engine.
- Pure .NET: the HTML parser, CSS parser, cascade, layout and paint are written in C# (WebScene uses html5ever and Servo-derived CSS in Rust and a native C++ engine with a C ABI).
- Chromium parity is the product's definition of "same", measured per element box, computed style and pixels (SPEC §4), and it **gates support claims**. In WebScene the Chromium comparison is explicitly non-gating.
- Language server and IDE integration are product features (SPEC §8, §9).
- Security stance: WebScene targets trusted packaged content; kweb runs no code from markup at all.

**(c) Conclusion:** study only; copy nothing; no dependency on the project.

## Justification

Studying a closely related project avoids repeating its mistakes and sharpens kweb's own test and status model. The licence conclusion follows directly from the quoted clause and the README's own warning.

## Alternatives considered

- Forking WebScene: restricted-party clause conflicts with the goal of an unambiguously open framework built on Avalonia.
- Embedding it: native V8/Rust/C++ build chain and a JavaScript runtime violate "no JavaScript runtime" (SPEC §1).
- Ignoring it: loses useful lessons on profile governance.

## Consequences

If the owner ever wants to reuse code, that needs a separate legal review and a superseding ADR; until then contributors must not paste code from that repository.

## Sources

- <https://github.com/wieslawsoltes/HtmlML> — redirects to SceneTech/WebScene; README: architecture, compatibility, status, licence note (retrieved 2026-12-27)
- <https://raw.githubusercontent.com/SceneTech/WebScene/main/LICENSE> — full licence text and Restricted Party Clause (retrieved 2026-12-27)
- <https://raw.githubusercontent.com/SceneTech/WebScene/main/tests/WebPlatformSubset/README.md> — compatibility profile states, promotion policy, CSS capability matrix, Chromium oracle is non-gating (retrieved 2026-12-27)
- <https://wieslawsoltes.github.io/Home/projects/htmlml/> — UNREACHABLE at retrieval time; nothing taken from it (retrieved 2026-12-27)
