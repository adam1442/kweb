# ADR-0021: HTML syntax tree — immutable nodes with absolute offsets, built from a mutable construction tree

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

The tree builder must reparent nodes (adoption agency, foster parenting, template contents) and look at parents; consumers (compiler, language server, previewer) want immutable, thread-safe trees with source spans and later incremental parsing ([ADR-0012](0012-shared-tolerant-parser.md), [ADR-0006](0006-immutable-fragment-tree.md)).

## Decision

1. While parsing, an internal mutable tree (`HtmlNode`, with parent pointers) is used. At the end it is converted, **iteratively**, into public immutable nodes (`HtmlDocumentSyntax`, `ElementSyntax`, `TextSyntax`, `CommentSyntax`, `DoctypeSyntax`, `ProcessingInstructionSyntax`) held in `ImmutableArray`s.
2. Public nodes store **absolute offsets** (`TextSpan` in the original source) and have **no parent pointer**: "simple immutable nodes with offset", not green/red trees.
3. Every element has `NameSpan`, `StartTagSpan`, `EndTagSpan` (null = no end tag in the source), per-attribute `NameSpan`/`ValueSpan`; `Span` is the hull of start tag, end tag and children, so descendant spans always nest in the parent span. Sibling order may differ from source order after foster parenting or the adoption agency.
4. Nodes created by error recovery (`html`, `head`, `body`, `tbody`, `colgroup`, `tr`, `p` from `</p>`, adoption-agency/reconstruction clones) have `IsImplied = true`; implied start tags have an empty `StartTagSpan` at the triggering token, clones share the original start tag span.
5. `template` contents are the element's `Children` (`IsTemplate`).

## Justification

Absolute offsets make spans correct without walking parents, and make unchanged subtrees reusable by a future incremental parser only if their offsets are rebased; the cost of a green/red layer (offset-free green nodes plus red facades) was judged unnecessary now. If incremental reparsing needs it, a red layer can wrap these nodes without changing the public shape, because nodes already carry no parent. The iterative freeze/dump/serialise code keeps 100k-deep input from overflowing the stack.

## Alternatives considered

- Green/red trees from the start: more allocation and API surface before there is an incremental consumer.
- Mutable DOM exposed publicly: unsafe for the language server's concurrency and for caching.

## Consequences

Edits require reparsing (full parse of 1 MB: see [PERF](../PERF.md)); node reuse across edits needs offset rebasing (future work). Consumers must walk the tree iteratively for hostile input.

## Sources

- https://html.spec.whatwg.org/multipage/parsing.html#tree-construction — why reparenting and parent access are needed (retrieved 2026-12-27)
