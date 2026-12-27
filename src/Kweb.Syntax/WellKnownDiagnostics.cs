namespace Kweb.Syntax;

/// <summary>Descriptors that are referenced by the specification (<c>docs/SPEC.md</c>) and shared across kweb components.</summary>
public static class WellKnownDiagnostics
{
    /// <summary>KWEB1001: a <c>script</c> element was found; kweb has no JavaScript runtime, so it is parsed and ignored.</summary>
    public static DiagnosticDescriptor ScriptNotSupported { get; } = new(
        "KWEB1001",
        "script-not-supported",
        "The <script> element is parsed but ignored: kweb does not run JavaScript. Write logic in C#.",
        DiagnosticSeverity.Warning);
}
