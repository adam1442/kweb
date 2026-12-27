using System.Text;

namespace Kweb.Syntax.Html;

internal enum InsertionMode
{
    Initial,
    BeforeHtml,
    BeforeHead,
    InHead,
    InHeadNoscript,
    AfterHead,
    InBody,
    Text,
    InTable,
    InTableText,
    InCaption,
    InColumnGroup,
    InTableBody,
    InRow,
    InCell,
    InTemplate,
    AfterBody,
    InFrameset,
    AfterFrameset,
    AfterAfterBody,
    AfterAfterFrameset,
}

internal enum ScopeKind
{
    Default,
    ListItem,
    Button,
    Table,
}

/// <summary>The WHATWG HTML tree construction algorithm (§13.2.6), scripting flag always off (ADR-0020).</summary>
internal sealed partial class HtmlTreeBuilder
{
    private readonly HtmlTokenizer _tokenizer;
    private readonly HtmlErrorLog _errors;
    private readonly int _sourceLength;
    private readonly HtmlNode _document = new(HtmlSyntaxKind.Document);
    private readonly OpenElementStack _stack = new();
    private readonly List<HtmlNode?> _afe = [];
    private readonly List<InsertionMode> _templateModes = [];
    private readonly List<HtmlToken> _pendingTableText = [];
    private readonly bool _fragment;

    private InsertionMode _mode = InsertionMode.Initial;
    private InsertionMode _originalMode;
    private HtmlNode? _head;
    private HtmlNode? _form;
    private HtmlNode? _context;
    private HtmlNode? _fragmentRoot;
    private bool _framesetOk = true;
    private bool _foster;
    private bool _skipLf;
    private bool _stopped;
    private HtmlQuirksMode _quirks;
    private HtmlToken _token = new() { Kind = HtmlTokenKind.EndOfFile };

    public HtmlTreeBuilder(string source, HtmlErrorLog errors, FragmentContext? context)
    {
        _errors = errors;
        _sourceLength = source.Length;
        _tokenizer = new HtmlTokenizer(source, errors);
        if (context is null)
        {
            return;
        }

        _fragment = true;
        _fragmentRoot = new HtmlNode(HtmlSyntaxKind.Element) { Name = "html", Namespace = HtmlNamespace.Html, Implied = true };
        _document.Append(_fragmentRoot);
        _stack.Add(_fragmentRoot);
        _context = new HtmlNode(HtmlSyntaxKind.Element) { Name = context.LocalName, Namespace = context.Namespace, Implied = true };
        if (context.IsHtmlIntegrationPoint)
        {
            _context.Attributes = [new HtmlAttributeToken { Name = "encoding", Value = "text/html" }];
        }

        if (context.Namespace == HtmlNamespace.Html)
        {
            _tokenizer.State = context.LocalName switch
            {
                "title" or "textarea" => TokenizerState.Rcdata,
                "style" or "xmp" or "iframe" or "noembed" or "noframes" => TokenizerState.Rawtext,
                "script" => TokenizerState.ScriptData,
                "plaintext" => TokenizerState.Plaintext,
                _ => TokenizerState.Data,
            };
            if (context.LocalName == "template")
            {
                _templateModes.Add(InsertionMode.InTemplate);
            }
        }

        ResetInsertionMode();
    }

    public HtmlTokenizer Tokenizer => _tokenizer;

    public HtmlDocumentSyntax Run()
    {
        while (!_stopped)
        {
            HtmlNode? adjusted = AdjustedCurrentNode;
            _tokenizer.AllowCdata = adjusted is not null && adjusted.Namespace != HtmlNamespace.Html;
            HtmlToken token = _tokenizer.Next();
            if (_skipLf)
            {
                _skipLf = false;
                if (token.Kind == HtmlTokenKind.Character && token.Data[0] == '\n')
                {
                    if (token.Data.Length == 1)
                    {
                        continue;
                    }

                    bool clean = token.Span.Length == token.Data.Length;
                    token.Data = token.Data[1..];
                    if (clean)
                    {
                        token.Span = TextSpan.FromBounds(token.Span.Start + 1, token.Span.End);
                    }
                }
            }

            Dispatch(token);
            if (token.Kind == HtmlTokenKind.EndOfFile)
            {
                break;
            }
        }

        if (_fragment)
        {
            return HtmlNode.Freeze(_fragmentRoot!, _sourceLength, HtmlQuirksMode.NoQuirks, isFragment: true);
        }

        return HtmlNode.Freeze(_document, _sourceLength, _quirks, isFragment: false);
    }

    // ---- basic accessors ----

    private HtmlNode CurrentNode => _stack[^1];

    private HtmlNode? AdjustedCurrentNode
    {
        get
        {
            if (_stack.Count == 0)
            {
                return null;
            }

            return _fragment && _stack.Count == 1 && _context is not null ? _context : _stack[^1];
        }
    }

    private void Err(HtmlParseError error) => _errors.Report(error, _token.Span);

    private void Stop() => _stopped = true;

    private static bool IsWhitespaceOnly(HtmlToken t) => t.Kind == HtmlTokenKind.Character && t.CharKind == CharKind.Whitespace;

    // ---- element classification ----

    private static bool IsSpecial(HtmlNode n)
    {
        if (n.Kind != HtmlSyntaxKind.Element)
        {
            return false;
        }

        switch (n.Namespace)
        {
            case HtmlNamespace.Html:
                return n.Name switch
                {
                    "address" or "applet" or "area" or "article" or "aside" or "base" or "basefont" or "bgsound" or "blockquote" or "body" or "br"
                        or "button" or "caption" or "center" or "col" or "colgroup" or "dd" or "details" or "dir" or "div" or "dl" or "dt" or "embed"
                        or "fieldset" or "figcaption" or "figure" or "footer" or "form" or "frame" or "frameset" or "h1" or "h2" or "h3" or "h4"
                        or "h5" or "h6" or "head" or "header" or "hgroup" or "hr" or "html" or "iframe" or "img" or "input" or "keygen" or "li"
                        or "link" or "listing" or "main" or "marquee" or "menu" or "meta" or "nav" or "noembed" or "noframes" or "noscript"
                        or "object" or "ol" or "p" or "param" or "plaintext" or "pre" or "script" or "search" or "section" or "select" or "source"
                        or "style" or "summary" or "table" or "tbody" or "td" or "template" or "textarea" or "tfoot" or "th" or "thead" or "title"
                        or "tr" or "track" or "ul" or "wbr" or "xmp" => true,
                    _ => false,
                };
            case HtmlNamespace.MathMl:
                return n.Name is "mi" or "mo" or "mn" or "ms" or "mtext" or "annotation-xml";
            case HtmlNamespace.Svg:
                return n.Name is "foreignObject" or "desc" or "title";
            default:
                return false;
        }
    }

    private static bool IsFormattingName(string name) =>
        name is "a" or "b" or "big" or "code" or "em" or "font" or "i" or "nobr" or "s" or "small" or "strike" or "strong" or "tt" or "u";

    private static bool IsMathTextIntegrationPoint(HtmlNode n) =>
        n.Namespace == HtmlNamespace.MathMl && n.Name is "mi" or "mo" or "mn" or "ms" or "mtext";

    private static bool IsHtmlIntegrationPoint(HtmlNode n)
    {
        if (n.Namespace == HtmlNamespace.Svg)
        {
            return n.Name is "foreignObject" or "desc" or "title";
        }

        if (n.Namespace == HtmlNamespace.MathMl && n.Name == "annotation-xml" && n.Attributes is not null)
        {
            foreach (HtmlAttributeToken a in n.Attributes)
            {
                if (a.Name == "encoding" && (a.Value.Equals("text/html", StringComparison.OrdinalIgnoreCase) || a.Value.Equals("application/xhtml+xml", StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // ---- dispatcher ----

    private void Dispatch(HtmlToken t)
    {
        _token = t;
        HtmlNode? adjusted = AdjustedCurrentNode;
        bool html = adjusted is null
            || adjusted.Namespace == HtmlNamespace.Html
            || t.Kind == HtmlTokenKind.EndOfFile
            || (IsMathTextIntegrationPoint(adjusted) && ((t.Kind == HtmlTokenKind.StartTag && t.Name is not ("mglyph" or "malignmark")) || t.Kind == HtmlTokenKind.Character))
            || (adjusted.Namespace == HtmlNamespace.MathMl && adjusted.Name == "annotation-xml" && t.Kind == HtmlTokenKind.StartTag && t.Name == "svg")
            || (IsHtmlIntegrationPoint(adjusted) && (t.Kind == HtmlTokenKind.StartTag || t.Kind == HtmlTokenKind.Character));
        if (html)
        {
            ProcessMode(t);
        }
        else
        {
            ProcessForeign(t);
        }

        if (t.Kind == HtmlTokenKind.StartTag && t.SelfClosing && !t.Acknowledged)
        {
            Err(HtmlParseError.NonVoidSelfClosing);
        }
    }

    private void Reprocess(HtmlToken t) => Dispatch(t);

    private void ProcessMode(HtmlToken t)
    {
        switch (_mode)
        {
            case InsertionMode.Initial: InInitial(t); break;
            case InsertionMode.BeforeHtml: InBeforeHtml(t); break;
            case InsertionMode.BeforeHead: InBeforeHead(t); break;
            case InsertionMode.InHead: InHead(t); break;
            case InsertionMode.InHeadNoscript: InHeadNoscript(t); break;
            case InsertionMode.AfterHead: InAfterHead(t); break;
            case InsertionMode.InBody: InBody(t); break;
            case InsertionMode.Text: InText(t); break;
            case InsertionMode.InTable: InTable(t); break;
            case InsertionMode.InTableText: InTableText(t); break;
            case InsertionMode.InCaption: InCaption(t); break;
            case InsertionMode.InColumnGroup: InColumnGroup(t); break;
            case InsertionMode.InTableBody: InTableBody(t); break;
            case InsertionMode.InRow: InRow(t); break;
            case InsertionMode.InCell: InCell(t); break;
            case InsertionMode.InTemplate: InTemplate(t); break;
            case InsertionMode.AfterBody: InAfterBody(t); break;
            case InsertionMode.InFrameset: InFrameset(t); break;
            case InsertionMode.AfterFrameset: InAfterFrameset(t); break;
            case InsertionMode.AfterAfterBody: InAfterAfterBody(t); break;
            case InsertionMode.AfterAfterFrameset: InAfterAfterFrameset(t); break;
            default: Stop(); break;
        }
    }

    // ---- node creation and insertion ----

    private static HtmlNode CreateElement(HtmlToken t, HtmlNamespace ns)
    {
        var node = new HtmlNode(HtmlSyntaxKind.Element)
        {
            Name = t.Name,
            Namespace = ns,
            Attributes = t.Attributes,
            StartTagSpan = t.IsSynthetic ? new TextSpan(t.Span.Start, 0) : t.Span,
            NameSpan = t.NameSpan,
            Implied = t.IsSynthetic,
            SelfClosingSyntax = t.SelfClosing,
            StartToken = t,
        };
        return node;
    }

    private static HtmlNode CloneElement(HtmlNode original)
    {
        return new HtmlNode(HtmlSyntaxKind.Element)
        {
            Name = original.Name,
            Namespace = original.Namespace,
            Attributes = original.Attributes is null ? null : [.. original.Attributes],
            StartTagSpan = original.StartTagSpan,
            NameSpan = original.NameSpan,
            Implied = true,
            SelfClosingSyntax = original.SelfClosingSyntax,
            StartToken = original.StartToken,
        };
    }

    private (HtmlNode Parent, HtmlNode? Before) AppropriatePlace(HtmlNode? overrideTarget = null)
    {
        HtmlNode target = overrideTarget ?? CurrentNode;
        if (_foster && target.Namespace == HtmlNamespace.Html && target.Name is "table" or "tbody" or "tfoot" or "thead" or "tr")
        {
            Err(HtmlParseError.FosterParenting);
            int lastTemplate = _stack.FindLastIndex(static n => n.IsHtml("template"));
            int lastTable = _stack.FindLastIndex(static n => n.IsHtml("table"));
            if (lastTemplate >= 0 && (lastTable < 0 || lastTemplate > lastTable))
            {
                return (_stack[lastTemplate], null);
            }

            if (lastTable < 0)
            {
                return (_stack[0], null);
            }

            HtmlNode table = _stack[lastTable];
            if (table.Parent is not null)
            {
                return (table.Parent, table);
            }

            return (_stack[lastTable - 1], null);
        }

        return (target, null);
    }

    private HtmlNode InsertElement(HtmlToken t, HtmlNamespace ns = HtmlNamespace.Html)
    {
        HtmlNode node = CreateElement(t, ns);
        (HtmlNode parent, HtmlNode? before) = AppropriatePlace();
        if (!(parent.Kind == HtmlSyntaxKind.Document && parent.HasElementChild()))
        {
            parent.InsertBefore(node, before);
        }

        _stack.Add(node);
        return node;
    }

    private HtmlNode InsertSynthetic(string name) => InsertElement(HtmlToken.Synthetic(HtmlTokenKind.StartTag, name, _token.Span.Start));

    private void InsertText(string text, TextSpan span)
    {
        (HtmlNode parent, HtmlNode? before) = AppropriatePlace();
        if (parent.Kind == HtmlSyntaxKind.Document)
        {
            return;
        }

        HtmlNode? previous = null;
        if (parent.Children is { Count: > 0 } siblings)
        {
            if (before is null)
            {
                previous = siblings[^1];
            }
            else
            {
                int index = siblings.LastIndexOf(before);
                previous = index > 0 ? siblings[index - 1] : null;
            }
        }

        if (previous is { Kind: HtmlSyntaxKind.Text })
        {
            previous.Text ??= new StringBuilder(previous.TextValue);
            previous.Text.Append(text);
            previous.LeafSpan = TextSpan.FromBounds(Math.Min(previous.LeafSpan.Start, span.Start), Math.Max(previous.LeafSpan.End, span.End));
            return;
        }

        var node = new HtmlNode(HtmlSyntaxKind.Text) { TextValue = text, LeafSpan = span };
        parent.InsertBefore(node, before);
    }

    private void InsertCharacters(HtmlToken t) => InsertText(t.Data, t.Span);

    private void InsertLeaf(HtmlToken t, HtmlNode? target)
    {
        HtmlNode node = t.Kind == HtmlTokenKind.Comment
            ? new HtmlNode(HtmlSyntaxKind.Comment) { Data = t.Data, LeafSpan = t.Span }
            : new HtmlNode(HtmlSyntaxKind.ProcessingInstruction) { Name = t.Name, Data = t.Data, LeafSpan = t.Span };
        if (target is not null)
        {
            target.Append(node);
            return;
        }

        (HtmlNode parent, HtmlNode? before) = AppropriatePlace();
        parent.InsertBefore(node, before);
    }

    private void InsertComment(HtmlToken t, HtmlNode? target = null) => InsertLeaf(t, target);

    // ---- stack of open elements ----

    private HtmlNode Pop() => PopNode();

    private HtmlNode PopNode()
    {
        HtmlNode n = _stack[^1];
        _stack.RemoveAt(_stack.Count - 1);
        return n;
    }

    private bool StackContains(HtmlNode n) => _stack.Contains(n);

    private bool HasHtmlOnStack(string name)
    {
        if (_stack.HtmlCount(name) == 0)
        {
            return false;
        }

        for (int i = _stack.Count - 1; i >= 0; i--)
        {
            if (_stack[i].IsHtml(name))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsScopeBoundary(HtmlNode n, ScopeKind kind)
    {
        if (n.Namespace == HtmlNamespace.Html)
        {
            if (kind == ScopeKind.Table)
            {
                return n.Name is "html" or "table" or "template";
            }

            if (n.Name is "applet" or "caption" or "html" or "table" or "td" or "th" or "marquee" or "object" or "template")
            {
                return true;
            }

            return (kind == ScopeKind.ListItem && n.Name is "ol" or "ul") || (kind == ScopeKind.Button && n.Name == "button");
        }

        if (kind == ScopeKind.Table)
        {
            return false;
        }

        return n.Namespace == HtmlNamespace.MathMl
            ? n.Name is "mi" or "mo" or "mn" or "ms" or "mtext" or "annotation-xml"
            : n.Namespace == HtmlNamespace.Svg && n.Name is "foreignObject" or "desc" or "title";
    }

    private bool InScope(string name, ScopeKind kind = ScopeKind.Default)
    {
        if (_stack.HtmlCount(name) == 0)
        {
            return false;
        }

        for (int i = _stack.Count - 1; i >= 0; i--)
        {
            HtmlNode n = _stack[i];
            if (n.IsHtml(name))
            {
                return true;
            }

            if (IsScopeBoundary(n, kind))
            {
                return false;
            }
        }

        return false;
    }

    private bool NodeInScope(HtmlNode target)
    {
        if (target.Kind == HtmlSyntaxKind.Element && target.Namespace == HtmlNamespace.Html && target.Name is not null && _stack.HtmlCount(target.Name) == 0)
        {
            return false;
        }

        for (int i = _stack.Count - 1; i >= 0; i--)
        {
            HtmlNode n = _stack[i];
            if (n == target)
            {
                return true;
            }

            if (IsScopeBoundary(n, ScopeKind.Default))
            {
                return false;
            }
        }

        return false;
    }

    private bool HeadingInScope()
    {
        if (_stack.HtmlCount("h1") + _stack.HtmlCount("h2") + _stack.HtmlCount("h3") + _stack.HtmlCount("h4") + _stack.HtmlCount("h5") + _stack.HtmlCount("h6") == 0)
        {
            return false;
        }

        for (int i = _stack.Count - 1; i >= 0; i--)
        {
            HtmlNode n = _stack[i];
            if (n.Namespace == HtmlNamespace.Html && n.Name is "h1" or "h2" or "h3" or "h4" or "h5" or "h6")
            {
                return true;
            }

            if (IsScopeBoundary(n, ScopeKind.Default))
            {
                return false;
            }
        }

        return false;
    }

    private bool InTableScopeAny(params string[] names)
    {
        bool any = false;
        foreach (string name in names)
        {
            any |= _stack.HtmlCount(name) > 0;
        }

        if (!any)
        {
            return false;
        }

        for (int i = _stack.Count - 1; i >= 0; i--)
        {
            HtmlNode n = _stack[i];
            if (n.Namespace == HtmlNamespace.Html && Array.IndexOf(names, n.Name) >= 0)
            {
                return true;
            }

            if (IsScopeBoundary(n, ScopeKind.Table))
            {
                return false;
            }
        }

        return false;
    }

    private bool CurrentIs(string name) => _stack.Count > 0 && CurrentNode.IsHtml(name);

    private void GenerateImpliedEndTags(string? except = null, bool thorough = false)
    {
        while (_stack.Count > 0)
        {
            HtmlNode n = CurrentNode;
            if (n.Namespace != HtmlNamespace.Html || n.Name == except)
            {
                return;
            }

            bool implied = n.Name is "dd" or "dt" or "li" or "optgroup" or "option" or "p" or "rb" or "rp" or "rt" or "rtc"
                || (thorough && n.Name is "caption" or "colgroup" or "tbody" or "td" or "tfoot" or "th" or "thead" or "tr");
            if (!implied)
            {
                return;
            }

            Pop();
        }
    }

    private void PopUntilName(string name, HtmlToken? endTag)
    {
        while (_stack.Count > 0)
        {
            HtmlNode n = Pop();
            if (n.IsHtml(name))
            {
                if (endTag is not null)
                {
                    n.EndTagSpan = endTag.Span;
                }

                return;
            }
        }
    }

    private void PopUntilHeading(HtmlToken endTag)
    {
        while (_stack.Count > 0)
        {
            HtmlNode n = Pop();
            if (n.Namespace == HtmlNamespace.Html && n.Name is "h1" or "h2" or "h3" or "h4" or "h5" or "h6")
            {
                n.EndTagSpan = endTag.Span;
                return;
            }
        }
    }

    private void PopUntilNode(HtmlNode target, HtmlToken? endTag)
    {
        while (_stack.Count > 0)
        {
            HtmlNode n = Pop();
            if (n == target)
            {
                if (endTag is not null)
                {
                    n.EndTagSpan = endTag.Span;
                }

                return;
            }
        }
    }

    private void ClosePElement(HtmlToken? endTag)
    {
        GenerateImpliedEndTags("p");
        if (!CurrentIs("p"))
        {
            Err(HtmlParseError.UnclosedElement);
        }

        PopUntilName("p", endTag);
    }

    private void ClosePIfInButtonScope()
    {
        if (InScope("p", ScopeKind.Button))
        {
            ClosePElement(null);
        }
    }

    private void ClearStackBackTo(string a, string? b = null, string? c = null)
    {
        while (_stack.Count > 1)
        {
            HtmlNode n = CurrentNode;
            if (n.Namespace == HtmlNamespace.Html && (n.Name == a || n.Name == b || n.Name == c || n.Name is "template" or "html"))
            {
                return;
            }

            Pop();
        }
    }

    // ---- list of active formatting elements ----

    private void PushFormatting(HtmlNode node)
    {
        int matches = 0;
        int first = -1;
        for (int i = _afe.Count - 1; i >= 0; i--)
        {
            HtmlNode? e = _afe[i];
            if (e is null)
            {
                break;
            }

            if (e.Name == node.Name && e.Namespace == node.Namespace && SameAttributes(e, node))
            {
                matches++;
                first = i;
                if (matches == 3)
                {
                    break;
                }
            }
        }

        if (matches >= 3)
        {
            _afe.RemoveAt(first);
        }

        _afe.Add(node);
    }

    private static bool SameAttributes(HtmlNode a, HtmlNode b)
    {
        int ac = a.Attributes?.Count ?? 0;
        int bc = b.Attributes?.Count ?? 0;
        if (ac != bc)
        {
            return false;
        }

        if (ac == 0)
        {
            return true;
        }

        foreach (HtmlAttributeToken x in a.Attributes!)
        {
            bool found = false;
            foreach (HtmlAttributeToken y in b.Attributes!)
            {
                if (x.Name == y.Name && x.Prefix == y.Prefix && x.Value == y.Value)
                {
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                return false;
            }
        }

        return true;
    }

    private void ReconstructFormatting()
    {
        if (_afe.Count == 0)
        {
            return;
        }

        HtmlNode? last = _afe[^1];
        if (last is null || StackContains(last))
        {
            return;
        }

        int i = _afe.Count - 1;
        while (i > 0)
        {
            i--;
            HtmlNode? entry = _afe[i];
            if (entry is null || StackContains(entry))
            {
                i++;
                break;
            }
        }

        for (; i < _afe.Count; i++)
        {
            HtmlNode entry = _afe[i]!;
            HtmlNode clone = CloneElement(entry);
            (HtmlNode parent, HtmlNode? before) = AppropriatePlace();
            if (!(parent.Kind == HtmlSyntaxKind.Document && parent.HasElementChild()))
            {
                parent.InsertBefore(clone, before);
            }

            _stack.Add(clone);
            _afe[i] = clone;
        }
    }

    private void ClearFormattingToMarker()
    {
        while (_afe.Count > 0)
        {
            HtmlNode? e = _afe[^1];
            _afe.RemoveAt(_afe.Count - 1);
            if (e is null)
            {
                return;
            }
        }
    }

    // ---- insertion mode reset ----

    private void ResetInsertionMode()
    {
        bool last = false;
        int index = _stack.Count - 1;
        HtmlNode node = _stack[index];
        while (true)
        {
            if (index == 0)
            {
                last = true;
                if (_fragment && _context is not null)
                {
                    node = _context;
                }
            }

            if (node.Namespace == HtmlNamespace.Html)
            {
                switch (node.Name)
                {
                    case "td" or "th" when !last:
                        _mode = InsertionMode.InCell;
                        return;
                    case "tr":
                        _mode = InsertionMode.InRow;
                        return;
                    case "tbody" or "thead" or "tfoot":
                        _mode = InsertionMode.InTableBody;
                        return;
                    case "caption":
                        _mode = InsertionMode.InCaption;
                        return;
                    case "colgroup":
                        _mode = InsertionMode.InColumnGroup;
                        return;
                    case "table":
                        _mode = InsertionMode.InTable;
                        return;
                    case "template":
                        _mode = _templateModes.Count > 0 ? _templateModes[^1] : InsertionMode.InTemplate;
                        return;
                    case "head" when !last:
                        _mode = InsertionMode.InHead;
                        return;
                    case "body":
                        _mode = InsertionMode.InBody;
                        return;
                    case "frameset":
                        _mode = InsertionMode.InFrameset;
                        return;
                    case "html":
                        _mode = _head is null ? InsertionMode.BeforeHead : InsertionMode.AfterHead;
                        return;
                }
            }

            if (last)
            {
                _mode = InsertionMode.InBody;
                return;
            }

            index--;
            node = _stack[index];
        }
    }

    // ---- generic element parsing algorithms ----

    private void GenericRawText(HtmlToken t)
    {
        InsertElement(t);
        _tokenizer.State = TokenizerState.Rawtext;
        _originalMode = _mode;
        _mode = InsertionMode.Text;
    }

    private void GenericRcdata(HtmlToken t)
    {
        InsertElement(t);
        _tokenizer.State = TokenizerState.Rcdata;
        _originalMode = _mode;
        _mode = InsertionMode.Text;
    }

    private static string AsciiLower(string s) =>
        string.Create(s.Length, s, static (span, source) =>
        {
            for (int i = 0; i < span.Length; i++)
            {
                char c = source[i];
                span[i] = c is >= 'A' and <= 'Z' ? (char)(c + 0x20) : c;
            }
        });

    // ---- quirks mode ----

    private static HtmlQuirksMode ComputeQuirks(HtmlToken d)
    {
        string? pub = d.PublicId is null ? null : AsciiLower(d.PublicId);
        string? sys = d.SystemId is null ? null : AsciiLower(d.SystemId);
        if (d.ForceQuirks || d.Name != "html")
        {
            return HtmlQuirksMode.Quirks;
        }

        if (pub is not null && Array.IndexOf(HtmlQuirks.QuirksPublicIdEquals, pub) >= 0)
        {
            return HtmlQuirksMode.Quirks;
        }

        if (sys is not null && Array.IndexOf(HtmlQuirks.QuirksSystemIdEquals, sys) >= 0)
        {
            return HtmlQuirksMode.Quirks;
        }

        if (pub is not null)
        {
            if (StartsWithAny(pub, HtmlQuirks.QuirksPublicIdPrefixes))
            {
                return HtmlQuirksMode.Quirks;
            }

            if (string.IsNullOrEmpty(sys) && StartsWithAny(pub, HtmlQuirks.QuirksPublicIdPrefixesWhenSystemMissingOrEmpty))
            {
                return HtmlQuirksMode.Quirks;
            }

            if (StartsWithAny(pub, HtmlQuirks.LimitedPublicIdPrefixes))
            {
                return HtmlQuirksMode.LimitedQuirks;
            }

            if (!string.IsNullOrEmpty(sys) && StartsWithAny(pub, HtmlQuirks.LimitedPublicIdPrefixesWhenSystemPresent))
            {
                return HtmlQuirksMode.LimitedQuirks;
            }
        }

        return HtmlQuirksMode.NoQuirks;
    }

    private static bool StartsWithAny(string value, string[] prefixes)
    {
        foreach (string p in prefixes)
        {
            if (value.StartsWith(p, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    // ---- adoption agency ----

    private void AdoptionAgency(HtmlToken t)
    {
        string subject = t.Name;
        HtmlNode cur = CurrentNode;
        if (cur.IsHtml(subject) && _afe.LastIndexOf(cur) < 0)
        {
            Pop();
            cur.EndTagSpan = t.Span;
            return;
        }

        for (int outer = 0; outer < 8; outer++)
        {
            int feIndex = -1;
            for (int i = _afe.Count - 1; i >= 0; i--)
            {
                HtmlNode? e = _afe[i];
                if (e is null)
                {
                    break;
                }

                if (e.IsHtml(subject))
                {
                    feIndex = i;
                    break;
                }
            }

            if (feIndex < 0)
            {
                AnyOtherEndTag(t);
                return;
            }

            HtmlNode fe = _afe[feIndex]!;
            int stackIndex = _stack.LastIndexOf(fe);
            if (stackIndex < 0)
            {
                Err(HtmlParseError.MisnestedTag);
                _afe.RemoveAt(feIndex);
                return;
            }

            if (!NodeInScope(fe))
            {
                Err(HtmlParseError.MisnestedTag);
                return;
            }

            if (fe != CurrentNode)
            {
                Err(HtmlParseError.MisnestedTag);
            }

            HtmlNode? furthest = null;
            for (int i = stackIndex + 1; i < _stack.Count; i++)
            {
                if (IsSpecial(_stack[i]))
                {
                    furthest = _stack[i];
                    break;
                }
            }

            if (furthest is null)
            {
                PopUntilNode(fe, null);
                fe.EndTagSpan = t.Span;
                _afe.Remove(fe);
                return;
            }

            HtmlNode commonAncestor = _stack[stackIndex - 1];
            int bookmark = feIndex;
            HtmlNode node = furthest;
            HtmlNode lastNode = furthest;
            int nodeIndex = _stack.LastIndexOf(furthest);
            int inner = 0;
            while (true)
            {
                inner++;
                nodeIndex--;
                node = _stack[nodeIndex];
                if (node == fe)
                {
                    break;
                }

                int afeIndex = _afe.LastIndexOf(node);
                if (inner > 3 && afeIndex >= 0)
                {
                    _afe.RemoveAt(afeIndex);
                    if (afeIndex < bookmark)
                    {
                        bookmark--;
                    }

                    afeIndex = -1;
                }

                if (afeIndex < 0)
                {
                    _stack.RemoveAt(nodeIndex);
                    continue;
                }

                HtmlNode created = CloneElement(node);
                _afe[afeIndex] = created;
                _stack[nodeIndex] = created;
                node = created;
                if (lastNode == furthest)
                {
                    bookmark = afeIndex + 1;
                }

                lastNode.Detach();
                node.Append(lastNode);
                lastNode = node;
            }

            (HtmlNode target, HtmlNode? before) = AppropriatePlace(commonAncestor);
            lastNode.Detach();
            if (!(target.Kind == HtmlSyntaxKind.Document && target.HasElementChild()))
            {
                target.InsertBefore(lastNode, before);
            }

            HtmlNode newElement = CloneElement(fe);
            if (furthest.Children is { Count: > 0 } moving)
            {
                foreach (HtmlNode child in moving)
                {
                    child.Parent = newElement;
                }

                (newElement.Children ??= []).AddRange(moving);
                moving.Clear();
            }

            furthest.Append(newElement);
            int removedAt = _afe.IndexOf(fe);
            _afe.RemoveAt(removedAt);
            if (removedAt < bookmark)
            {
                bookmark--;
            }

            _afe.Insert(Math.Min(bookmark, _afe.Count), newElement);
            fe.EndTagSpan = t.Span;
            _stack.RemoveAt(_stack.LastIndexOf(fe));
            _stack.Insert(_stack.LastIndexOf(furthest) + 1, newElement);
        }
    }

    private void AnyOtherEndTag(HtmlToken t)
    {
        if (_stack.HtmlCount(t.Name) == 0)
        {
            // No element with this name is open, so the walk below could only end at a special element.
            Err(HtmlParseError.UnexpectedEndTag);
            return;
        }

        for (int i = _stack.Count - 1; i >= 0; i--)
        {
            HtmlNode node = _stack[i];
            if (node.IsHtml(t.Name))
            {
                GenerateImpliedEndTags(t.Name);
                if (node != CurrentNode)
                {
                    Err(HtmlParseError.UnclosedElement);
                }

                PopUntilNode(node, t);
                return;
            }

            if (IsSpecial(node))
            {
                Err(HtmlParseError.UnexpectedEndTag);
                return;
            }
        }
    }

    // ---- foreign content ----

    private void ProcessForeign(HtmlToken t)
    {
        switch (t.Kind)
        {
            case HtmlTokenKind.Character:
                if (t.CharKind == CharKind.Null)
                {
                    Err(HtmlParseError.UnexpectedCharacter);
                    InsertText(new string('\uFFFD', t.Data.Length), t.Span);
                }
                else
                {
                    InsertCharacters(t);
                    if (t.CharKind == CharKind.Other)
                    {
                        _framesetOk = false;
                    }
                }

                return;
            case HtmlTokenKind.Comment:
            case HtmlTokenKind.ProcessingInstruction:
                InsertComment(t);
                return;
            case HtmlTokenKind.Doctype:
                Err(HtmlParseError.UnexpectedDoctype);
                return;
            case HtmlTokenKind.StartTag:
                ForeignStartTag(t);
                return;
            case HtmlTokenKind.EndTag:
                ForeignEndTag(t);
                return;
            default:
                ProcessMode(t);
                return;
        }
    }

    private void ForeignStartTag(HtmlToken t)
    {
        bool breakout = t.Name is "b" or "big" or "blockquote" or "body" or "br" or "center" or "code" or "dd" or "div" or "dl" or "dt" or "em" or "embed"
            or "h1" or "h2" or "h3" or "h4" or "h5" or "h6" or "head" or "hr" or "i" or "img" or "li" or "listing" or "menu" or "meta" or "nobr" or "ol"
            or "p" or "pre" or "ruby" or "s" or "small" or "span" or "strong" or "strike" or "sub" or "sup" or "table" or "tt" or "u" or "ul" or "var"
            || (t.Name == "font" && (t.FindAttribute("color") is not null || t.FindAttribute("face") is not null || t.FindAttribute("size") is not null));
        if (breakout)
        {
            Err(HtmlParseError.UnexpectedElementInForeignContent);
            while (_stack.Count > 1)
            {
                HtmlNode n = CurrentNode;
                if (n.Namespace == HtmlNamespace.Html || IsMathTextIntegrationPoint(n) || IsHtmlIntegrationPoint(n))
                {
                    break;
                }

                Pop();
            }

            ProcessMode(t);
            return;
        }

        HtmlNode adjusted = AdjustedCurrentNode!;
        HtmlNamespace ns = adjusted.Namespace;
        if (ns == HtmlNamespace.Svg)
        {
            t.Name = HtmlForeignTables.AdjustSvgTagName(t.Name);
        }

        HtmlForeignTables.AdjustAttributes(t.Attributes, ns);
        InsertElement(t, ns);
        if (t.SelfClosing)
        {
            t.Acknowledged = true;
            Pop();
        }
    }

    private void ForeignEndTag(HtmlToken t)
    {
        if (t.Name is "br" or "p")
        {
            Err(HtmlParseError.UnexpectedElementInForeignContent);
            while (_stack.Count > 1)
            {
                HtmlNode current = CurrentNode;
                if (current.Namespace == HtmlNamespace.Html || IsMathTextIntegrationPoint(current) || IsHtmlIntegrationPoint(current))
                {
                    break;
                }

                Pop();
            }

            ProcessMode(t);
            return;
        }

        int i = _stack.Count - 1;
        HtmlNode node = _stack[i];
        if (!string.Equals(node.Name, t.Name, StringComparison.OrdinalIgnoreCase))
        {
            Err(HtmlParseError.UnexpectedEndTag);
        }

        while (true)
        {
            if (node.IsHtml("template") && t.Name == "template")
            {
                InHead(t);
                return;
            }

            if (i == 0)
            {
                return;
            }

            if (string.Equals(node.Name, t.Name, StringComparison.OrdinalIgnoreCase))
            {
                PopUntilNode(node, t);
                return;
            }

            i--;
            node = _stack[i];
            if (node.Namespace == HtmlNamespace.Html)
            {
                break;
            }
        }

        ProcessMode(t);
    }
}
