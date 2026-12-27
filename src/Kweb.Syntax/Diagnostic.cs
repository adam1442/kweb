using System.Globalization;

namespace Kweb.Syntax;

/// <summary>A message about a span of source text.</summary>
/// <param name="Descriptor">The kind of diagnostic.</param>
/// <param name="Span">The affected span; may be empty to point between characters.</param>
/// <param name="Message">The formatted, human-readable message.</param>
/// <param name="Severity">The severity of this occurrence.</param>
public sealed record Diagnostic(DiagnosticDescriptor Descriptor, TextSpan Span, string Message, DiagnosticSeverity Severity)
{
    /// <summary>Gets the stable id of the diagnostic kind.</summary>
    public string Id => Descriptor.Id;

    /// <summary>Creates a diagnostic with the descriptor's default severity.</summary>
    /// <param name="descriptor">The kind of diagnostic.</param>
    /// <param name="span">The affected span.</param>
    /// <param name="messageArgs">Arguments for the descriptor's message format.</param>
    /// <returns>The diagnostic.</returns>
    /// <exception cref="ArgumentException">Fewer arguments than the format requires were supplied.</exception>
    public static Diagnostic Create(DiagnosticDescriptor descriptor, TextSpan span, params object?[] messageArgs) =>
        Create(descriptor, descriptor?.DefaultSeverity ?? default, span, messageArgs);

    /// <summary>Creates a diagnostic with an explicit severity.</summary>
    /// <param name="descriptor">The kind of diagnostic.</param>
    /// <param name="severity">The severity to use instead of the default.</param>
    /// <param name="span">The affected span.</param>
    /// <param name="messageArgs">Arguments for the descriptor's message format.</param>
    /// <returns>The diagnostic.</returns>
    /// <exception cref="ArgumentException">Fewer arguments than the format requires were supplied.</exception>
    public static Diagnostic Create(DiagnosticDescriptor descriptor, DiagnosticSeverity severity, TextSpan span, params object?[] messageArgs)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(messageArgs);
        if (!Enum.IsDefined(severity))
        {
            throw new ArgumentOutOfRangeException(nameof(severity), severity, "Unknown severity.");
        }

        if (messageArgs.Length < descriptor.Format.MinimumArgumentCount)
        {
            throw new ArgumentException(
                string.Create(CultureInfo.InvariantCulture, $"{descriptor.Id} needs at least {descriptor.Format.MinimumArgumentCount} message argument(s) but {messageArgs.Length} were supplied."),
                nameof(messageArgs));
        }

        string message = string.Format(CultureInfo.InvariantCulture, descriptor.Format, messageArgs);
        return new Diagnostic(descriptor, span, message, severity);
    }

    /// <summary>Formats as <c>severity id [start..end): message</c>.</summary>
    /// <returns>The text form.</returns>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Severity} {Id} {Span}: {Message}");
}
