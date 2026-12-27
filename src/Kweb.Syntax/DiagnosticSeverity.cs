using System.Diagnostics.CodeAnalysis;

namespace Kweb.Syntax;

/// <summary>Severity of a <see cref="Diagnostic"/>. Numeric values equal LSP 3.17 <c>DiagnosticSeverity</c>.</summary>
[SuppressMessage("Design", "CA1008:Enums should have zero value", Justification = "Values are fixed by the LSP 3.17 specification, which has no zero severity; a default(DiagnosticSeverity) is deliberately invalid.")]
public enum DiagnosticSeverity
{
    /// <summary>Reports an error that prevents correct processing.</summary>
    Error = 1,

    /// <summary>Reports something that is probably wrong or ignored.</summary>
    Warning = 2,

    /// <summary>Reports information.</summary>
    Information = 3,

    /// <summary>Reports a hint, typically rendered unobtrusively.</summary>
    Hint = 4,
}
