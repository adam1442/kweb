using System.Buffers;
using System.Globalization;

namespace Kweb.Syntax.Html;

/// <summary>Tokenizer states (WHATWG HTML §13.2.5). Character-reference states are folded into one routine, see ADR-0020.</summary>
internal enum TokenizerState
{
    Data,
    Rcdata,
    Rawtext,
    ScriptData,
    Plaintext,
    TagOpen,
    EndTagOpen,
    TagName,
    RcdataLessThan,
    RcdataEndTagOpen,
    RcdataEndTagName,
    RawtextLessThan,
    RawtextEndTagOpen,
    RawtextEndTagName,
    ScriptDataLessThan,
    ScriptDataEndTagOpen,
    ScriptDataEndTagName,
    ScriptDataEscapeStart,
    ScriptDataEscapeStartDash,
    ScriptDataEscaped,
    ScriptDataEscapedDash,
    ScriptDataEscapedDashDash,
    ScriptDataEscapedLessThan,
    ScriptDataEscapedEndTagOpen,
    ScriptDataEscapedEndTagName,
    ScriptDataDoubleEscapeStart,
    ScriptDataDoubleEscaped,
    ScriptDataDoubleEscapedDash,
    ScriptDataDoubleEscapedDashDash,
    ScriptDataDoubleEscapedLessThan,
    ScriptDataDoubleEscapeEnd,
    BeforeAttributeName,
    AttributeName,
    AfterAttributeName,
    BeforeAttributeValue,
    AttributeValueDoubleQuoted,
    AttributeValueSingleQuoted,
    AttributeValueUnquoted,
    AfterAttributeValueQuoted,
    SelfClosingStartTag,
    BogusComment,
    MarkupDeclarationOpen,
    CommentStart,
    CommentStartDash,
    Comment,
    CommentLessThan,
    CommentLessThanBang,
    CommentLessThanBangDash,
    CommentLessThanBangDashDash,
    CommentEndDash,
    CommentEnd,
    CommentEndBang,
    Doctype,
    BeforeDoctypeName,
    DoctypeName,
    AfterDoctypeName,
    AfterDoctypePublicKeyword,
    BeforeDoctypePublicIdentifier,
    DoctypePublicIdentifierDoubleQuoted,
    DoctypePublicIdentifierSingleQuoted,
    AfterDoctypePublicIdentifier,
    BetweenDoctypePublicAndSystemIdentifiers,
    AfterDoctypeSystemKeyword,
    BeforeDoctypeSystemIdentifier,
    DoctypeSystemIdentifierDoubleQuoted,
    DoctypeSystemIdentifierSingleQuoted,
    AfterDoctypeSystemIdentifier,
    BogusDoctype,
    CdataSection,
    CdataSectionBracket,
    CdataSectionEnd,
    ProcessingInstructionOpen,
    ProcessingInstructionTarget,
    AfterProcessingInstructionTarget,
    ProcessingInstructionData,
    ProcessingInstructionQuestionable,
}

/// <summary>
/// Pull tokenizer for the WHATWG HTML tokenization algorithm. Works on the original string; CRLF normalisation is done through an
/// offset map so that every span refers to the original source. Never throws.
/// </summary>
internal sealed class HtmlTokenizer
{
    private const int Eof = -1;
    private const char Replacement = '\uFFFD';

    private static readonly SearchValues<char> DataStop = SearchValues.Create("<&\0");
    private static readonly SearchValues<char> RawStop = SearchValues.Create("<\0");
    private static readonly SearchValues<char> NullStop = SearchValues.Create("\0");
    private static readonly SearchValues<char> CommentStop = SearchValues.Create("<-\0");
    private static readonly SearchValues<char> DoubleQuoteStop = SearchValues.Create("\"&\0");
    private static readonly SearchValues<char> SingleQuoteStop = SearchValues.Create("'&\0");
    private static readonly string[] AsciiStrings = BuildAsciiStrings();

    private static readonly int[] NumericReplacements = BuildNumericReplacements();

    private readonly string _source;
    private readonly string _text;
    private readonly int[]? _map;
    private readonly int _length;
    private readonly HtmlErrorLog _errors;
    private readonly Queue<HtmlToken> _queue = new();
    private readonly CharBuffer _chars = new();
    private readonly CharBuffer _name = new();
    private readonly CharBuffer _value = new();
    private readonly CharBuffer _data = new();
    private readonly CharBuffer _temp = new();
    private readonly Dictionary<string, string> _internTable = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string>.AlternateLookup<ReadOnlySpan<char>> _intern;

    private int _pos;
    private TokenizerState _state;
    private bool _eofSeen;

    private CharKind _charsKind;
    private int _charsStart;
    private int _charsEnd;

    private HtmlToken? _tag;
    private HtmlToken? _comment;
    private HtmlToken? _doctype;
    private HtmlToken? _pi;
    private HtmlAttributeToken? _attr;
    private int _tokenStart;
    private int _attrValueStart;

    public HtmlTokenizer(string source, HtmlErrorLog errors)
    {
        _source = source;
        _errors = errors;
        _intern = _internTable.GetAlternateLookup<ReadOnlySpan<char>>();
        if (source.Contains('\r', StringComparison.Ordinal))
        {
            (_text, _map) = Normalize(source);
        }
        else
        {
            _text = source;
        }

        _length = _text.Length;
        ScanInputErrors();
    }

    /// <summary>The tag name of the most recently emitted start tag (needed for "appropriate end tag").</summary>
    public string? LastStartTagName { get; set; }

    /// <summary>True when the adjusted current node is not in the HTML namespace (CDATA sections allowed).</summary>
    public bool AllowCdata { get; set; }

    public TokenizerState State
    {
        get => _state;
        set => _state = value;
    }

    public int SourceLength => _source.Length;

    public HtmlToken Next()
    {
        while (_queue.Count == 0)
        {
            if (_eofSeen)
            {
                return EofToken();
            }

            Step();
        }

        return _queue.Dequeue();
    }

    private static (string Text, int[] Map) Normalize(string source)
    {
        var sb = new System.Text.StringBuilder(source.Length);
        var map = new List<int>(source.Length);
        for (int i = 0; i < source.Length; i++)
        {
            char c = source[i];
            if (c == '\r')
            {
                sb.Append('\n');
                map.Add(i);
                if (i + 1 < source.Length && source[i + 1] == '\n')
                {
                    i++;
                }
            }
            else
            {
                sb.Append(c);
                map.Add(i);
            }
        }

        return (sb.ToString(), map.ToArray());
    }

    private static string[] BuildAsciiStrings()
    {
        var result = new string[128];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = ((char)i).ToString();
        }

        return result;
    }

    private static int[] BuildNumericReplacements()
    {
        var table = new int[32];
        (int Code, int Value)[] entries =
        [
            (0x80, 0x20AC), (0x82, 0x201A), (0x83, 0x0192), (0x84, 0x201E), (0x85, 0x2026), (0x86, 0x2020), (0x87, 0x2021),
            (0x88, 0x02C6), (0x89, 0x2030), (0x8A, 0x0160), (0x8B, 0x2039), (0x8C, 0x0152), (0x8E, 0x017D), (0x91, 0x2018),
            (0x92, 0x2019), (0x93, 0x201C), (0x94, 0x201D), (0x95, 0x2022), (0x96, 0x2013), (0x97, 0x2014), (0x98, 0x02DC),
            (0x99, 0x2122), (0x9A, 0x0161), (0x9B, 0x203A), (0x9C, 0x0153), (0x9E, 0x017E), (0x9F, 0x0178),
        ];
        foreach ((int code, int value) in entries)
        {
            table[code - 0x80] = value;
        }

        return table;
    }

    private static string CharString(char c) => c < 128 ? AsciiStrings[c] : c.ToString();

    private static bool IsWhitespace(int c) => c is '\t' or '\n' or '\f' or ' ' or '\r';

    private static CharKind Classify(char c) => c switch
    {
        '\t' or '\n' or '\f' or '\r' or ' ' => CharKind.Whitespace,
        '\0' => CharKind.Null,
        _ => CharKind.Other,
    };

    private int Orig(int index)
    {
        if (index >= _length)
        {
            return _source.Length;
        }

        return _map is null ? index : _map[index];
    }

    private TextSpan SpanOf(int start, int end)
    {
        int a = Orig(start);
        int b = Orig(Math.Max(start, end));
        return TextSpan.FromBounds(a, Math.Max(a, b));
    }

    private void Error(HtmlParseError error, int start, int end) => _errors.Report(error, SpanOf(start, end));

    private void ErrorHere(HtmlParseError error) => _errors.Report(error, SpanOf(Math.Min(_pos - 1, _length), Math.Min(_pos, _length)));

    private void ScanInputErrors()
    {
        if (!_errors.Enabled)
        {
            return;
        }

        string t = _text;
        for (int i = 0; i < t.Length; i++)
        {
            char c = t[i];
            if (c >= 0x20 && c < 0x7F)
            {
                continue;
            }

            if (char.IsHighSurrogate(c) && i + 1 < t.Length && char.IsLowSurrogate(t[i + 1]))
            {
                int cp = char.ConvertToUtf32(c, t[i + 1]);
                if ((cp & 0xFFFE) == 0xFFFE)
                {
                    Error(HtmlParseError.NoncharacterInInputStream, i, i + 2);
                }

                i++;
            }
            else if (char.IsSurrogate(c))
            {
                Error(HtmlParseError.SurrogateInInputStream, i, i + 1);
            }
            else if ((c >= 0xFDD0 && c <= 0xFDEF) || c == 0xFFFE || c == 0xFFFF)
            {
                Error(HtmlParseError.NoncharacterInInputStream, i, i + 1);
            }
            else if ((c < 0x20 && c is not ('\t' or '\n' or '\f' or '\0' or '\r')) || (c >= 0x7F && c <= 0x9F))
            {
                Error(HtmlParseError.ControlCharacterInInputStream, i, i + 1);
            }
        }
    }

    private string Intern(ReadOnlySpan<char> span)
    {
        if (span.Length == 1 && span[0] < 128)
        {
            return AsciiStrings[span[0]];
        }

        if (_intern.TryGetValue(span, out string? existing))
        {
            return existing;
        }

        string created = new(span);
        if (_internTable.Count < 4096)
        {
            _internTable.Add(created, created);
        }

        return created;
    }

    private HtmlToken EofToken() => new() { Kind = HtmlTokenKind.EndOfFile, Span = new TextSpan(_source.Length, 0) };

    // ---- emission ----

    private void FlushChars()
    {
        if (_chars.Length == 0)
        {
            return;
        }

        ReadOnlySpan<char> span = _chars.AsSpan();
        string data = span.Length == 1 && span[0] < 128 ? AsciiStrings[span[0]] : new string(span);
        _queue.Enqueue(new HtmlToken
        {
            Kind = HtmlTokenKind.Character,
            Data = data,
            CharKind = _charsKind,
            Span = SpanOf(_charsStart, _charsEnd),
        });
        _chars.Clear();
    }

    private void AppendChars(ReadOnlySpan<char> text, CharKind kind, int start, int end)
    {
        if (_chars.Length > 0 && (_charsKind != kind || _charsEnd != start))
        {
            FlushChars();
        }

        if (_chars.Length == 0)
        {
            _charsStart = start;
            _charsKind = kind;
        }

        _chars.Append(text);
        _charsEnd = end;
    }

    /// <summary>Emits a slice of the normalised text; every character maps 1:1 to the source.</summary>
    private void EmitRaw(int start, int end)
    {
        if (end <= start)
        {
            return;
        }

        ReadOnlySpan<char> all = _text.AsSpan(start, end - start);
        int runStart = 0;
        CharKind runKind = Classify(all[0]);
        for (int i = 1; i < all.Length; i++)
        {
            CharKind k = Classify(all[i]);
            if (k != runKind)
            {
                AppendChars(all[runStart..i], runKind, start + runStart, start + i);
                runStart = i;
                runKind = k;
            }
        }

        AppendChars(all[runStart..], runKind, start + runStart, end);
    }

    private void EmitChar(char c, int start, int end)
    {
        Span<char> one = [c];
        AppendChars(one, Classify(c), start, end);
    }

    private void EmitDecoded(string text, int start, int end)
    {
        CharKind kind = Classify(text[0]);
        AppendChars(text, kind, start, end);
    }

    private void EmitToken(HtmlToken token)
    {
        FlushChars();
        _queue.Enqueue(token);
    }

    private void EmitEof()
    {
        FlushChars();
        _eofSeen = true;
        _queue.Enqueue(EofToken());
    }

    private void EmitTag()
    {
        HtmlToken tag = _tag!;
        FinishAttributeIfAny();
        tag.Span = SpanOf(_tokenStart, _pos);
        if (tag.Kind == HtmlTokenKind.EndTag)
        {
            if (tag.Attributes is { Count: > 0 })
            {
                Error(HtmlParseError.EndTagWithAttributes, _tokenStart, _pos);
            }

            if (tag.SelfClosing)
            {
                Error(HtmlParseError.EndTagWithTrailingSolidus, _tokenStart, _pos);
            }
        }
        else
        {
            LastStartTagName = tag.Name;
        }

        _tag = null;
        _state = TokenizerState.Data;
        EmitToken(tag);
    }

    private void EmitComment()
    {
        HtmlToken comment = _comment!;
        comment.Data = _data.ToString();
        comment.Span = SpanOf(_tokenStart, _pos);
        _comment = null;
        _state = TokenizerState.Data;
        EmitToken(comment);
    }

    private void EmitDoctype()
    {
        HtmlToken doctype = _doctype!;
        doctype.Span = SpanOf(_tokenStart, _pos);
        _doctype = null;
        _state = TokenizerState.Data;
        EmitToken(doctype);
    }

    private void EmitPi()
    {
        HtmlToken pi = _pi!;
        pi.Data = _data.ToString();
        pi.Span = SpanOf(_tokenStart, _pos);
        _pi = null;
        _state = TokenizerState.Data;
        EmitToken(pi);
    }

    private void StartTag(HtmlTokenKind kind, int nameStart)
    {
        _tag = new HtmlToken { Kind = kind, Attributes = null };
        _tag.NameSpan = new TextSpan(Orig(nameStart), 0);
        _name.Clear();
        _tokenNameStart = nameStart;
    }

    private int _tokenNameStart;

    private void FinishTagName()
    {
        _tag!.Name = Intern(_name.AsSpan());
        _tag.NameSpan = SpanOf(_tokenNameStart, _pos - 1);
    }

    private void StartComment(string initial)
    {
        _comment = new HtmlToken { Kind = HtmlTokenKind.Comment };
        _data.Clear();
        _data.Append(initial);
    }

    private void StartDoctype(bool forceQuirks)
    {
        _doctype = new HtmlToken { Kind = HtmlTokenKind.Doctype, ForceQuirks = forceQuirks };
        _name.Clear();
    }

    private void FinishDoctypeName()
    {
        _doctype!.Name = _name.ToString();
        _doctype.HasName = true;
    }

    private void DoctypeForceQuirksEmit()
    {
        _doctype!.ForceQuirks = true;
        EmitDoctype();
    }

    // ---- attributes ----

    private void StartAttribute(int nameStart)
    {
        FinishAttributeIfAny();
        _attr = new HtmlAttributeToken { NameSpan = new TextSpan(Orig(nameStart), 0) };
        _attrNameStart = nameStart;
        _name.Clear();
        _value.Clear();
        _attrAdded = false;
    }

    private int _attrNameStart;
    private bool _attrAdded;

    private void FinishAttributeName()
    {
        if (_attr is null || _attrAdded)
        {
            return;
        }

        _attr.Name = Intern(_name.AsSpan());
        _attr.NameSpan = SpanOf(_attrNameStart, _pos - 1);
        _attrAdded = true;
        _tag!.Attributes ??= [];
        foreach (HtmlAttributeToken existing in _tag.Attributes)
        {
            if (existing.Name == _attr.Name)
            {
                Error(HtmlParseError.DuplicateAttribute, _attrNameStart, _pos - 1);
                return;
            }
        }

        _tag.Attributes.Add(_attr);
    }

    private void SetAttributeValue(int valueStart, int valueEnd)
    {
        if (_attr is null)
        {
            return;
        }

        _attr.Value = _value.ToString();
        _attr.ValueSpan = SpanOf(valueStart, valueEnd);
    }

    private void FinishAttributeIfAny()
    {
        _attr = null;
    }

    private void AppendValue(char c) => _value.Append(c);

    // ---- helpers for the main loop ----

    private int Consume()
    {
        int c = _pos < _length ? _text[_pos] : Eof;
        _pos++;
        return c;
    }

    private void Reconsume(TokenizerState state)
    {
        _pos--;
        _state = state;
    }

    private bool IsAppropriateEndTag() => _tag is { Kind: HtmlTokenKind.EndTag } t && LastStartTagName is { } last && string.Equals(t.Name, last, StringComparison.Ordinal);

    private bool StartsWithIgnoreCase(string keyword)
    {
        ReadOnlySpan<char> rest = _text.AsSpan(Math.Min(_pos, _length));
        return rest.StartsWith(keyword, StringComparison.OrdinalIgnoreCase);
    }

    private void EmitTempAsText(int from)
    {
        // "</" followed by the temporary buffer is exactly the consumed source text.
        EmitRaw(from, _pos);
    }

    private static char Lower(int c) => (char)(c + 0x20);

    private void Step()
    {
        int c;
        switch (_state)
        {
            case TokenizerState.Data:
            {
                if (_pos >= _length)
                {
                    EmitEof();
                    return;
                }

                int run = _text.AsSpan(_pos).IndexOfAny(DataStop);
                if (run < 0)
                {
                    EmitRaw(_pos, _length);
                    _pos = _length;
                    EmitEof();
                    return;
                }

                EmitRaw(_pos, _pos + run);
                _pos += run;
                c = Consume();
                switch (c)
                {
                    case '&':
                        ConsumeCharacterReference(TokenizerState.Data, _pos - 1);
                        break;
                    case '<':
                        _tokenStart = _pos - 1;
                        _state = TokenizerState.TagOpen;
                        break;
                    default:
                        ErrorHere(HtmlParseError.UnexpectedNullCharacter);
                        EmitChar('\0', _pos - 1, _pos);
                        break;
                }

                return;
            }

            case TokenizerState.Rcdata:
            {
                if (_pos >= _length)
                {
                    EmitEof();
                    return;
                }

                int run = _text.AsSpan(_pos).IndexOfAny(DataStop);
                if (run < 0)
                {
                    EmitRaw(_pos, _length);
                    _pos = _length;
                    EmitEof();
                    return;
                }

                EmitRaw(_pos, _pos + run);
                _pos += run;
                c = Consume();
                switch (c)
                {
                    case '&':
                        ConsumeCharacterReference(TokenizerState.Rcdata, _pos - 1);
                        break;
                    case '<':
                        _tokenStart = _pos - 1;
                        _state = TokenizerState.RcdataLessThan;
                        break;
                    default:
                        ErrorHere(HtmlParseError.UnexpectedNullCharacter);
                        EmitChar(Replacement, _pos - 1, _pos);
                        break;
                }

                return;
            }

            case TokenizerState.Rawtext:
            case TokenizerState.ScriptData:
            {
                if (_pos >= _length)
                {
                    EmitEof();
                    return;
                }

                int run = _text.AsSpan(_pos).IndexOfAny(RawStop);
                if (run < 0)
                {
                    EmitRaw(_pos, _length);
                    _pos = _length;
                    EmitEof();
                    return;
                }

                EmitRaw(_pos, _pos + run);
                _pos += run;
                c = Consume();
                if (c == '<')
                {
                    _tokenStart = _pos - 1;
                    _state = _state == TokenizerState.Rawtext ? TokenizerState.RawtextLessThan : TokenizerState.ScriptDataLessThan;
                }
                else
                {
                    ErrorHere(HtmlParseError.UnexpectedNullCharacter);
                    EmitChar(Replacement, _pos - 1, _pos);
                }

                return;
            }

            case TokenizerState.Plaintext:
            {
                if (_pos >= _length)
                {
                    EmitEof();
                    return;
                }

                int run = _text.AsSpan(_pos).IndexOfAny(NullStop);
                if (run < 0)
                {
                    EmitRaw(_pos, _length);
                    _pos = _length;
                    EmitEof();
                    return;
                }

                EmitRaw(_pos, _pos + run);
                _pos += run;
                Consume();
                ErrorHere(HtmlParseError.UnexpectedNullCharacter);
                EmitChar(Replacement, _pos - 1, _pos);
                return;
            }

            case TokenizerState.TagOpen:
                c = Consume();
                if (c == '!')
                {
                    _state = TokenizerState.MarkupDeclarationOpen;
                }
                else if (c == '/')
                {
                    _state = TokenizerState.EndTagOpen;
                }
                else if (IsAsciiAlpha(c))
                {
                    StartTag(HtmlTokenKind.StartTag, _pos - 1);
                    Reconsume(TokenizerState.TagName);
                }
                else if (c == '?')
                {
                    _temp.Clear();
                    _state = TokenizerState.ProcessingInstructionOpen;
                }
                else if (c == Eof)
                {
                    Error(HtmlParseError.EofBeforeTagName, _tokenStart, _length);
                    EmitRaw(_tokenStart, _length);
                    _pos = _length;
                    EmitEof();
                }
                else
                {
                    Error(HtmlParseError.InvalidFirstCharacterOfTagName, _tokenStart, _pos);
                    EmitRaw(_tokenStart, _tokenStart + 1);
                    Reconsume(TokenizerState.Data);
                }

                return;

            case TokenizerState.EndTagOpen:
                c = Consume();
                if (IsAsciiAlpha(c))
                {
                    StartTag(HtmlTokenKind.EndTag, _pos - 1);
                    Reconsume(TokenizerState.TagName);
                }
                else if (c == '>')
                {
                    Error(HtmlParseError.MissingEndTagName, _tokenStart, _pos);
                    _state = TokenizerState.Data;
                }
                else if (c == Eof)
                {
                    Error(HtmlParseError.EofBeforeTagName, _tokenStart, _length);
                    EmitRaw(_tokenStart, _length);
                    _pos = _length;
                    EmitEof();
                }
                else
                {
                    Error(HtmlParseError.InvalidFirstCharacterOfTagName, _tokenStart, _pos);
                    StartComment(string.Empty);
                    Reconsume(TokenizerState.BogusComment);
                }

                return;

            case TokenizerState.TagName:
            {
                // Fast path: copy a run of ordinary name characters.
                while (_pos < _length)
                {
                    char ch = _text[_pos];
                    if (ch is >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or ':')
                    {
                        _name.Append(ch);
                    }
                    else if (ch is >= 'A' and <= 'Z')
                    {
                        _name.Append((char)(ch + 0x20));
                    }
                    else
                    {
                        break;
                    }

                    _pos++;
                }

                c = Consume();
                if (IsWhitespace(c))
                {
                    FinishTagName();
                    _state = TokenizerState.BeforeAttributeName;
                }
                else if (c == '/')
                {
                    FinishTagName();
                    _state = TokenizerState.SelfClosingStartTag;
                }
                else if (c == '>')
                {
                    FinishTagName();
                    EmitTag();
                }
                else if (c == Eof)
                {
                    Error(HtmlParseError.EofInTag, _tokenStart, _length);
                    _tag = null;
                    EmitEof();
                }
                else if (c == 0)
                {
                    ErrorHere(HtmlParseError.UnexpectedNullCharacter);
                    _name.Append(Replacement);
                }
                else if (c is >= 'A' and <= 'Z')
                {
                    _name.Append(Lower(c));
                }
                else
                {
                    _name.Append((char)c);
                }

                return;
            }

            case TokenizerState.RcdataLessThan:
                c = Consume();
                if (c == '/')
                {
                    _temp.Clear();
                    _state = TokenizerState.RcdataEndTagOpen;
                }
                else
                {
                    EmitRaw(_tokenStart, _tokenStart + 1);
                    Reconsume(TokenizerState.Rcdata);
                }

                return;

            case TokenizerState.RawtextLessThan:
                c = Consume();
                if (c == '/')
                {
                    _temp.Clear();
                    _state = TokenizerState.RawtextEndTagOpen;
                }
                else
                {
                    EmitRaw(_tokenStart, _tokenStart + 1);
                    Reconsume(TokenizerState.Rawtext);
                }

                return;

            case TokenizerState.RcdataEndTagOpen:
                EndTagOpenRaw(TokenizerState.RcdataEndTagName, TokenizerState.Rcdata);
                return;
            case TokenizerState.RawtextEndTagOpen:
                EndTagOpenRaw(TokenizerState.RawtextEndTagName, TokenizerState.Rawtext);
                return;
            case TokenizerState.ScriptDataEndTagOpen:
                EndTagOpenRaw(TokenizerState.ScriptDataEndTagName, TokenizerState.ScriptData);
                return;
            case TokenizerState.ScriptDataEscapedEndTagOpen:
                EndTagOpenRaw(TokenizerState.ScriptDataEscapedEndTagName, TokenizerState.ScriptDataEscaped);
                return;

            case TokenizerState.RcdataEndTagName:
                EndTagNameRaw(TokenizerState.Rcdata);
                return;
            case TokenizerState.RawtextEndTagName:
                EndTagNameRaw(TokenizerState.Rawtext);
                return;
            case TokenizerState.ScriptDataEndTagName:
                EndTagNameRaw(TokenizerState.ScriptData);
                return;
            case TokenizerState.ScriptDataEscapedEndTagName:
                EndTagNameRaw(TokenizerState.ScriptDataEscaped);
                return;

            case TokenizerState.ScriptDataLessThan:
                c = Consume();
                if (c == '/')
                {
                    _temp.Clear();
                    _state = TokenizerState.ScriptDataEndTagOpen;
                }
                else if (c == '!')
                {
                    EmitRaw(_tokenStart, _pos);
                    _state = TokenizerState.ScriptDataEscapeStart;
                }
                else
                {
                    EmitRaw(_tokenStart, _tokenStart + 1);
                    Reconsume(TokenizerState.ScriptData);
                }

                return;

            case TokenizerState.ScriptDataEscapeStart:
                c = Consume();
                if (c == '-')
                {
                    EmitChar('-', _pos - 1, _pos);
                    _state = TokenizerState.ScriptDataEscapeStartDash;
                }
                else
                {
                    Reconsume(TokenizerState.ScriptData);
                }

                return;

            case TokenizerState.ScriptDataEscapeStartDash:
                c = Consume();
                if (c == '-')
                {
                    EmitChar('-', _pos - 1, _pos);
                    _state = TokenizerState.ScriptDataEscapedDashDash;
                }
                else
                {
                    Reconsume(TokenizerState.ScriptData);
                }

                return;

            case TokenizerState.ScriptDataEscaped:
                c = Consume();
                if (c == '-')
                {
                    EmitChar('-', _pos - 1, _pos);
                    _state = TokenizerState.ScriptDataEscapedDash;
                }
                else if (c == '<')
                {
                    _tokenStart = _pos - 1;
                    _state = TokenizerState.ScriptDataEscapedLessThan;
                }
                else
                {
                    ScriptTextChar(c);
                }

                return;

            case TokenizerState.ScriptDataEscapedDash:
                c = Consume();
                if (c == '-')
                {
                    EmitChar('-', _pos - 1, _pos);
                    _state = TokenizerState.ScriptDataEscapedDashDash;
                }
                else if (c == '<')
                {
                    _tokenStart = _pos - 1;
                    _state = TokenizerState.ScriptDataEscapedLessThan;
                }
                else
                {
                    _state = TokenizerState.ScriptDataEscaped;
                    ScriptTextChar(c);
                }

                return;

            case TokenizerState.ScriptDataEscapedDashDash:
                c = Consume();
                if (c == '-')
                {
                    EmitChar('-', _pos - 1, _pos);
                }
                else if (c == '<')
                {
                    _tokenStart = _pos - 1;
                    _state = TokenizerState.ScriptDataEscapedLessThan;
                }
                else if (c == '>')
                {
                    EmitChar('>', _pos - 1, _pos);
                    _state = TokenizerState.ScriptData;
                }
                else
                {
                    _state = TokenizerState.ScriptDataEscaped;
                    ScriptTextChar(c);
                }

                return;

            case TokenizerState.ScriptDataEscapedLessThan:
                c = Consume();
                if (c == '/')
                {
                    _temp.Clear();
                    _state = TokenizerState.ScriptDataEscapedEndTagOpen;
                }
                else if (IsAsciiAlpha(c))
                {
                    _temp.Clear();
                    EmitRaw(_tokenStart, _tokenStart + 1);
                    Reconsume(TokenizerState.ScriptDataDoubleEscapeStart);
                }
                else
                {
                    EmitRaw(_tokenStart, _tokenStart + 1);
                    Reconsume(TokenizerState.ScriptDataEscaped);
                }

                return;

            case TokenizerState.ScriptDataDoubleEscapeStart:
                c = Consume();
                if (IsWhitespace(c) || c == '/' || c == '>')
                {
                    _state = _temp.AsSpan().SequenceEqual("script") ? TokenizerState.ScriptDataDoubleEscaped : TokenizerState.ScriptDataEscaped;
                    EmitChar((char)c, _pos - 1, _pos);
                }
                else if (IsAsciiAlpha(c))
                {
                    _temp.Append(c >= 'A' && c <= 'Z' ? Lower(c) : (char)c);
                    EmitChar((char)c, _pos - 1, _pos);
                }
                else
                {
                    Reconsume(TokenizerState.ScriptDataEscaped);
                }

                return;

            case TokenizerState.ScriptDataDoubleEscaped:
                c = Consume();
                if (c == '-')
                {
                    EmitChar('-', _pos - 1, _pos);
                    _state = TokenizerState.ScriptDataDoubleEscapedDash;
                }
                else if (c == '<')
                {
                    EmitChar('<', _pos - 1, _pos);
                    _state = TokenizerState.ScriptDataDoubleEscapedLessThan;
                }
                else
                {
                    ScriptTextChar(c);
                }

                return;

            case TokenizerState.ScriptDataDoubleEscapedDash:
                c = Consume();
                if (c == '-')
                {
                    EmitChar('-', _pos - 1, _pos);
                    _state = TokenizerState.ScriptDataDoubleEscapedDashDash;
                }
                else if (c == '<')
                {
                    EmitChar('<', _pos - 1, _pos);
                    _state = TokenizerState.ScriptDataDoubleEscapedLessThan;
                }
                else
                {
                    _state = TokenizerState.ScriptDataDoubleEscaped;
                    ScriptTextChar(c);
                }

                return;

            case TokenizerState.ScriptDataDoubleEscapedDashDash:
                c = Consume();
                if (c == '-')
                {
                    EmitChar('-', _pos - 1, _pos);
                }
                else if (c == '<')
                {
                    EmitChar('<', _pos - 1, _pos);
                    _state = TokenizerState.ScriptDataDoubleEscapedLessThan;
                }
                else if (c == '>')
                {
                    EmitChar('>', _pos - 1, _pos);
                    _state = TokenizerState.ScriptData;
                }
                else
                {
                    _state = TokenizerState.ScriptDataDoubleEscaped;
                    ScriptTextChar(c);
                }

                return;

            case TokenizerState.ScriptDataDoubleEscapedLessThan:
                c = Consume();
                if (c == '/')
                {
                    _temp.Clear();
                    EmitChar('/', _pos - 1, _pos);
                    _state = TokenizerState.ScriptDataDoubleEscapeEnd;
                }
                else
                {
                    Reconsume(TokenizerState.ScriptDataDoubleEscaped);
                }

                return;

            case TokenizerState.ScriptDataDoubleEscapeEnd:
                c = Consume();
                if (IsWhitespace(c) || c == '/' || c == '>')
                {
                    _state = _temp.AsSpan().SequenceEqual("script") ? TokenizerState.ScriptDataEscaped : TokenizerState.ScriptDataDoubleEscaped;
                    EmitChar((char)c, _pos - 1, _pos);
                }
                else if (IsAsciiAlpha(c))
                {
                    _temp.Append(c >= 'A' && c <= 'Z' ? Lower(c) : (char)c);
                    EmitChar((char)c, _pos - 1, _pos);
                }
                else
                {
                    Reconsume(TokenizerState.ScriptDataDoubleEscaped);
                }

                return;

            case TokenizerState.BeforeAttributeName:
                c = Consume();
                if (IsWhitespace(c))
                {
                    return;
                }

                if (c == '/' || c == '>' || c == Eof)
                {
                    Reconsume(TokenizerState.AfterAttributeName);
                }
                else if (c == '=')
                {
                    ErrorHere(HtmlParseError.UnexpectedEqualsSignBeforeAttributeName);
                    StartAttribute(_pos - 1);
                    _name.Append('=');
                    _state = TokenizerState.AttributeName;
                }
                else
                {
                    StartAttribute(_pos - 1);
                    Reconsume(TokenizerState.AttributeName);
                }

                return;

            case TokenizerState.AttributeName:
                c = Consume();
                if (IsWhitespace(c) || c == '/' || c == '>' || c == Eof)
                {
                    Reconsume(TokenizerState.AfterAttributeName);
                    FinishAttributeNameAt(_pos);
                }
                else if (c == '=')
                {
                    FinishAttributeNameAt(_pos - 1);
                    _state = TokenizerState.BeforeAttributeValue;
                }
                else if (c is >= 'A' and <= 'Z')
                {
                    _name.Append(Lower(c));
                }
                else if (c == 0)
                {
                    ErrorHere(HtmlParseError.UnexpectedNullCharacter);
                    _name.Append(Replacement);
                }
                else
                {
                    if (c is '"' or '\'' or '<')
                    {
                        ErrorHere(HtmlParseError.UnexpectedCharacterInAttributeName);
                    }

                    _name.Append((char)c);
                }

                return;

            case TokenizerState.AfterAttributeName:
                c = Consume();
                if (IsWhitespace(c))
                {
                    return;
                }

                if (c == '/')
                {
                    _state = TokenizerState.SelfClosingStartTag;
                }
                else if (c == '=')
                {
                    _state = TokenizerState.BeforeAttributeValue;
                }
                else if (c == '>')
                {
                    EmitTag();
                }
                else if (c == Eof)
                {
                    Error(HtmlParseError.EofInTag, _tokenStart, _length);
                    _tag = null;
                    EmitEof();
                }
                else
                {
                    StartAttribute(_pos - 1);
                    Reconsume(TokenizerState.AttributeName);
                }

                return;

            case TokenizerState.BeforeAttributeValue:
                c = Consume();
                if (IsWhitespace(c))
                {
                    return;
                }

                if (c == '"')
                {
                    _attrValueStart = _pos;
                    _state = TokenizerState.AttributeValueDoubleQuoted;
                }
                else if (c == '\'')
                {
                    _attrValueStart = _pos;
                    _state = TokenizerState.AttributeValueSingleQuoted;
                }
                else if (c == '>')
                {
                    ErrorHere(HtmlParseError.MissingAttributeValue);
                    EmitTag();
                }
                else
                {
                    _attrValueStart = _pos - 1;
                    Reconsume(TokenizerState.AttributeValueUnquoted);
                }

                return;

            case TokenizerState.AttributeValueDoubleQuoted:
            case TokenizerState.AttributeValueSingleQuoted:
            {
                bool dq = _state == TokenizerState.AttributeValueDoubleQuoted;
                if (_pos < _length)
                {
                    int run = _text.AsSpan(_pos).IndexOfAny(dq ? DoubleQuoteStop : SingleQuoteStop);
                    int take = run < 0 ? _length - _pos : run;
                    _value.Append(_text.AsSpan(_pos, take));
                    _pos += take;
                }

                c = Consume();
                if (c == (dq ? '"' : '\''))
                {
                    SetAttributeValue(_attrValueStart, _pos - 1);
                    _state = TokenizerState.AfterAttributeValueQuoted;
                }
                else if (c == '&')
                {
                    ConsumeCharacterReference(_state, _pos - 1);
                }
                else if (c == 0)
                {
                    ErrorHere(HtmlParseError.UnexpectedNullCharacter);
                    _value.Append(Replacement);
                }
                else
                {
                    Error(HtmlParseError.EofInTag, _tokenStart, _length);
                    _tag = null;
                    EmitEof();
                }

                return;
            }

            case TokenizerState.AttributeValueUnquoted:
                c = Consume();
                if (IsWhitespace(c))
                {
                    SetAttributeValue(_attrValueStart, _pos - 1);
                    _state = TokenizerState.BeforeAttributeName;
                }
                else if (c == '&')
                {
                    ConsumeCharacterReference(TokenizerState.AttributeValueUnquoted, _pos - 1);
                }
                else if (c == '>')
                {
                    SetAttributeValue(_attrValueStart, _pos - 1);
                    EmitTag();
                }
                else if (c == 0)
                {
                    ErrorHere(HtmlParseError.UnexpectedNullCharacter);
                    _value.Append(Replacement);
                }
                else if (c == Eof)
                {
                    Error(HtmlParseError.EofInTag, _tokenStart, _length);
                    _tag = null;
                    EmitEof();
                }
                else
                {
                    if (c is '"' or '\'' or '<' or '=' or '`')
                    {
                        ErrorHere(HtmlParseError.UnexpectedCharacterInUnquotedAttributeValue);
                    }

                    _value.Append((char)c);
                }

                return;

            case TokenizerState.AfterAttributeValueQuoted:
                c = Consume();
                if (IsWhitespace(c))
                {
                    _state = TokenizerState.BeforeAttributeName;
                }
                else if (c == '/')
                {
                    _state = TokenizerState.SelfClosingStartTag;
                }
                else if (c == '>')
                {
                    EmitTag();
                }
                else if (c == Eof)
                {
                    Error(HtmlParseError.EofInTag, _tokenStart, _length);
                    _tag = null;
                    EmitEof();
                }
                else
                {
                    ErrorHere(HtmlParseError.MissingWhitespaceBetweenAttributes);
                    Reconsume(TokenizerState.BeforeAttributeName);
                }

                return;

            case TokenizerState.SelfClosingStartTag:
                c = Consume();
                if (c == '>')
                {
                    _tag!.SelfClosing = true;
                    EmitTag();
                }
                else if (c == Eof)
                {
                    Error(HtmlParseError.EofInTag, _tokenStart, _length);
                    _tag = null;
                    EmitEof();
                }
                else
                {
                    ErrorHere(HtmlParseError.UnexpectedSolidusInTag);
                    Reconsume(TokenizerState.BeforeAttributeName);
                }

                return;

            case TokenizerState.BogusComment:
                c = Consume();
                if (c == '>')
                {
                    EmitComment();
                }
                else if (c == Eof)
                {
                    _pos = _length;
                    EmitComment();
                    EmitEof();
                }
                else if (c == 0)
                {
                    ErrorHere(HtmlParseError.UnexpectedNullCharacter);
                    _data.Append(Replacement);
                }
                else
                {
                    _data.Append((char)c);
                }

                return;

            case TokenizerState.MarkupDeclarationOpen:
                if (_text.AsSpan(_pos).StartsWith("--", StringComparison.Ordinal))
                {
                    _pos += 2;
                    StartComment(string.Empty);
                    _state = TokenizerState.CommentStart;
                }
                else if (StartsWithIgnoreCase("DOCTYPE"))
                {
                    _pos += 7;
                    _state = TokenizerState.Doctype;
                }
                else if (_text.AsSpan(_pos).StartsWith("[CDATA[", StringComparison.Ordinal))
                {
                    _pos += 7;
                    if (AllowCdata)
                    {
                        _state = TokenizerState.CdataSection;
                    }
                    else
                    {
                        Error(HtmlParseError.CdataInHtmlContent, _tokenStart, _pos);
                        StartComment("[CDATA[");
                        _state = TokenizerState.BogusComment;
                    }
                }
                else
                {
                    Error(HtmlParseError.IncorrectlyOpenedComment, _tokenStart, _pos);
                    StartComment(string.Empty);
                    _state = TokenizerState.BogusComment;
                }

                return;

            case TokenizerState.CommentStart:
                c = Consume();
                if (c == '-')
                {
                    _state = TokenizerState.CommentStartDash;
                }
                else if (c == '>')
                {
                    ErrorHere(HtmlParseError.AbruptClosingOfEmptyComment);
                    EmitComment();
                }
                else
                {
                    Reconsume(TokenizerState.Comment);
                }

                return;

            case TokenizerState.CommentStartDash:
                c = Consume();
                if (c == '-')
                {
                    _state = TokenizerState.CommentEnd;
                }
                else if (c == '>')
                {
                    ErrorHere(HtmlParseError.AbruptClosingOfEmptyComment);
                    EmitComment();
                }
                else if (c == Eof)
                {
                    CommentEof();
                }
                else
                {
                    _data.Append('-');
                    Reconsume(TokenizerState.Comment);
                }

                return;

            case TokenizerState.Comment:
            {
                if (_pos < _length)
                {
                    int run = _text.AsSpan(_pos).IndexOfAny(CommentStop);
                    int take = run < 0 ? _length - _pos : run;
                    _data.Append(_text.AsSpan(_pos, take));
                    _pos += take;
                }

                c = Consume();
                if (c == '<')
                {
                    _data.Append('<');
                    _state = TokenizerState.CommentLessThan;
                }
                else if (c == '-')
                {
                    _state = TokenizerState.CommentEndDash;
                }
                else if (c == 0)
                {
                    ErrorHere(HtmlParseError.UnexpectedNullCharacter);
                    _data.Append(Replacement);
                }
                else
                {
                    CommentEof();
                }

                return;
            }

            case TokenizerState.CommentLessThan:
                c = Consume();
                if (c == '!')
                {
                    _data.Append('!');
                    _state = TokenizerState.CommentLessThanBang;
                }
                else if (c == '<')
                {
                    _data.Append('<');
                }
                else
                {
                    Reconsume(TokenizerState.Comment);
                }

                return;

            case TokenizerState.CommentLessThanBang:
                c = Consume();
                if (c == '-')
                {
                    _state = TokenizerState.CommentLessThanBangDash;
                }
                else
                {
                    Reconsume(TokenizerState.Comment);
                }

                return;

            case TokenizerState.CommentLessThanBangDash:
                c = Consume();
                if (c == '-')
                {
                    _state = TokenizerState.CommentLessThanBangDashDash;
                }
                else
                {
                    Reconsume(TokenizerState.CommentEndDash);
                }

                return;

            case TokenizerState.CommentLessThanBangDashDash:
                c = Consume();
                if (c != '>' && c != Eof)
                {
                    ErrorHere(HtmlParseError.NestedComment);
                }

                Reconsume(TokenizerState.CommentEnd);
                return;

            case TokenizerState.CommentEndDash:
                c = Consume();
                if (c == '-')
                {
                    _state = TokenizerState.CommentEnd;
                }
                else if (c == Eof)
                {
                    CommentEof();
                }
                else
                {
                    _data.Append('-');
                    Reconsume(TokenizerState.Comment);
                }

                return;

            case TokenizerState.CommentEnd:
                c = Consume();
                if (c == '>')
                {
                    EmitComment();
                }
                else if (c == '!')
                {
                    _state = TokenizerState.CommentEndBang;
                }
                else if (c == '-')
                {
                    _data.Append('-');
                }
                else if (c == Eof)
                {
                    CommentEof();
                }
                else
                {
                    _data.Append("--");
                    Reconsume(TokenizerState.Comment);
                }

                return;

            case TokenizerState.CommentEndBang:
                c = Consume();
                if (c == '-')
                {
                    _data.Append("--!");
                    _state = TokenizerState.CommentEndDash;
                }
                else if (c == '>')
                {
                    ErrorHere(HtmlParseError.IncorrectlyClosedComment);
                    EmitComment();
                }
                else if (c == Eof)
                {
                    CommentEof();
                }
                else
                {
                    _data.Append("--!");
                    Reconsume(TokenizerState.Comment);
                }

                return;

            case TokenizerState.Doctype:
                c = Consume();
                if (IsWhitespace(c))
                {
                    _state = TokenizerState.BeforeDoctypeName;
                }
                else if (c == '>')
                {
                    Reconsume(TokenizerState.BeforeDoctypeName);
                }
                else if (c == Eof)
                {
                    DoctypeEof(createNew: true);
                }
                else
                {
                    ErrorHere(HtmlParseError.MissingWhitespaceBeforeDoctypeName);
                    Reconsume(TokenizerState.BeforeDoctypeName);
                }

                return;

            case TokenizerState.BeforeDoctypeName:
                c = Consume();
                if (IsWhitespace(c))
                {
                    return;
                }

                if (c == '>')
                {
                    ErrorHere(HtmlParseError.MissingDoctypeName);
                    StartDoctype(forceQuirks: true);
                    EmitDoctype();
                }
                else if (c == Eof)
                {
                    DoctypeEof(createNew: true);
                }
                else
                {
                    StartDoctype(forceQuirks: false);
                    if (c == 0)
                    {
                        ErrorHere(HtmlParseError.UnexpectedNullCharacter);
                        _name.Append(Replacement);
                    }
                    else
                    {
                        _name.Append(c is >= 'A' and <= 'Z' ? Lower(c) : (char)c);
                    }

                    _state = TokenizerState.DoctypeName;
                }

                return;

            case TokenizerState.DoctypeName:
                c = Consume();
                if (IsWhitespace(c))
                {
                    FinishDoctypeName();
                    _state = TokenizerState.AfterDoctypeName;
                }
                else if (c == '>')
                {
                    FinishDoctypeName();
                    EmitDoctype();
                }
                else if (c == Eof)
                {
                    FinishDoctypeName();
                    DoctypeEof(createNew: false);
                }
                else if (c == 0)
                {
                    ErrorHere(HtmlParseError.UnexpectedNullCharacter);
                    _name.Append(Replacement);
                }
                else
                {
                    _name.Append(c is >= 'A' and <= 'Z' ? Lower(c) : (char)c);
                }

                return;

            case TokenizerState.AfterDoctypeName:
                c = Consume();
                if (IsWhitespace(c))
                {
                    return;
                }

                if (c == '>')
                {
                    EmitDoctype();
                }
                else if (c == Eof)
                {
                    DoctypeEof(createNew: false);
                }
                else
                {
                    _pos--;
                    if (StartsWithIgnoreCase("PUBLIC"))
                    {
                        _pos += 6;
                        _state = TokenizerState.AfterDoctypePublicKeyword;
                    }
                    else if (StartsWithIgnoreCase("SYSTEM"))
                    {
                        _pos += 6;
                        _state = TokenizerState.AfterDoctypeSystemKeyword;
                    }
                    else
                    {
                        _pos++;
                        ErrorHere(HtmlParseError.InvalidCharacterSequenceAfterDoctypeName);
                        _doctype!.ForceQuirks = true;
                        Reconsume(TokenizerState.BogusDoctype);
                    }
                }

                return;

            case TokenizerState.AfterDoctypePublicKeyword:
                c = Consume();
                if (IsWhitespace(c))
                {
                    _state = TokenizerState.BeforeDoctypePublicIdentifier;
                }
                else if (c == '"' || c == '\'')
                {
                    ErrorHere(HtmlParseError.MissingWhitespaceAfterDoctypePublicKeyword);
                    BeginIdentifier(isPublic: true);
                    _state = c == '"' ? TokenizerState.DoctypePublicIdentifierDoubleQuoted : TokenizerState.DoctypePublicIdentifierSingleQuoted;
                }
                else if (c == '>')
                {
                    ErrorHere(HtmlParseError.MissingDoctypePublicIdentifier);
                    DoctypeForceQuirksEmit();
                }
                else if (c == Eof)
                {
                    DoctypeEof(createNew: false);
                }
                else
                {
                    ErrorHere(HtmlParseError.MissingQuoteBeforeDoctypePublicIdentifier);
                    _doctype!.ForceQuirks = true;
                    Reconsume(TokenizerState.BogusDoctype);
                }

                return;

            case TokenizerState.BeforeDoctypePublicIdentifier:
                c = Consume();
                if (IsWhitespace(c))
                {
                    return;
                }

                if (c == '"' || c == '\'')
                {
                    BeginIdentifier(isPublic: true);
                    _state = c == '"' ? TokenizerState.DoctypePublicIdentifierDoubleQuoted : TokenizerState.DoctypePublicIdentifierSingleQuoted;
                }
                else if (c == '>')
                {
                    ErrorHere(HtmlParseError.MissingDoctypePublicIdentifier);
                    DoctypeForceQuirksEmit();
                }
                else if (c == Eof)
                {
                    DoctypeEof(createNew: false);
                }
                else
                {
                    ErrorHere(HtmlParseError.MissingQuoteBeforeDoctypePublicIdentifier);
                    _doctype!.ForceQuirks = true;
                    Reconsume(TokenizerState.BogusDoctype);
                }

                return;

            case TokenizerState.DoctypePublicIdentifierDoubleQuoted:
            case TokenizerState.DoctypePublicIdentifierSingleQuoted:
                c = Consume();
                if (c == (_state == TokenizerState.DoctypePublicIdentifierDoubleQuoted ? '"' : '\''))
                {
                    _doctype!.PublicId = _data.ToString();
                    _state = TokenizerState.AfterDoctypePublicIdentifier;
                }
                else if (c == 0)
                {
                    ErrorHere(HtmlParseError.UnexpectedNullCharacter);
                    _data.Append(Replacement);
                }
                else if (c == '>')
                {
                    ErrorHere(HtmlParseError.AbruptDoctypePublicIdentifier);
                    _doctype!.PublicId = _data.ToString();
                    DoctypeForceQuirksEmit();
                }
                else if (c == Eof)
                {
                    _doctype!.PublicId = _data.ToString();
                    DoctypeEof(createNew: false);
                }
                else
                {
                    _data.Append((char)c);
                }

                return;

            case TokenizerState.AfterDoctypePublicIdentifier:
                c = Consume();
                if (IsWhitespace(c))
                {
                    _state = TokenizerState.BetweenDoctypePublicAndSystemIdentifiers;
                }
                else if (c == '>')
                {
                    EmitDoctype();
                }
                else if (c == '"' || c == '\'')
                {
                    ErrorHere(HtmlParseError.MissingWhitespaceBetweenDoctypePublicAndSystemIdentifiers);
                    BeginIdentifier(isPublic: false);
                    _state = c == '"' ? TokenizerState.DoctypeSystemIdentifierDoubleQuoted : TokenizerState.DoctypeSystemIdentifierSingleQuoted;
                }
                else if (c == Eof)
                {
                    DoctypeEof(createNew: false);
                }
                else
                {
                    ErrorHere(HtmlParseError.MissingQuoteBeforeDoctypeSystemIdentifier);
                    _doctype!.ForceQuirks = true;
                    Reconsume(TokenizerState.BogusDoctype);
                }

                return;

            case TokenizerState.BetweenDoctypePublicAndSystemIdentifiers:
                c = Consume();
                if (IsWhitespace(c))
                {
                    return;
                }

                if (c == '>')
                {
                    EmitDoctype();
                }
                else if (c == '"' || c == '\'')
                {
                    BeginIdentifier(isPublic: false);
                    _state = c == '"' ? TokenizerState.DoctypeSystemIdentifierDoubleQuoted : TokenizerState.DoctypeSystemIdentifierSingleQuoted;
                }
                else if (c == Eof)
                {
                    DoctypeEof(createNew: false);
                }
                else
                {
                    ErrorHere(HtmlParseError.MissingQuoteBeforeDoctypeSystemIdentifier);
                    _doctype!.ForceQuirks = true;
                    Reconsume(TokenizerState.BogusDoctype);
                }

                return;

            case TokenizerState.AfterDoctypeSystemKeyword:
                c = Consume();
                if (IsWhitespace(c))
                {
                    _state = TokenizerState.BeforeDoctypeSystemIdentifier;
                }
                else if (c == '"' || c == '\'')
                {
                    ErrorHere(HtmlParseError.MissingWhitespaceAfterDoctypeSystemKeyword);
                    BeginIdentifier(isPublic: false);
                    _state = c == '"' ? TokenizerState.DoctypeSystemIdentifierDoubleQuoted : TokenizerState.DoctypeSystemIdentifierSingleQuoted;
                }
                else if (c == '>')
                {
                    ErrorHere(HtmlParseError.MissingDoctypeSystemIdentifier);
                    DoctypeForceQuirksEmit();
                }
                else if (c == Eof)
                {
                    DoctypeEof(createNew: false);
                }
                else
                {
                    ErrorHere(HtmlParseError.MissingQuoteBeforeDoctypeSystemIdentifier);
                    _doctype!.ForceQuirks = true;
                    Reconsume(TokenizerState.BogusDoctype);
                }

                return;

            case TokenizerState.BeforeDoctypeSystemIdentifier:
                c = Consume();
                if (IsWhitespace(c))
                {
                    return;
                }

                if (c == '"' || c == '\'')
                {
                    BeginIdentifier(isPublic: false);
                    _state = c == '"' ? TokenizerState.DoctypeSystemIdentifierDoubleQuoted : TokenizerState.DoctypeSystemIdentifierSingleQuoted;
                }
                else if (c == '>')
                {
                    ErrorHere(HtmlParseError.MissingDoctypeSystemIdentifier);
                    DoctypeForceQuirksEmit();
                }
                else if (c == Eof)
                {
                    DoctypeEof(createNew: false);
                }
                else
                {
                    ErrorHere(HtmlParseError.MissingQuoteBeforeDoctypeSystemIdentifier);
                    _doctype!.ForceQuirks = true;
                    Reconsume(TokenizerState.BogusDoctype);
                }

                return;

            case TokenizerState.DoctypeSystemIdentifierDoubleQuoted:
            case TokenizerState.DoctypeSystemIdentifierSingleQuoted:
                c = Consume();
                if (c == (_state == TokenizerState.DoctypeSystemIdentifierDoubleQuoted ? '"' : '\''))
                {
                    _doctype!.SystemId = _data.ToString();
                    _state = TokenizerState.AfterDoctypeSystemIdentifier;
                }
                else if (c == 0)
                {
                    ErrorHere(HtmlParseError.UnexpectedNullCharacter);
                    _data.Append(Replacement);
                }
                else if (c == '>')
                {
                    ErrorHere(HtmlParseError.AbruptDoctypeSystemIdentifier);
                    _doctype!.SystemId = _data.ToString();
                    DoctypeForceQuirksEmit();
                }
                else if (c == Eof)
                {
                    _doctype!.SystemId = _data.ToString();
                    DoctypeEof(createNew: false);
                }
                else
                {
                    _data.Append((char)c);
                }

                return;

            case TokenizerState.AfterDoctypeSystemIdentifier:
                c = Consume();
                if (IsWhitespace(c))
                {
                    return;
                }

                if (c == '>')
                {
                    EmitDoctype();
                }
                else if (c == Eof)
                {
                    DoctypeEof(createNew: false);
                }
                else
                {
                    ErrorHere(HtmlParseError.UnexpectedCharacterAfterDoctypeSystemIdentifier);
                    Reconsume(TokenizerState.BogusDoctype);
                }

                return;

            case TokenizerState.BogusDoctype:
                c = Consume();
                if (c == '>')
                {
                    EmitDoctype();
                }
                else if (c == Eof)
                {
                    _pos = _length;
                    EmitDoctype();
                    EmitEof();
                }
                else if (c == 0)
                {
                    ErrorHere(HtmlParseError.UnexpectedNullCharacter);
                }

                return;

            case TokenizerState.CdataSection:
                c = Consume();
                if (c == ']')
                {
                    _tokenStart = _pos - 1;
                    _state = TokenizerState.CdataSectionBracket;
                }
                else if (c == Eof)
                {
                    Error(HtmlParseError.EofInCdata, _length, _length);
                    EmitEof();
                }
                else
                {
                    EmitChar((char)c, _pos - 1, _pos);
                }

                return;

            case TokenizerState.CdataSectionBracket:
                c = Consume();
                if (c == ']')
                {
                    _state = TokenizerState.CdataSectionEnd;
                }
                else
                {
                    EmitChar(']', _tokenStart, _tokenStart + 1);
                    Reconsume(TokenizerState.CdataSection);
                }

                return;

            case TokenizerState.CdataSectionEnd:
                c = Consume();
                if (c == ']')
                {
                    EmitChar(']', _pos - 1, _pos);
                }
                else if (c == '>')
                {
                    _state = TokenizerState.Data;
                }
                else
                {
                    EmitChar(']', _pos - 3, _pos - 2);
                    EmitChar(']', _pos - 2, _pos - 1);
                    Reconsume(TokenizerState.CdataSection);
                }

                return;

            case TokenizerState.ProcessingInstructionOpen:
                c = Consume();
                if (IsAsciiAlpha(c) || c == '_')
                {
                    Reconsume(TokenizerState.ProcessingInstructionTarget);
                }
                else if (c == Eof)
                {
                    Error(HtmlParseError.EofInProcessingInstruction, _tokenStart, _length);
                    EmitEof();
                }
                else
                {
                    ErrorHere(HtmlParseError.InvalidFirstCharacterOfProcessingInstructionTarget);
                    TempToComment();
                    Reconsume(TokenizerState.BogusComment);
                }

                return;

            case TokenizerState.ProcessingInstructionTarget:
                c = Consume();
                if (IsWhitespace(c) || c == '?' || c == '>')
                {
                    ReadOnlySpan<char> target = _temp.AsSpan();
                    if (target.Equals("xml", StringComparison.OrdinalIgnoreCase) || target.Equals("xml-stylesheet", StringComparison.OrdinalIgnoreCase))
                    {
                        ErrorHere(HtmlParseError.DisallowedProcessingInstructionTarget);
                        TempToComment();
                        Reconsume(TokenizerState.BogusComment);
                    }
                    else
                    {
                        _pi = new HtmlToken { Kind = HtmlTokenKind.ProcessingInstruction, Name = _temp.ToString() };
                        _data.Clear();
                        Reconsume(TokenizerState.AfterProcessingInstructionTarget);
                    }
                }
                else if (c == Eof)
                {
                    Error(HtmlParseError.EofInProcessingInstruction, _tokenStart, _length);
                    EmitEof();
                }
                else if (c < 128 && (char.IsAsciiLetterOrDigit((char)c) || c == '-' || c == '_'))
                {
                    _temp.Append((char)c);
                }
                else
                {
                    ErrorHere(HtmlParseError.InvalidProcessingInstructionTarget);
                    TempToComment();
                    Reconsume(TokenizerState.BogusComment);
                }

                return;

            case TokenizerState.AfterProcessingInstructionTarget:
                c = Consume();
                if (!IsWhitespace(c))
                {
                    Reconsume(TokenizerState.ProcessingInstructionData);
                }

                return;

            case TokenizerState.ProcessingInstructionData:
                c = Consume();
                if (c == '?')
                {
                    _state = TokenizerState.ProcessingInstructionQuestionable;
                }
                else if (c == '>')
                {
                    EmitPi();
                }
                else if (c == Eof)
                {
                    Error(HtmlParseError.EofInProcessingInstruction, _tokenStart, _length);
                    EmitEof();
                }
                else
                {
                    _data.Append((char)c);
                }

                return;

            case TokenizerState.ProcessingInstructionQuestionable:
                c = Consume();
                if (c == '>')
                {
                    EmitPi();
                }
                else if (c == Eof)
                {
                    Error(HtmlParseError.EofInProcessingInstruction, _tokenStart, _length);
                    EmitEof();
                }
                else
                {
                    _data.Append('?');
                    Reconsume(TokenizerState.ProcessingInstructionData);
                }

                return;

            default:
                // Unreachable for valid states; terminate gracefully rather than throw.
                EmitEof();
                return;
        }
    }

    private static bool IsAsciiAlpha(int c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z';

    private void TempToComment()
    {
        StartComment("?");
        _data.Append(_temp.AsSpan());
    }

    private void FinishAttributeNameAt(int end)
    {
        // The name ends before the character that terminated it; _pos - 1 is that character for '=' and EOF handling.
        int saved = _pos;
        _pos = end + 1;
        FinishAttributeName();
        _pos = saved;
    }

    private void BeginIdentifier(bool isPublic)
    {
        _data.Clear();
        if (isPublic)
        {
            _doctype!.PublicId = string.Empty;
        }
        else
        {
            _doctype!.SystemId = string.Empty;
        }
    }

    private void CommentEof()
    {
        Error(HtmlParseError.EofInComment, _tokenStart, _length);
        _pos = _length;
        EmitComment();
        EmitEof();
    }

    private void DoctypeEof(bool createNew)
    {
        Error(HtmlParseError.EofInDoctype, _tokenStart, _length);
        if (createNew)
        {
            StartDoctype(forceQuirks: true);
        }

        _doctype!.ForceQuirks = true;
        _pos = _length;
        EmitDoctype();
        EmitEof();
    }

    private void ScriptTextChar(int c)
    {
        if (c == 0)
        {
            ErrorHere(HtmlParseError.UnexpectedNullCharacter);
            EmitChar(Replacement, _pos - 1, _pos);
        }
        else if (c == Eof)
        {
            Error(HtmlParseError.EofInScriptHtmlCommentLikeText, _length, _length);
            EmitEof();
        }
        else
        {
            EmitChar((char)c, _pos - 1, _pos);
        }
    }

    private void EndTagOpenRaw(TokenizerState nameState, TokenizerState fallback)
    {
        int c = Consume();
        if (IsAsciiAlpha(c))
        {
            StartTag(HtmlTokenKind.EndTag, _pos - 1);
            Reconsume(nameState);
        }
        else
        {
            EmitRaw(_tokenStart, _tokenStart + 2);
            Reconsume(fallback);
        }
    }

    private void EndTagNameRaw(TokenizerState fallback)
    {
        int c = Consume();
        if (IsWhitespace(c) || c == '/' || c == '>')
        {
            FinishTagName();
            if (IsAppropriateEndTag())
            {
                if (c == '/')
                {
                    _state = TokenizerState.SelfClosingStartTag;
                }
                else if (c == '>')
                {
                    EmitTag();
                }
                else
                {
                    _state = TokenizerState.BeforeAttributeName;
                }

                return;
            }
        }
        else if (IsAsciiAlpha(c))
        {
            _name.Append(c >= 'A' && c <= 'Z' ? Lower(c) : (char)c);
            _temp.Append((char)c);
            return;
        }

        // Anything else (or a non-appropriate end tag): the consumed "</name" is plain text.
        _tag = null;
        EmitRaw(_tokenStart, _pos - 1);
        Reconsume(fallback);
    }

    // ---- character references ----

    private void ConsumeCharacterReference(TokenizerState returnState, int ampersandPos)
    {
        bool inAttribute = returnState is TokenizerState.AttributeValueDoubleQuoted or TokenizerState.AttributeValueSingleQuoted or TokenizerState.AttributeValueUnquoted;
        _state = returnState;
        int c = _pos < _length ? _text[_pos] : Eof;
        if (char.IsAsciiLetterOrDigit((char)Math.Max(c, 0)) && c != Eof)
        {
            ConsumeNamed(inAttribute, ampersandPos);
        }
        else if (c == '#')
        {
            _pos++;
            ConsumeNumeric(inAttribute, ampersandPos);
        }
        else
        {
            EmitLiteral(inAttribute, ampersandPos, ampersandPos + 1);
        }
    }

    private void EmitLiteral(bool inAttribute, int start, int end)
    {
        if (inAttribute)
        {
            _value.Append(_text.AsSpan(start, end - start));
        }
        else
        {
            EmitRaw(start, end);
        }
    }

    private void EmitReference(bool inAttribute, string value, int start, int end)
    {
        if (inAttribute)
        {
            _value.Append(value);
        }
        else
        {
            EmitDecoded(value, start, end);
        }
    }

    private void ConsumeNamed(bool inAttribute, int ampersandPos)
    {
        ReadOnlySpan<char> rest = _text.AsSpan(_pos);
        if (NamedCharacterReferences.TryMatch(rest, out string value, out int consumed, out bool semicolon))
        {
            int end = _pos + consumed;
            if (!semicolon && inAttribute && end < _length && (_text[end] == '=' || char.IsAsciiLetterOrDigit(_text[end])))
            {
                EmitLiteral(inAttribute, ampersandPos, end);
                _pos = end;
                return;
            }

            if (!semicolon)
            {
                Error(HtmlParseError.MissingSemicolonAfterCharacterReference, ampersandPos, end);
            }

            _pos = end;
            EmitReference(inAttribute, value, ampersandPos, end);
            return;
        }

        int run = 0;
        while (run < rest.Length && char.IsAsciiLetterOrDigit(rest[run]))
        {
            run++;
        }

        if (run < rest.Length && rest[run] == ';')
        {
            Error(HtmlParseError.UnknownNamedCharacterReference, ampersandPos, _pos + run + 1);
        }

        EmitLiteral(inAttribute, ampersandPos, _pos + run);
        _pos += run;
    }

    private void ConsumeNumeric(bool inAttribute, int ampersandPos)
    {
        bool hex = false;
        if (_pos < _length && (_text[_pos] == 'x' || _text[_pos] == 'X'))
        {
            hex = true;
            _pos++;
        }

        int digitsStart = _pos;
        long code = 0;
        while (_pos < _length)
        {
            char d = _text[_pos];
            int v;
            if (d is >= '0' and <= '9')
            {
                v = d - '0';
            }
            else if (hex && d is >= 'a' and <= 'f')
            {
                v = d - 'a' + 10;
            }
            else if (hex && d is >= 'A' and <= 'F')
            {
                v = d - 'A' + 10;
            }
            else
            {
                break;
            }

            if (code <= 0x10FFFF)
            {
                code = (code * (hex ? 16 : 10)) + v;
            }

            _pos++;
        }

        if (_pos == digitsStart)
        {
            Error(HtmlParseError.AbsenceOfDigitsInNumericCharacterReference, ampersandPos, _pos);
            EmitLiteral(inAttribute, ampersandPos, _pos);
            return;
        }

        if (_pos < _length && _text[_pos] == ';')
        {
            _pos++;
        }
        else
        {
            Error(HtmlParseError.MissingSemicolonAfterCharacterReference, ampersandPos, _pos);
        }

        int cp = (int)Math.Min(code, 0x110000);
        TextSpan errorSpan = SpanOf(ampersandPos, _pos);
        if (cp == 0)
        {
            _errors.Report(HtmlParseError.NullCharacterReference, errorSpan);
            cp = Replacement;
        }
        else if (cp > 0x10FFFF)
        {
            _errors.Report(HtmlParseError.CharacterReferenceOutsideUnicodeRange, errorSpan);
            cp = Replacement;
        }
        else if (cp is >= 0xD800 and <= 0xDFFF)
        {
            _errors.Report(HtmlParseError.SurrogateCharacterReference, errorSpan);
            cp = Replacement;
        }
        else
        {
            if ((cp >= 0xFDD0 && cp <= 0xFDEF) || (cp & 0xFFFE) == 0xFFFE)
            {
                _errors.Report(HtmlParseError.NoncharacterCharacterReference, errorSpan);
            }

            if (cp == 0x0D || (cp is (>= 0 and <= 0x1F or >= 0x7F and <= 0x9F) && cp is not (0x09 or 0x0A or 0x0C or 0x20)))
            {
                _errors.Report(HtmlParseError.ControlCharacterReference, errorSpan);
                if (cp is >= 0x80 and <= 0x9F && NumericReplacements[cp - 0x80] != 0)
                {
                    cp = NumericReplacements[cp - 0x80];
                }
            }
        }

        string text = cp < 0x10000 ? CharString((char)cp) : char.ConvertFromUtf32(cp);
        EmitReference(inAttribute, text, ampersandPos, _pos);
    }
}
