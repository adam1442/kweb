# Diagnostics reference

Every diagnostic has a stable id of the form `KWEBnnnn` (four decimal digits). Ids are never reused.
Descriptors are `Kweb.Syntax.DiagnosticDescriptor` instances; the message is a composite format string
formatted with the invariant culture.

| Range | Area |
|---|---|
| `KWEB1xxx` | Markup and syntax (parsers, `.khtml` / `.kcss`) |
| `KWEB2xxx` | Unsupported or partially supported features (see the support matrix) |
| `KWEB3xxx` | Compiler and code generation |

## Defined diagnostics

| Id | Title | Default severity | Meaning |
|---|---|---|---|
| `KWEB1001` | `script-not-supported` | Warning | A `<script>` element was found. kweb has no JavaScript runtime; the element is parsed and ignored. Write logic in C#. |

## Reserved by the specification, not yet implemented

| Id | Title | Source |
|---|---|---|
| `KWEB3001` | duplicate element id | [SPEC §7](../SPEC.md) (typed element access), implemented by the compiler prompt |

New ids are added to this table in the same change that introduces their descriptor.
