# kweb

kweb is an HTML/CSS-compatible UI framework for .NET, rendered natively with [Avalonia](https://avaloniaui.net/).
You write UI in `.khtml` and `.kcss` files using the element names, attributes, selectors, properties and
values of web HTML and CSS; logic is C#. There is **no WebView, no browser engine and no JavaScript runtime**.

The goal is parity with Chromium: the same markup and styles should lay out and paint the same in both. Parity is
*measured* (boxes, computed style and pixels, in CI) and a feature is only listed as supported when its conformance
cases pass. See [docs/SPEC.md](docs/SPEC.md) and [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Status — please read

This repository is at the very beginning (see [docs/PROGRESS.md](docs/PROGRESS.md)).

| Area | State |
|---|---|
| Repository, central package pinning, CI, documentation foundation | done (prompt 01) |
| `Kweb.Syntax` text primitives (`SourceText`, `TextSpan`, `Diagnostic`, …) | done, unit tested |
| HTML parser, CSS parser, DOM, style, layout, paint, Avalonia host, tooling, IDE integration | **not started** |

kweb cannot render anything yet. Nothing in this repository should be read as a claim of browser compatibility.
Items that need a human to look at them are tracked in [docs/MANUAL_CHECKS.md](docs/MANUAL_CHECKS.md) and are never
assumed to work.

## Build and test

Requires the .NET SDK pinned in [global.json](global.json) (11.0.101).

```bash
dotnet build kweb.slnx -c Release
dotnet test --project tests/Kweb.Syntax.Tests -c Release
```

Tests run on Microsoft.Testing.Platform (xUnit v3); run one test project at a time.

## Repository layout

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) section 2. Decisions are recorded as ADRs in
[docs/decisions/](docs/decisions/0000-template.md). The ordered work plan is [docs/PROMPTS.md](docs/PROMPTS.md).

## Security note about tokens

Automation that pushes to this repository uses a GitHub token. The token is kept **only** in an environment
variable of the working shell session. It is never written to a file, a URL, `.git/config`, a log, a workflow,
a document or a commit message. CI runs `tools/secret-scan.sh` on every push, and contributors should run it
before committing. If you ever see a token in this repository's history, revoke it immediately.

## Licence

MIT, see [LICENSE](LICENSE). Third-party notices: [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
No code is copied from HtmlML/WebScene (see [ADR-0002](docs/decisions/0002-htmlml-study-copy-nothing.md)).
