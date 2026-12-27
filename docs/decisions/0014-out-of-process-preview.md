# ADR-0014: Preview and hot reload in a separate process with LSP-style framed JSON on stdio

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

A layout bug in the previewer must not crash the editor; the protocol must work for any IDE.

## Decision

`Kweb.Preview.Host` is a separate Avalonia process. Messages are JSON in `Content-Length` frames, the same base protocol as LSP (header, blank line, JSON body). The design mirrors Kekenik's XamlPreviewHost, which is described by the owner's documentation and re-verified in prompt 27 (not read in prompt 01).

## Justification

Crash isolation and IDE neutrality; the base protocol framing is an established, documented format.

## Alternatives considered

In-process preview: a fault takes down the editor.

## Consequences

None beyond the decision itself.

## Sources

- <https://microsoft.github.io/language-server-protocol/specifications/lsp/3.17/specification/> — base protocol framing (Content-Length header) (retrieved 2026-12-27)
- <https://github.com/adam1442/Kekenik-Code> — IDE repository (not read in prompt 01) (retrieved 2026-12-27)
