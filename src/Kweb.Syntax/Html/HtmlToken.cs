namespace Kweb.Syntax.Html;

internal enum HtmlTokenKind
{
    Doctype,
    StartTag,
    EndTag,
    Comment,
    Character,
    ProcessingInstruction,
    EndOfFile,
}

/// <summary>Classification of a character token; the tree builder only distinguishes these three classes.</summary>
internal enum CharKind
{
    Other,
    Whitespace,
    Null,
}

internal sealed class HtmlAttributeToken
{
    public string Name = string.Empty;
    public string? Prefix;
    public HtmlNamespace Namespace;
    public string Value = string.Empty;
    public TextSpan NameSpan;
    public TextSpan? ValueSpan;

    public TextSpan Span => ValueSpan is { } v ? TextSpan.FromBounds(NameSpan.Start, Math.Max(NameSpan.End, v.End)) : NameSpan;

    public HtmlAttributeToken Clone() => (HtmlAttributeToken)MemberwiseClone();
}

internal sealed class HtmlToken
{
    public HtmlTokenKind Kind;

    /// <summary>Tag name, DOCTYPE name or processing-instruction target.</summary>
    public string Name = string.Empty;

    /// <summary>Character data, comment data or processing-instruction data.</summary>
    public string Data = string.Empty;

    public CharKind CharKind;
    public List<HtmlAttributeToken>? Attributes;
    public bool SelfClosing;
    public bool Acknowledged;
    public bool ForceQuirks;
    public bool HasName;
    public string? PublicId;
    public string? SystemId;
    public TextSpan Span;
    public TextSpan NameSpan;

    /// <summary>True for tokens fabricated by the tree builder (implied elements).</summary>
    public bool IsSynthetic;

    public bool IsStartTag(string name) => Kind == HtmlTokenKind.StartTag && Name == name;

    public bool IsEndTag(string name) => Kind == HtmlTokenKind.EndTag && Name == name;

    public HtmlAttributeToken? FindAttribute(string name)
    {
        if (Attributes is null)
        {
            return null;
        }

        foreach (HtmlAttributeToken a in Attributes)
        {
            if (a.Name == name)
            {
                return a;
            }
        }

        return null;
    }

    public static HtmlToken Synthetic(HtmlTokenKind kind, string name, int offset) => new()
    {
        Kind = kind,
        Name = name,
        IsSynthetic = true,
        Span = new TextSpan(offset, 0),
        NameSpan = new TextSpan(offset, 0),
    };
}

/// <summary>A small reusable character buffer that avoids per-character allocations.</summary>
internal sealed class CharBuffer
{
    private char[] _buffer = new char[64];

    public int Length { get; private set; }

    public void Append(char c)
    {
        if (Length == _buffer.Length)
        {
            Array.Resize(ref _buffer, _buffer.Length * 2);
        }

        _buffer[Length++] = c;
    }

    public void Append(ReadOnlySpan<char> text)
    {
        if (Length + text.Length > _buffer.Length)
        {
            Array.Resize(ref _buffer, Math.Max(_buffer.Length * 2, Length + text.Length));
        }

        text.CopyTo(_buffer.AsSpan(Length));
        Length += text.Length;
    }

    public void Clear() => Length = 0;

    public ReadOnlySpan<char> AsSpan() => _buffer.AsSpan(0, Length);

    public override string ToString() => Length == 0 ? string.Empty : new string(_buffer, 0, Length);
}

/// <summary>Error sink shared by tokenizer and tree builder.</summary>
internal sealed class HtmlErrorLog
{
    private readonly List<(HtmlParseError Error, TextSpan Span)> _items = [];

    public HtmlErrorLog(bool enabled) => Enabled = enabled;

    public bool Enabled { get; }

    public IReadOnlyList<(HtmlParseError Error, TextSpan Span)> Items => _items;

    public void Report(HtmlParseError error, TextSpan span)
    {
        if (Enabled)
        {
            _items.Add((error, span));
        }
    }
}
