# ADR-0012: One tolerant parser library for compiler, language server and previewer

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

Editor features must work on broken code; compiler and previewer must agree on spans and diagnostics.

## Decision

`Kweb.Syntax` is the only HTML/CSS parser; it never throws, always returns a tree with spans plus diagnostics, and has no I/O and no Avalonia dependency. Prompt 01 delivers its text primitives (`SourceText`, `TextSpan`, `Diagnostic*`).

## Justification

One truth for spans and diagnostics; fuzz-testable. HTML follows the WHATWG parsing algorithm and CSS follows css-syntax-3.

## Alternatives considered

Separate parsers per tool: divergent behaviour.

## Consequences

None beyond the decision itself.

## Sources

- <https://html.spec.whatwg.org/multipage/parsing.html> — HTML parsing algorithm (retrieved 2026-12-27)
- <https://www.w3.org/TR/css-syntax-3/> — CSS Syntax Level 3 (retrieved 2026-12-27)
