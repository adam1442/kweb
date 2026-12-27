using System.Collections.Immutable;

namespace Kweb.Syntax;

/// <summary>A mutable, single-threaded collector of diagnostics produced while processing one document.</summary>
public sealed class DiagnosticBag
{
    private readonly List<Diagnostic> _items = [];

    /// <summary>Gets the number of collected diagnostics.</summary>
    public int Count => _items.Count;

    /// <summary>Gets a value indicating whether at least one <see cref="DiagnosticSeverity.Error"/> was collected.</summary>
    public bool HasErrors => _items.Exists(static d => d.Severity == DiagnosticSeverity.Error);

    /// <summary>Adds a diagnostic.</summary>
    /// <param name="diagnostic">The diagnostic.</param>
    public void Add(Diagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        _items.Add(diagnostic);
    }

    /// <summary>Creates a diagnostic with the descriptor's default severity and adds it.</summary>
    /// <param name="descriptor">The kind of diagnostic.</param>
    /// <param name="span">The affected span.</param>
    /// <param name="messageArgs">Arguments for the message format.</param>
    public void Report(DiagnosticDescriptor descriptor, TextSpan span, params object?[] messageArgs) =>
        Add(Diagnostic.Create(descriptor, span, messageArgs));

    /// <summary>Adds many diagnostics.</summary>
    /// <param name="diagnostics">The diagnostics.</param>
    public void AddRange(IEnumerable<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        foreach (Diagnostic diagnostic in diagnostics)
        {
            Add(diagnostic);
        }
    }

    /// <summary>Removes all diagnostics.</summary>
    public void Clear() => _items.Clear();

    /// <summary>Returns a snapshot ordered by span (start, then length), then by id. The order of otherwise equal entries is preserved.</summary>
    /// <returns>The ordered snapshot.</returns>
    public ImmutableArray<Diagnostic> ToImmutable()
    {
        Diagnostic[] copy = [.. _items];
        // Enumerable.OrderBy is a stable sort, so equal keys keep report order.
        return [.. copy.OrderBy(static d => d.Span).ThenBy(static d => d.Id, StringComparer.Ordinal)];
    }
}
