namespace Kweb.Syntax;

/// <summary>The unit in which <see cref="LinePosition.Character"/> is counted (LSP 3.17 <c>PositionEncodingKind</c>).</summary>
public enum PositionEncoding
{
    /// <summary>UTF-16 code units. This is the mandatory LSP default and the native .NET string unit.</summary>
    Utf16 = 0,

    /// <summary>UTF-8 bytes. Unpaired surrogates count as 3 bytes (U+FFFD), as produced by .NET's UTF-8 encoder.</summary>
    Utf8 = 1,

    /// <summary>Unicode code points (UTF-32 code units). A surrogate pair counts as one.</summary>
    Utf32 = 2,
}
