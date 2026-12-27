using System.Globalization;
using System.Text;

namespace Kweb.Syntax;

/// <summary>
/// The static definition of a kind of diagnostic. Ids follow the scheme <c>KWEBnnnn</c> (four decimal digits):
/// 1xxx markup/syntax, 2xxx unsupported features, 3xxx compiler. See <c>docs/reference/diagnostics.md</c>.
/// </summary>
public sealed class DiagnosticDescriptor
{
    private const string Prefix = "KWEB";
    private const int IdLength = 8;

    /// <summary>Initializes a descriptor.</summary>
    /// <param name="id">A stable id of the form <c>KWEBnnnn</c>.</param>
    /// <param name="title">A short, stable, lowercase-hyphenated title such as <c>script-not-supported</c>.</param>
    /// <param name="messageFormat">A composite format string used to build the message; arguments are formatted with the invariant culture.</param>
    /// <param name="defaultSeverity">The severity when none is overridden.</param>
    /// <exception cref="ArgumentException"><paramref name="id"/> is malformed, a text is empty, or <paramref name="messageFormat"/> is not a valid composite format.</exception>
    public DiagnosticDescriptor(string id, string title, string messageFormat, DiagnosticSeverity defaultSeverity)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageFormat);
        if (!IsValidId(id))
        {
            throw new ArgumentException("A diagnostic id must be 'KWEB' followed by exactly four ASCII digits.", nameof(id));
        }

        if (!Enum.IsDefined(defaultSeverity))
        {
            throw new ArgumentOutOfRangeException(nameof(defaultSeverity), defaultSeverity, "Unknown severity.");
        }

        Id = id;
        Title = title;
        MessageFormat = messageFormat;
        DefaultSeverity = defaultSeverity;
        try
        {
            Format = CompositeFormat.Parse(messageFormat);
        }
        catch (FormatException ex)
        {
            throw new ArgumentException("The message format is not a valid composite format string.", nameof(messageFormat), ex);
        }
    }

    /// <summary>Gets the stable id, for example <c>KWEB1001</c>.</summary>
    public string Id { get; }

    /// <summary>Gets the short title.</summary>
    public string Title { get; }

    /// <summary>Gets the composite message format string.</summary>
    public string MessageFormat { get; }

    /// <summary>Gets the default severity.</summary>
    public DiagnosticSeverity DefaultSeverity { get; }

    internal CompositeFormat Format { get; }

    /// <summary>Determines whether a string is a well-formed diagnostic id (<c>KWEB</c> + four ASCII digits).</summary>
    /// <param name="id">The candidate id.</param>
    /// <returns><see langword="true"/> when the id is well formed.</returns>
    public static bool IsValidId(string? id)
    {
        if (id is null || id.Length != IdLength || !id.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return false;
        }

        for (int i = Prefix.Length; i < IdLength; i++)
        {
            if (!char.IsAsciiDigit(id[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Formats the id and title, for example <c>KWEB1001 script-not-supported</c>.</summary>
    /// <returns>The text form.</returns>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Id} {Title}");
}
