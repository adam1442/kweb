# ADR-0008: kweb draws form controls and handles text editing itself

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

CSS must style `<input>`, `<button>`, `<select>`, `<textarea>` like Chromium (UA stylesheet and `appearance`).

## Decision

Form controls are DOM elements laid out as CSS boxes and painted by kweb; text editing and caret/selection are implemented in kweb; IME uses Avalonia's text input method client. Avalonia `TextBox` is not embedded.

## Justification

Avalonia control templates cannot be laid out as CSS boxes and overlays break z-order, clipping and transforms. The exact Avalonia IME API surface is verified in prompt 16 (not in prompt 01).

## Alternatives considered

Embedding Avalonia controls as overlays.

## Consequences

None beyond the decision itself.

## Sources

- <https://docs.avaloniaui.net/> — Avalonia documentation root; specific text-input API pages are verified in prompt 16 (retrieved 2026-12-27)
