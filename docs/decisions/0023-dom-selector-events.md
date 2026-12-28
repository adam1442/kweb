# ADR-0023: DOM subset, selector matching, invalidation and events

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

SPEC asks for a DOM subset that is independent of Avalonia, fast enough to restyle real pages and faithful to the DOM, HTML and Selectors standards, with Chromium as the reference for behaviour.

## Decision

1. `Element` is one generic class with an `HtmlElementKind`; typed wrappers are a runtime layer.
2. Selectors are compiled from the `Kweb.Syntax` tree and matched right to left. Failure kinds (locally / all siblings / completely) prune backtracking. A counting Bloom filter of ancestor id/class/tag hashes rejects rules early during tree walks.
3. **`:empty` follows Chromium, not Selectors 4:** white-space text makes an element non-empty. MDN states that no browser implements the level-4 change.
4. Invalidation is computed per feature as a set of paths (combinator moves from the changed element to possible subjects, `:has()` inverted). Child-list changes are conservative: the parent's subtree and following siblings, or the whole tree when a selector uses `:has()` or `:dir()`. `dir`, `type` and `value` changes invalidate the whole tree when `:dir()` is used, because `dir=auto` depends on descendants.
5. Events implement DOM §2.9 without shadow trees. A listener exception is reported through `Document.ListenerError`. Asynchronous handlers are started in order; `DispatchEventAsync` awaits them. Only code before the first incomplete await can influence dispatch and default actions reliably.
6. Event time stamps are set at first dispatch from the document's injected `TimeProvider` (the standard sets them at construction; kweb events have no global object until dispatched).
7. DOM serialization is implemented in `Kweb.Dom` (the syntax serializer works on immutable syntax nodes with internal constructors); a test compares both. `<` and `>` are now escaped in attribute values in **both**, as the current HTML "escaping a string" algorithm requires.
8. `innerHTML`/`outerHTML` use the `Kweb.Syntax` fragment parser.
9. Mutation records are queued per document and delivered by `FlushMutations()`; there is no public `MutationObserver`.

## Justification

The differential test (10 000 random tree/selector pairs against a set-based matcher) and the invalidation oracle check items 2 and 4. Benchmark: see `docs/PERF.md`.

## Alternatives considered

- Matching directly on the syntax tree: repeated case folding and type tests per element.
- "Invalidate everything": correct, but forces a full restyle for every hover.
- A third-party selector engine: would not expose the invalidation information and adds a dependency.

## Consequences

Not supported: shadow DOM (`:host`, `::slotted`, `::part`), the column combinator, pseudo-classes after a pseudo-element, `:default`, `:autofill`, `:fullscreen`, `:modal`, media-state and time-dimensional pseudo-classes (they parse and never match). `:valid`, `:invalid`, ranges, `:placeholder-shown` and `:target` only reflect state flags set by the runtime. The implicit first-option selectedness of `<select>` and radio-group exclusivity are left to prompt 16. `dir=auto` recognises right-to-left characters by script block until the bidi tables of prompt 18. `:lang()` does not read the `Content-Language` pragma.

None of this has been compared with Chromium yet.

## Sources

- https://dom.spec.whatwg.org/ — dispatch, event listeners, mutation algorithms, valid element local name (retrieved 2026-12-27)
- https://html.spec.whatwg.org/multipage/parsing.html — "escaping a string", serialising fragments (retrieved 2026-12-27)
- https://html.spec.whatwg.org/multipage/semantics-other.html — case-sensitivity of selectors and the attribute list (retrieved 2026-12-27)
- https://developer.mozilla.org/en-US/docs/Web/CSS/Reference/Selectors/:empty — browser behaviour of `:empty` (retrieved 2026-12-27)

The disabled/read-write/checked rules, directionality, Selectors 4 `:has()`/`:nth-*`/`:lang()` and RFC 4647 filtering were written from knowledge of those specifications and were **not** re-fetched for this ADR.
