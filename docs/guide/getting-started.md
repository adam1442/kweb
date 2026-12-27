# Getting started (contributors)

kweb cannot render documents yet; this guide covers building and testing the repository as it is today.

1. Install the .NET SDK version in [`global.json`](../../global.json) (the `dotnet-install` script with `--version 11.0.101` works on Linux and macOS).
2. Build with warnings as errors: `dotnet build kweb.slnx -c Release`.
3. Run each test project separately: `dotnet test --project tests/Kweb.Syntax.Tests -c Release`. Tests run on Microsoft.Testing.Platform ([ADR-0018](../decisions/0018-test-runner-mtp.md)).
4. Before committing: `bash tools/secret-scan.sh` and `python3 tools/check_doc_links.py docs README.md CONTRIBUTING.md THIRD_PARTY_NOTICES.md`; script self-tests: `python3 -m unittest discover -s tools/tests -v`.

## What exists

`Kweb.Syntax` provides `SourceText` (UTF-16 text with a line map for LF, CRLF and CR), `TextSpan`, `LinePosition`, conversions between offsets and LSP positions in UTF-16, UTF-8 or UTF-32 units (`PositionEncoding`), and the diagnostic types (`Diagnostic`, `DiagnosticDescriptor`, `DiagnosticBag`). Ids are listed in the [diagnostics reference](../reference/diagnostics.md).

### Position conversion rules

- Line breaks are LF, CRLF and CR only (the set defined by the Language Server Protocol); U+2028/U+2029 are not line breaks.
- Conversions clamp out-of-range input; `TryGetOffset` reports it instead.
- An offset between the CR and LF of a CRLF maps to the end of that line's content.
- For UTF-8 and UTF-32 an offset or character that falls inside a code point snaps to the start of that code point. UTF-16 conversions are exact.
