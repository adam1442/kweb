# Kweb.Dom reference

`Kweb.Dom` is a DOM subset independent of Avalonia. A document is single-threaded. Design: [ADR-0023](../decisions/0023-dom-selector-events.md).

## Tree

| Type | Notes |
|---|---|
| `Document`, `Element`, `Text`, `Comment`, `ProcessingInstruction`, `DocumentFragment`, `DocumentType` | All derive from `Node`, which derives from `EventTarget` |
| Mutation | `AppendChild`, `InsertBefore`, `ReplaceChild`, `RemoveChild`, `Remove`, `Before`, `After`, `ReplaceWith`, `Append`, `Prepend`, `ReplaceChildren` |
| Queries | `ChildNodes`, `Children`, `Descendants()`, `Contains`, `CompareDocumentPosition`, `CloneNode`, `TextContent`, `Document.GetElementById` |
| Errors | `DomException` with `Name` (`HierarchyRequestError`, `NotFoundError`, `SyntaxError`, `InvalidCharacterError`, `NoModificationAllowedError`, `InvalidStateError`) |

## Elements

Attribute names of HTML elements are ASCII case-insensitive. Available: `Id`, `ClassName`, `ClassList`, `Dataset`, `Style.CssText` (property access arrives with Kweb.Style), `ToggleAttribute`, `TabIndex`, `Language`, `Directionality`, `InnerHtml`, `OuterHtml`, `TemplateContent`, `State`/`SetState`/`SetChecked`.

## Building

`DomBuilder.FromSyntax(document)` returns the document and a `SourceMap` (`TryGetSource(node)`, `FindElement(offset)`). Generated code uses `new DomBuilder().Open(...).Attribute(...).Text(...).Close().Build()`. Spans describe the tree as built.

## Selectors (`Kweb.Dom.Selectors`)

- `element.Matches`, `element.Closest`, `node.QuerySelector`, `node.QuerySelectorAll` (static result). A `SyntaxError` is thrown for invalid selectors.
- `RuleIndex<T>`: add selector lists (with the parent list of nested rules), then `Match` one element or `MatchTree` the document. Results carry specificity, order and pseudo-element.
- `InvalidationSets`: add the same selector lists; `For(DomMutation)` returns a superset of the elements whose matches may have changed.

Matching: type, universal, namespace prefixes (with a supplied map), id, class, attribute (all operators, `i`/`s`, the HTML case-insensitive list), all combinators except `||`, `&`, `:root :scope :empty :first-child :last-child :only-child :first-of-type :last-of-type :only-of-type :nth-*` (with `of S`), `:is :where :not :has :lang :dir :defined :link :any-link :enabled :disabled :checked :required :optional :read-only :read-write :open :indeterminate`, and the state pseudo-classes `:hover :active :focus :focus-visible :focus-within :valid :invalid :user-valid :user-invalid :in-range :out-of-range :placeholder-shown :target`.

**Not supported:** shadow DOM, `||`, anything after a pseudo-element, and every other pseudo-class (never matches). No selector is "supported" in the [support matrix](../support-matrix/README.md) sense until a Chromium conformance run passes.

## Events

`AddEventListener<TEvent>(type, handler, options)` with `Action<TEvent>` or `Func<TEvent, ValueTask>`; options `Capture`, `Once`, `Passive`. `DispatchEvent` / `DispatchEventAsync`. Event classes: `Event`, `UIEvent`, `MouseEvent`, `PointerEvent`, `WheelEvent`, `KeyboardEvent`, `FocusEvent`, `InputEvent`, `CustomEvent`. Host hooks: `Document.EventParent` (window), `Document.DefaultActions`, `EventTarget.ActivationBehavior`, `Document.ListenerError`. `AbortSignal` is not implemented.

## Mutation notification

`Document.AddObserver(IDomObserver)`; records (child list, attributes, character data, state) are delivered in one batch by `FlushMutations()`. `MutationsPending` lets a host schedule the flush.
