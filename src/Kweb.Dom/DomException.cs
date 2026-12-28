namespace Kweb.Dom;

/// <summary>A DOM Standard exception; <see cref="Name"/> is the <c>DOMException</c> name.</summary>
public sealed class DomException : Exception
{
    /// <summary>Creates an <c>Error</c> exception.</summary>
    public DomException()
        : this("Error", "DOM error")
    {
    }

    /// <summary>Creates an <c>Error</c> exception with a message.</summary>
    /// <param name="message">The message.</param>
    public DomException(string message)
        : this("Error", message)
    {
    }

    /// <summary>Creates an exception wrapping another one.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public DomException(string message, Exception innerException)
        : base(message, innerException) => Name = "Error";

    /// <summary>Creates a named exception.</summary>
    /// <param name="name">The <c>DOMException</c> name, such as <c>HierarchyRequestError</c>.</param>
    /// <param name="message">The message.</param>
    public DomException(string name, string message)
        : base(message) => Name = name;

    /// <summary>The <c>DOMException</c> name.</summary>
    public string Name { get; }
}
