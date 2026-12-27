namespace Kweb.Syntax.Html;

internal sealed partial class HtmlTreeBuilder
{
    private static void MergeAttributes(HtmlNode target, HtmlToken t)
    {
        if (t.Attributes is null)
        {
            return;
        }

        foreach (HtmlAttributeToken a in t.Attributes)
        {
            bool exists = false;
            if (target.Attributes is not null)
            {
                foreach (HtmlAttributeToken e in target.Attributes)
                {
                    if (e.Name == a.Name && e.Prefix == a.Prefix)
                    {
                        exists = true;
                        break;
                    }
                }
            }

            if (!exists)
            {
                target.Attributes = target.Attributes is null ? [a] : [.. target.Attributes, a];
            }
        }
    }

    private void InsertVoid(HtmlToken t)
    {
        InsertElement(t);
        Pop();
        t.Acknowledged = true;
    }

    // ---- initial / before html / before head ----

    private void InInitial(HtmlToken t)
    {
        switch (t.Kind)
        {
            case HtmlTokenKind.Character when t.CharKind == CharKind.Whitespace:
                return;
            case HtmlTokenKind.Comment:
            case HtmlTokenKind.ProcessingInstruction:
                InsertComment(t, _document);
                return;
            case HtmlTokenKind.Doctype:
                if (t.Name != "html" || t.PublicId is not null || (t.SystemId is not null && t.SystemId != "about:legacy-compat"))
                {
                    Err(HtmlParseError.UnexpectedDoctype);
                }

                _document.Append(new HtmlNode(HtmlSyntaxKind.Doctype)
                {
                    Name = t.Name,
                    PublicId = t.PublicId,
                    SystemId = t.SystemId,
                    ForceQuirks = t.ForceQuirks,
                    LeafSpan = t.Span,
                });
                _quirks = ComputeQuirks(t);
                _mode = InsertionMode.BeforeHtml;
                return;
            default:
                Err(HtmlParseError.MissingDoctype);
                _quirks = HtmlQuirksMode.Quirks;
                _mode = InsertionMode.BeforeHtml;
                Reprocess(t);
                return;
        }
    }

    private void InBeforeHtml(HtmlToken t)
    {
        switch (t.Kind)
        {
            case HtmlTokenKind.Doctype:
                Err(HtmlParseError.UnexpectedDoctype);
                return;
            case HtmlTokenKind.Comment:
            case HtmlTokenKind.ProcessingInstruction:
                InsertComment(t, _document);
                return;
            case HtmlTokenKind.Character when t.CharKind == CharKind.Whitespace:
                return;
            case HtmlTokenKind.StartTag when t.Name == "html":
            {
                HtmlNode html = CreateElement(t, HtmlNamespace.Html);
                _document.Append(html);
                _stack.Add(html);
                _mode = InsertionMode.BeforeHead;
                return;
            }

            case HtmlTokenKind.EndTag when t.Name is not ("head" or "body" or "html" or "br"):
                Err(HtmlParseError.UnexpectedEndTag);
                return;
            default:
            {
                HtmlNode html = CreateElement(HtmlToken.Synthetic(HtmlTokenKind.StartTag, "html", t.Span.Start), HtmlNamespace.Html);
                _document.Append(html);
                _stack.Add(html);
                _mode = InsertionMode.BeforeHead;
                Reprocess(t);
                return;
            }
        }
    }

    private void InBeforeHead(HtmlToken t)
    {
        switch (t.Kind)
        {
            case HtmlTokenKind.Character when t.CharKind == CharKind.Whitespace:
                return;
            case HtmlTokenKind.Comment:
            case HtmlTokenKind.ProcessingInstruction:
                InsertComment(t);
                return;
            case HtmlTokenKind.Doctype:
                Err(HtmlParseError.UnexpectedDoctype);
                return;
            case HtmlTokenKind.StartTag when t.Name == "html":
                InBody(t);
                return;
            case HtmlTokenKind.StartTag when t.Name == "head":
                _head = InsertElement(t);
                _mode = InsertionMode.InHead;
                return;
            case HtmlTokenKind.EndTag when t.Name is not ("head" or "body" or "html" or "br"):
                Err(HtmlParseError.UnexpectedEndTag);
                return;
            default:
                _head = InsertSynthetic("head");
                _mode = InsertionMode.InHead;
                Reprocess(t);
                return;
        }
    }

    // ---- head ----

    private void InHead(HtmlToken t)
    {
        switch (t.Kind)
        {
            case HtmlTokenKind.Character when t.CharKind == CharKind.Whitespace:
                InsertCharacters(t);
                return;
            case HtmlTokenKind.Comment:
            case HtmlTokenKind.ProcessingInstruction:
                InsertComment(t);
                return;
            case HtmlTokenKind.Doctype:
                Err(HtmlParseError.UnexpectedDoctype);
                return;
            case HtmlTokenKind.StartTag:
                switch (t.Name)
                {
                    case "html":
                        InBody(t);
                        return;
                    case "base" or "basefont" or "bgsound" or "link" or "meta":
                        InsertVoid(t);
                        return;
                    case "title":
                        GenericRcdata(t);
                        return;
                    case "noscript":
                        InsertElement(t);
                        _mode = InsertionMode.InHeadNoscript;
                        return;
                    case "noframes" or "style":
                        GenericRawText(t);
                        return;
                    case "script":
                        InsertElement(t);
                        _tokenizer.State = TokenizerState.ScriptData;
                        _originalMode = _mode;
                        _mode = InsertionMode.Text;
                        return;
                    case "template":
                        InsertElement(t);
                        _afe.Add(null);
                        _framesetOk = false;
                        _mode = InsertionMode.InTemplate;
                        _templateModes.Add(InsertionMode.InTemplate);
                        return;
                    case "head":
                        Err(HtmlParseError.UnexpectedStartTag);
                        return;
                }

                break;
            case HtmlTokenKind.EndTag:
                switch (t.Name)
                {
                    case "head":
                        Pop().EndTagSpan = t.Span;
                        _mode = InsertionMode.AfterHead;
                        return;
                    case "body" or "html" or "br":
                        break;
                    case "template":
                        if (!HasHtmlOnStack("template"))
                        {
                            Err(HtmlParseError.UnexpectedEndTag);
                            return;
                        }

                        GenerateImpliedEndTags(null, thorough: true);
                        if (!CurrentIs("template"))
                        {
                            Err(HtmlParseError.UnclosedElement);
                        }

                        PopUntilName("template", t);
                        ClearFormattingToMarker();
                        if (_templateModes.Count > 0)
                        {
                            _templateModes.RemoveAt(_templateModes.Count - 1);
                        }

                        ResetInsertionMode();
                        return;
                    default:
                        Err(HtmlParseError.UnexpectedEndTag);
                        return;
                }

                break;
        }

        // Anything else.
        if (_stack.Count > 1)
        {
            Pop();
        }

        _mode = InsertionMode.AfterHead;
        Reprocess(t);
    }

    private void InHeadNoscript(HtmlToken t)
    {
        switch (t.Kind)
        {
            case HtmlTokenKind.Doctype:
                Err(HtmlParseError.UnexpectedDoctype);
                return;
            case HtmlTokenKind.StartTag when t.Name == "html":
                InBody(t);
                return;
            case HtmlTokenKind.EndTag when t.Name == "noscript":
                Pop().EndTagSpan = t.Span;
                _mode = InsertionMode.InHead;
                return;
            case HtmlTokenKind.Character when t.CharKind == CharKind.Whitespace:
            case HtmlTokenKind.Comment:
            case HtmlTokenKind.ProcessingInstruction:
                InHead(t);
                return;
            case HtmlTokenKind.StartTag when t.Name is "basefont" or "bgsound" or "link" or "meta" or "noframes" or "style":
                InHead(t);
                return;
            case HtmlTokenKind.StartTag when t.Name is "head" or "noscript":
                Err(HtmlParseError.UnexpectedStartTag);
                return;
            case HtmlTokenKind.EndTag when t.Name != "br":
                Err(HtmlParseError.UnexpectedEndTag);
                return;
            default:
                Err(t.Kind == HtmlTokenKind.Character ? HtmlParseError.UnexpectedCharacter : HtmlParseError.UnexpectedStartTag);
                Pop();
                _mode = InsertionMode.InHead;
                Reprocess(t);
                return;
        }
    }

    private void InAfterHead(HtmlToken t)
    {
        switch (t.Kind)
        {
            case HtmlTokenKind.Character when t.CharKind == CharKind.Whitespace:
                InsertCharacters(t);
                return;
            case HtmlTokenKind.Comment:
            case HtmlTokenKind.ProcessingInstruction:
                InsertComment(t);
                return;
            case HtmlTokenKind.Doctype:
                Err(HtmlParseError.UnexpectedDoctype);
                return;
            case HtmlTokenKind.StartTag:
                switch (t.Name)
                {
                    case "html":
                        InBody(t);
                        return;
                    case "body":
                        InsertElement(t);
                        _framesetOk = false;
                        _mode = InsertionMode.InBody;
                        return;
                    case "frameset":
                        InsertElement(t);
                        _mode = InsertionMode.InFrameset;
                        return;
                    case "base" or "basefont" or "bgsound" or "link" or "meta" or "noframes" or "script" or "style" or "template" or "title":
                        Err(HtmlParseError.UnexpectedStartTag);
                        if (_head is not null)
                        {
                            _stack.Add(_head);
                            InHead(t);
                            int index = _stack.LastIndexOf(_head);
                            if (index >= 0)
                            {
                                _stack.RemoveAt(index);
                            }
                        }

                        return;
                    case "head":
                        Err(HtmlParseError.UnexpectedStartTag);
                        return;
                }

                break;
            case HtmlTokenKind.EndTag:
                switch (t.Name)
                {
                    case "template":
                        InHead(t);
                        return;
                    case "body" or "html" or "br":
                        break;
                    default:
                        Err(HtmlParseError.UnexpectedEndTag);
                        return;
                }

                break;
        }

        InsertSynthetic("body");
        _mode = InsertionMode.InBody;
        Reprocess(t);
    }

    // ---- text ----

    private void InText(HtmlToken t)
    {
        switch (t.Kind)
        {
            case HtmlTokenKind.Character:
                InsertCharacters(t);
                return;
            case HtmlTokenKind.EndOfFile:
                Err(HtmlParseError.UnexpectedEof);
                Pop();
                _mode = _originalMode;
                Reprocess(t);
                return;
            default:
                if (t.Kind == HtmlTokenKind.EndTag)
                {
                    Pop().EndTagSpan = t.Span;
                }
                else
                {
                    Pop();
                }

                _mode = _originalMode;
                return;
        }
    }

    // ---- in body ----

    private void InBody(HtmlToken t)
    {
        switch (t.Kind)
        {
            case HtmlTokenKind.Character:
                if (t.CharKind == CharKind.Null)
                {
                    Err(HtmlParseError.UnexpectedCharacter);
                    return;
                }

                ReconstructFormatting();
                InsertCharacters(t);
                if (t.CharKind == CharKind.Other)
                {
                    _framesetOk = false;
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
                BodyStartTag(t);
                return;
            case HtmlTokenKind.EndTag:
                BodyEndTag(t);
                return;
            default:
                if (_templateModes.Count > 0)
                {
                    InTemplate(t);
                    return;
                }

                foreach (HtmlNode n in _stack)
                {
                    if (!(n.Namespace == HtmlNamespace.Html && n.Name is "dd" or "dt" or "li" or "optgroup" or "option" or "p" or "rb" or "rp" or "rt" or "rtc" or "tbody" or "td" or "tfoot" or "th" or "thead" or "tr" or "body" or "html"))
                    {
                        Err(HtmlParseError.UnexpectedEof);
                        break;
                    }
                }

                Stop();
                return;
        }
    }

    private void BodyStartTag(HtmlToken t)
    {
        switch (t.Name)
        {
            case "html":
                Err(HtmlParseError.UnexpectedStartTag);
                if (!HasHtmlOnStack("template"))
                {
                    MergeAttributes(_stack[0], t);
                }

                return;
            case "base" or "basefont" or "bgsound" or "link" or "meta" or "noframes" or "script" or "style" or "template" or "title":
                InHead(t);
                return;
            case "body":
                Err(HtmlParseError.UnexpectedStartTag);
                if (_stack.Count == 1 || !_stack[1].IsHtml("body") || HasHtmlOnStack("template"))
                {
                    return;
                }

                _framesetOk = false;
                MergeAttributes(_stack[1], t);
                return;
            case "frameset":
                Err(HtmlParseError.UnexpectedStartTag);
                if (_stack.Count == 1 || !_stack[1].IsHtml("body") || !_framesetOk)
                {
                    return;
                }

                _stack[1].Detach();
                while (_stack.Count > 1)
                {
                    Pop();
                }

                InsertElement(t);
                _mode = InsertionMode.InFrameset;
                return;
            case "address" or "article" or "aside" or "blockquote" or "center" or "details" or "dialog" or "dir" or "div" or "dl" or "fieldset"
                or "figcaption" or "figure" or "footer" or "header" or "hgroup" or "main" or "menu" or "nav" or "ol" or "p" or "search" or "section"
                or "summary" or "ul":
                ClosePIfInButtonScope();
                InsertElement(t);
                return;
            case "h1" or "h2" or "h3" or "h4" or "h5" or "h6":
                ClosePIfInButtonScope();
                if (CurrentNode.Namespace == HtmlNamespace.Html && CurrentNode.Name is "h1" or "h2" or "h3" or "h4" or "h5" or "h6")
                {
                    Err(HtmlParseError.UnexpectedStartTag);
                    Pop();
                }

                InsertElement(t);
                return;
            case "pre" or "listing":
                ClosePIfInButtonScope();
                InsertElement(t);
                _skipLf = true;
                _framesetOk = false;
                return;
            case "form":
                if (_form is not null && !HasHtmlOnStack("template"))
                {
                    Err(HtmlParseError.UnexpectedStartTag);
                    return;
                }

                ClosePIfInButtonScope();
                HtmlNode form = InsertElement(t);
                if (!HasHtmlOnStack("template"))
                {
                    _form = form;
                }

                return;
            case "li":
                _framesetOk = false;
                for (int i = _stack.Count - 1; i >= 0; i--)
                {
                    HtmlNode node = _stack[i];
                    if (node.IsHtml("li"))
                    {
                        GenerateImpliedEndTags("li");
                        if (!CurrentIs("li"))
                        {
                            Err(HtmlParseError.UnclosedElement);
                        }

                        PopUntilName("li", null);
                        break;
                    }

                    if (IsSpecial(node) && !(node.Namespace == HtmlNamespace.Html && node.Name is "address" or "div" or "p"))
                    {
                        break;
                    }
                }

                ClosePIfInButtonScope();
                InsertElement(t);
                return;
            case "dd" or "dt":
                _framesetOk = false;
                for (int i = _stack.Count - 1; i >= 0; i--)
                {
                    HtmlNode node = _stack[i];
                    if (node.IsHtml("dd") || node.IsHtml("dt"))
                    {
                        string name = node.Name;
                        GenerateImpliedEndTags(name);
                        if (!CurrentIs(name))
                        {
                            Err(HtmlParseError.UnclosedElement);
                        }

                        PopUntilName(name, null);
                        break;
                    }

                    if (IsSpecial(node) && !(node.Namespace == HtmlNamespace.Html && node.Name is "address" or "div" or "p"))
                    {
                        break;
                    }
                }

                ClosePIfInButtonScope();
                InsertElement(t);
                return;
            case "plaintext":
                ClosePIfInButtonScope();
                InsertElement(t);
                _tokenizer.State = TokenizerState.Plaintext;
                return;
            case "button":
                if (InScope("button"))
                {
                    Err(HtmlParseError.UnexpectedStartTag);
                    GenerateImpliedEndTags();
                    PopUntilName("button", null);
                }

                ReconstructFormatting();
                InsertElement(t);
                _framesetOk = false;
                return;
            case "a":
                for (int i = _afe.Count - 1; i >= 0; i--)
                {
                    HtmlNode? e = _afe[i];
                    if (e is null)
                    {
                        break;
                    }

                    if (e.IsHtml("a"))
                    {
                        Err(HtmlParseError.MisnestedTag);
                        AdoptionAgency(t);
                        int afeIndex = _afe.LastIndexOf(e);
                        if (afeIndex >= 0)
                        {
                            _afe.RemoveAt(afeIndex);
                        }

                        int stackIndex = _stack.LastIndexOf(e);
                        if (stackIndex >= 0)
                        {
                            _stack.RemoveAt(stackIndex);
                        }

                        break;
                    }
                }

                ReconstructFormatting();
                PushFormatting(InsertElement(t));
                return;
            case "b" or "big" or "code" or "em" or "font" or "i" or "s" or "small" or "strike" or "strong" or "tt" or "u":
                ReconstructFormatting();
                PushFormatting(InsertElement(t));
                return;
            case "nobr":
                ReconstructFormatting();
                if (InScope("nobr"))
                {
                    Err(HtmlParseError.MisnestedTag);
                    AdoptionAgency(t);
                    ReconstructFormatting();
                }

                PushFormatting(InsertElement(t));
                return;
            case "applet" or "marquee" or "object":
                ReconstructFormatting();
                InsertElement(t);
                _afe.Add(null);
                _framesetOk = false;
                return;
            case "table":
                if (_quirks != HtmlQuirksMode.Quirks && InScope("p", ScopeKind.Button))
                {
                    ClosePElement(null);
                }

                InsertElement(t);
                _framesetOk = false;
                _mode = InsertionMode.InTable;
                return;
            case "area" or "br" or "embed" or "img" or "keygen" or "wbr":
                ReconstructFormatting();
                InsertVoid(t);
                _framesetOk = false;
                return;
            case "input":
                if (_fragment && _context is not null && _context.IsHtml("select"))
                {
                    Err(HtmlParseError.UnexpectedStartTag);
                    return;
                }

                if (InScope("select"))
                {
                    Err(HtmlParseError.UnexpectedStartTag);
                    PopUntilName("select", null);
                }

                ReconstructFormatting();
                InsertVoid(t);
                HtmlAttributeToken? type = t.FindAttribute("type");
                if (type is null || !type.Value.Equals("hidden", StringComparison.OrdinalIgnoreCase))
                {
                    _framesetOk = false;
                }

                return;
            case "param" or "source" or "track":
                InsertVoid(t);
                return;
            case "hr":
                ClosePIfInButtonScope();
                if (InScope("select"))
                {
                    GenerateImpliedEndTags();
                    if (InScope("option") || InScope("optgroup"))
                    {
                        Err(HtmlParseError.UnexpectedStartTag);
                    }
                }

                InsertVoid(t);
                _framesetOk = false;
                return;
            case "image":
                Err(HtmlParseError.UnexpectedStartTag);
                t.Name = "img";
                BodyStartTag(t);
                return;
            case "textarea":
                InsertElement(t);
                _skipLf = true;
                _tokenizer.State = TokenizerState.Rcdata;
                _originalMode = _mode;
                _framesetOk = false;
                _mode = InsertionMode.Text;
                return;
            case "xmp":
                ClosePIfInButtonScope();
                ReconstructFormatting();
                _framesetOk = false;
                GenericRawText(t);
                return;
            case "iframe":
                _framesetOk = false;
                GenericRawText(t);
                return;
            case "noembed":
                GenericRawText(t);
                return;
            case "select":
                if (_fragment && _context is not null && _context.IsHtml("select"))
                {
                    Err(HtmlParseError.UnexpectedStartTag);
                    return;
                }

                if (InScope("select"))
                {
                    Err(HtmlParseError.UnexpectedStartTag);
                    PopUntilName("select", null);
                    return;
                }

                ReconstructFormatting();
                InsertElement(t);
                _framesetOk = false;
                return;
            case "option":
                if (InScope("select"))
                {
                    GenerateImpliedEndTags("optgroup");
                    if (InScope("option"))
                    {
                        Err(HtmlParseError.UnexpectedStartTag);
                    }
                }
                else if (CurrentIs("option"))
                {
                    Pop();
                }

                ReconstructFormatting();
                InsertElement(t);
                return;
            case "optgroup":
                if (InScope("select"))
                {
                    GenerateImpliedEndTags();
                    if (InScope("option") || InScope("optgroup"))
                    {
                        Err(HtmlParseError.UnexpectedStartTag);
                    }
                }
                else if (CurrentIs("option"))
                {
                    Pop();
                }

                ReconstructFormatting();
                InsertElement(t);
                return;
            case "rb" or "rtc":
                if (InScope("ruby"))
                {
                    GenerateImpliedEndTags();
                    if (!CurrentIs("ruby"))
                    {
                        Err(HtmlParseError.UnexpectedStartTag);
                    }
                }

                InsertElement(t);
                return;
            case "rp" or "rt":
                if (InScope("ruby"))
                {
                    GenerateImpliedEndTags("rtc");
                    if (!CurrentIs("rtc") && !CurrentIs("ruby"))
                    {
                        Err(HtmlParseError.UnexpectedStartTag);
                    }
                }

                InsertElement(t);
                return;
            case "math" or "svg":
            {
                ReconstructFormatting();
                HtmlNamespace ns = t.Name == "math" ? HtmlNamespace.MathMl : HtmlNamespace.Svg;
                HtmlForeignTables.AdjustAttributes(t.Attributes, ns);
                InsertElement(t, ns);
                if (t.SelfClosing)
                {
                    t.Acknowledged = true;
                    Pop();
                }

                return;
            }

            case "caption" or "col" or "colgroup" or "frame" or "head" or "tbody" or "td" or "tfoot" or "th" or "thead" or "tr":
                Err(HtmlParseError.UnexpectedStartTag);
                return;
            default:
                ReconstructFormatting();
                InsertElement(t);
                return;
        }
    }

    private void BodyEndTag(HtmlToken t)
    {
        switch (t.Name)
        {
            case "template":
                InHead(t);
                return;
            case "body" or "html":
            {
                if (!InScope("body"))
                {
                    Err(HtmlParseError.UnexpectedEndTag);
                    return;
                }

                foreach (HtmlNode n in _stack)
                {
                    if (!(n.Namespace == HtmlNamespace.Html && n.Name is "dd" or "dt" or "li" or "optgroup" or "option" or "p" or "rb" or "rp" or "rt" or "rtc" or "tbody" or "td" or "tfoot" or "th" or "thead" or "tr" or "body" or "html"))
                    {
                        Err(HtmlParseError.UnclosedElement);
                        break;
                    }
                }

                HtmlNode? body = _stack.Find(static n => n.IsHtml("body"));
                if (t.Name == "body")
                {
                    if (body is not null)
                    {
                        body.EndTagSpan = t.Span;
                    }

                    _mode = InsertionMode.AfterBody;
                }
                else
                {
                    _mode = InsertionMode.AfterBody;
                    _stack[0].EndTagSpan = t.Span;
                    Reprocess(t);
                }

                return;
            }

            case "address" or "article" or "aside" or "blockquote" or "button" or "center" or "details" or "dialog" or "dir" or "div" or "dl"
                or "fieldset" or "figcaption" or "figure" or "footer" or "header" or "hgroup" or "listing" or "main" or "menu" or "nav" or "ol"
                or "pre" or "search" or "section" or "summary" or "ul":
                if (!InScope(t.Name))
                {
                    Err(HtmlParseError.UnexpectedEndTag);
                    return;
                }

                GenerateImpliedEndTags();
                if (!CurrentIs(t.Name))
                {
                    Err(HtmlParseError.UnclosedElement);
                }

                PopUntilName(t.Name, t);
                return;
            case "form":
                if (!HasHtmlOnStack("template"))
                {
                    HtmlNode? node = _form;
                    _form = null;
                    if (node is null || !NodeInScope(node))
                    {
                        Err(HtmlParseError.UnexpectedEndTag);
                        return;
                    }

                    GenerateImpliedEndTags();
                    if (node != CurrentNode)
                    {
                        Err(HtmlParseError.UnclosedElement);
                    }

                    node.EndTagSpan = t.Span;
                    _stack.RemoveAt(_stack.LastIndexOf(node));
                }
                else
                {
                    if (!InScope("form"))
                    {
                        Err(HtmlParseError.UnexpectedEndTag);
                        return;
                    }

                    GenerateImpliedEndTags();
                    if (!CurrentIs("form"))
                    {
                        Err(HtmlParseError.UnclosedElement);
                    }

                    PopUntilName("form", t);
                }

                return;
            case "p":
                if (!InScope("p", ScopeKind.Button))
                {
                    Err(HtmlParseError.UnexpectedEndTag);
                    InsertSynthetic("p");
                }

                ClosePElement(t);
                return;
            case "li":
                if (!InScope("li", ScopeKind.ListItem))
                {
                    Err(HtmlParseError.UnexpectedEndTag);
                    return;
                }

                GenerateImpliedEndTags("li");
                if (!CurrentIs("li"))
                {
                    Err(HtmlParseError.UnclosedElement);
                }

                PopUntilName("li", t);
                return;
            case "dd" or "dt":
                if (!InScope(t.Name))
                {
                    Err(HtmlParseError.UnexpectedEndTag);
                    return;
                }

                GenerateImpliedEndTags(t.Name);
                if (!CurrentIs(t.Name))
                {
                    Err(HtmlParseError.UnclosedElement);
                }

                PopUntilName(t.Name, t);
                return;
            case "h1" or "h2" or "h3" or "h4" or "h5" or "h6":
                if (!HeadingInScope())
                {
                    Err(HtmlParseError.UnexpectedEndTag);
                    return;
                }

                GenerateImpliedEndTags();
                if (!CurrentIs(t.Name))
                {
                    Err(HtmlParseError.UnclosedElement);
                }

                PopUntilHeading(t);
                return;
            case "a" or "b" or "big" or "code" or "em" or "font" or "i" or "nobr" or "s" or "small" or "strike" or "strong" or "tt" or "u":
                AdoptionAgency(t);
                return;
            case "applet" or "marquee" or "object":
                if (!InScope(t.Name))
                {
                    Err(HtmlParseError.UnexpectedEndTag);
                    return;
                }

                GenerateImpliedEndTags();
                if (!CurrentIs(t.Name))
                {
                    Err(HtmlParseError.UnclosedElement);
                }

                PopUntilName(t.Name, t);
                ClearFormattingToMarker();
                return;
            case "br":
            {
                Err(HtmlParseError.UnexpectedEndTag);
                var br = new HtmlToken { Kind = HtmlTokenKind.StartTag, Name = "br", Span = t.Span, NameSpan = t.NameSpan };
                BodyStartTag(br);
                return;
            }

            default:
                AnyOtherEndTag(t);
                return;
        }
    }

    // ---- tables ----

    private void InTable(HtmlToken t)
    {
        switch (t.Kind)
        {
            case HtmlTokenKind.Character:
                if (CurrentNode.Namespace == HtmlNamespace.Html && CurrentNode.Name is "table" or "tbody" or "template" or "tfoot" or "thead" or "tr")
                {
                    _pendingTableText.Clear();
                    _originalMode = _mode;
                    _mode = InsertionMode.InTableText;
                    Reprocess(t);
                    return;
                }

                break;
            case HtmlTokenKind.Comment:
            case HtmlTokenKind.ProcessingInstruction:
                InsertComment(t);
                return;
            case HtmlTokenKind.Doctype:
                Err(HtmlParseError.UnexpectedDoctype);
                return;
            case HtmlTokenKind.StartTag:
                switch (t.Name)
                {
                    case "caption":
                        ClearStackBackTo("table");
                        _afe.Add(null);
                        InsertElement(t);
                        _mode = InsertionMode.InCaption;
                        return;
                    case "colgroup":
                        ClearStackBackTo("table");
                        InsertElement(t);
                        _mode = InsertionMode.InColumnGroup;
                        return;
                    case "col":
                        ClearStackBackTo("table");
                        InsertSynthetic("colgroup");
                        _mode = InsertionMode.InColumnGroup;
                        Reprocess(t);
                        return;
                    case "tbody" or "tfoot" or "thead":
                        ClearStackBackTo("table");
                        InsertElement(t);
                        _mode = InsertionMode.InTableBody;
                        return;
                    case "td" or "th" or "tr":
                        ClearStackBackTo("table");
                        InsertSynthetic("tbody");
                        _mode = InsertionMode.InTableBody;
                        Reprocess(t);
                        return;
                    case "table":
                        Err(HtmlParseError.UnexpectedStartTag);
                        if (!InScope("table", ScopeKind.Table))
                        {
                            return;
                        }

                        PopUntilName("table", null);
                        ResetInsertionMode();
                        Reprocess(t);
                        return;
                    case "style" or "script" or "template":
                        InHead(t);
                        return;
                    case "input":
                        HtmlAttributeToken? type = t.FindAttribute("type");
                        if (type is null || !type.Value.Equals("hidden", StringComparison.OrdinalIgnoreCase))
                        {
                            break;
                        }

                        Err(HtmlParseError.UnexpectedStartTag);
                        InsertVoid(t);
                        return;
                    case "form":
                        Err(HtmlParseError.UnexpectedStartTag);
                        if (HasHtmlOnStack("template") || _form is not null)
                        {
                            return;
                        }

                        _form = InsertElement(t);
                        Pop();
                        return;
                }

                break;
            case HtmlTokenKind.EndTag:
                switch (t.Name)
                {
                    case "table":
                        if (!InScope("table", ScopeKind.Table))
                        {
                            Err(HtmlParseError.UnexpectedEndTag);
                            return;
                        }

                        PopUntilName("table", t);
                        ResetInsertionMode();
                        return;
                    case "body" or "caption" or "col" or "colgroup" or "html" or "tbody" or "td" or "tfoot" or "th" or "thead" or "tr":
                        Err(HtmlParseError.UnexpectedEndTag);
                        return;
                    case "template":
                        InHead(t);
                        return;
                }

                break;
            case HtmlTokenKind.EndOfFile:
                InBody(t);
                return;
        }

        Err(t.Kind == HtmlTokenKind.Character ? HtmlParseError.UnexpectedCharacter : t.Kind == HtmlTokenKind.EndTag ? HtmlParseError.UnexpectedEndTag : HtmlParseError.UnexpectedStartTag);
        _foster = true;
        InBody(t);
        _foster = false;
    }

    private void InTableText(HtmlToken t)
    {
        if (t.Kind == HtmlTokenKind.Character)
        {
            if (t.CharKind == CharKind.Null)
            {
                Err(HtmlParseError.UnexpectedCharacter);
                return;
            }

            _pendingTableText.Add(t);
            return;
        }

        bool anyNonWhitespace = _pendingTableText.Exists(static p => p.CharKind != CharKind.Whitespace);
        if (anyNonWhitespace)
        {
            Err(HtmlParseError.UnexpectedCharacter);
            foreach (HtmlToken pending in _pendingTableText)
            {
                _foster = true;
                InBody(pending);
                _foster = false;
            }
        }
        else
        {
            foreach (HtmlToken pending in _pendingTableText)
            {
                InsertCharacters(pending);
            }
        }

        _pendingTableText.Clear();
        _mode = _originalMode;
        Reprocess(t);
    }

    private void InCaption(HtmlToken t)
    {
        if (t.Kind == HtmlTokenKind.EndTag && t.Name == "caption")
        {
            if (!InScope("caption", ScopeKind.Table))
            {
                Err(HtmlParseError.UnexpectedEndTag);
                return;
            }

            GenerateImpliedEndTags();
            if (!CurrentIs("caption"))
            {
                Err(HtmlParseError.UnclosedElement);
            }

            PopUntilName("caption", t);
            ClearFormattingToMarker();
            _mode = InsertionMode.InTable;
            return;
        }

        if ((t.Kind == HtmlTokenKind.StartTag && t.Name is "caption" or "col" or "colgroup" or "tbody" or "td" or "tfoot" or "th" or "thead" or "tr")
            || (t.Kind == HtmlTokenKind.EndTag && t.Name == "table"))
        {
            if (!InScope("caption", ScopeKind.Table))
            {
                Err(t.Kind == HtmlTokenKind.StartTag ? HtmlParseError.UnexpectedStartTag : HtmlParseError.UnexpectedEndTag);
                return;
            }

            GenerateImpliedEndTags();
            if (!CurrentIs("caption"))
            {
                Err(HtmlParseError.UnclosedElement);
            }

            PopUntilName("caption", null);
            ClearFormattingToMarker();
            _mode = InsertionMode.InTable;
            Reprocess(t);
            return;
        }

        if (t.Kind == HtmlTokenKind.EndTag && t.Name is "body" or "col" or "colgroup" or "html" or "tbody" or "td" or "tfoot" or "th" or "thead" or "tr")
        {
            Err(HtmlParseError.UnexpectedEndTag);
            return;
        }

        InBody(t);
    }

    private void InColumnGroup(HtmlToken t)
    {
        switch (t.Kind)
        {
            case HtmlTokenKind.Character when t.CharKind == CharKind.Whitespace:
                InsertCharacters(t);
                return;
            case HtmlTokenKind.Comment:
            case HtmlTokenKind.ProcessingInstruction:
                InsertComment(t);
                return;
            case HtmlTokenKind.Doctype:
                Err(HtmlParseError.UnexpectedDoctype);
                return;
            case HtmlTokenKind.StartTag when t.Name == "html":
                InBody(t);
                return;
            case HtmlTokenKind.StartTag when t.Name == "col":
                InsertVoid(t);
                return;
            case HtmlTokenKind.EndTag when t.Name == "colgroup":
                if (!CurrentIs("colgroup"))
                {
                    Err(HtmlParseError.UnexpectedEndTag);
                    return;
                }

                Pop().EndTagSpan = t.Span;
                _mode = InsertionMode.InTable;
                return;
            case HtmlTokenKind.EndTag when t.Name == "col":
                Err(HtmlParseError.UnexpectedEndTag);
                return;
            case HtmlTokenKind.StartTag when t.Name == "template":
            case HtmlTokenKind.EndTag when t.Name == "template":
                InHead(t);
                return;
            case HtmlTokenKind.EndOfFile:
                InBody(t);
                return;
            default:
                if (!CurrentIs("colgroup"))
                {
                    Err(HtmlParseError.UnexpectedStartTag);
                    return;
                }

                Pop();
                _mode = InsertionMode.InTable;
                Reprocess(t);
                return;
        }
    }

    private void InTableBody(HtmlToken t)
    {
        if (t.Kind == HtmlTokenKind.StartTag)
        {
            switch (t.Name)
            {
                case "tr":
                    ClearStackBackTo("tbody", "tfoot", "thead");
                    InsertElement(t);
                    _mode = InsertionMode.InRow;
                    return;
                case "th" or "td":
                    Err(HtmlParseError.UnexpectedStartTag);
                    ClearStackBackTo("tbody", "tfoot", "thead");
                    InsertSynthetic("tr");
                    _mode = InsertionMode.InRow;
                    Reprocess(t);
                    return;
                case "caption" or "col" or "colgroup" or "tbody" or "tfoot" or "thead":
                    TableBodyExit(t);
                    return;
            }
        }
        else if (t.Kind == HtmlTokenKind.EndTag)
        {
            switch (t.Name)
            {
                case "tbody" or "tfoot" or "thead":
                    if (!InScope(t.Name, ScopeKind.Table))
                    {
                        Err(HtmlParseError.UnexpectedEndTag);
                        return;
                    }

                    ClearStackBackTo("tbody", "tfoot", "thead");
                    Pop().EndTagSpan = t.Span;
                    _mode = InsertionMode.InTable;
                    return;
                case "table":
                    TableBodyExit(t);
                    return;
                case "body" or "caption" or "col" or "colgroup" or "html" or "td" or "th" or "tr":
                    Err(HtmlParseError.UnexpectedEndTag);
                    return;
            }
        }

        InTable(t);
    }

    private void TableBodyExit(HtmlToken t)
    {
        if (!InTableScopeAny("tbody", "thead", "tfoot"))
        {
            Err(t.Kind == HtmlTokenKind.StartTag ? HtmlParseError.UnexpectedStartTag : HtmlParseError.UnexpectedEndTag);
            return;
        }

        ClearStackBackTo("tbody", "tfoot", "thead");
        Pop();
        _mode = InsertionMode.InTable;
        Reprocess(t);
    }

    private void InRow(HtmlToken t)
    {
        if (t.Kind == HtmlTokenKind.StartTag)
        {
            switch (t.Name)
            {
                case "th" or "td":
                    ClearStackBackTo("tr");
                    InsertElement(t);
                    _mode = InsertionMode.InCell;
                    _afe.Add(null);
                    return;
                case "caption" or "col" or "colgroup" or "tbody" or "tfoot" or "thead" or "tr":
                    RowExit(t);
                    return;
            }
        }
        else if (t.Kind == HtmlTokenKind.EndTag)
        {
            switch (t.Name)
            {
                case "tr":
                    if (!InScope("tr", ScopeKind.Table))
                    {
                        Err(HtmlParseError.UnexpectedEndTag);
                        return;
                    }

                    ClearStackBackTo("tr");
                    Pop().EndTagSpan = t.Span;
                    _mode = InsertionMode.InTableBody;
                    return;
                case "table":
                    RowExit(t);
                    return;
                case "tbody" or "tfoot" or "thead":
                    if (!InScope(t.Name, ScopeKind.Table))
                    {
                        Err(HtmlParseError.UnexpectedEndTag);
                        return;
                    }

                    RowExit(t);
                    return;
                case "body" or "caption" or "col" or "colgroup" or "html" or "td" or "th":
                    Err(HtmlParseError.UnexpectedEndTag);
                    return;
            }
        }

        InTable(t);
    }

    private void RowExit(HtmlToken t)
    {
        if (!InScope("tr", ScopeKind.Table))
        {
            Err(t.Kind == HtmlTokenKind.StartTag ? HtmlParseError.UnexpectedStartTag : HtmlParseError.UnexpectedEndTag);
            return;
        }

        ClearStackBackTo("tr");
        Pop();
        _mode = InsertionMode.InTableBody;
        Reprocess(t);
    }

    private void CloseCell(HtmlToken? endTag)
    {
        GenerateImpliedEndTags();
        if (!(CurrentNode.IsHtml("td") || CurrentNode.IsHtml("th")))
        {
            Err(HtmlParseError.UnclosedElement);
        }

        while (_stack.Count > 0)
        {
            HtmlNode n = Pop();
            if (n.IsHtml("td") || n.IsHtml("th"))
            {
                if (endTag is not null)
                {
                    n.EndTagSpan = endTag.Span;
                }

                break;
            }
        }

        ClearFormattingToMarker();
        _mode = InsertionMode.InRow;
    }

    private void InCell(HtmlToken t)
    {
        if (t.Kind == HtmlTokenKind.EndTag)
        {
            switch (t.Name)
            {
                case "td" or "th":
                    if (!InScope(t.Name, ScopeKind.Table))
                    {
                        Err(HtmlParseError.UnexpectedEndTag);
                        return;
                    }

                    GenerateImpliedEndTags();
                    if (!CurrentIs(t.Name))
                    {
                        Err(HtmlParseError.UnclosedElement);
                    }

                    PopUntilName(t.Name, t);
                    ClearFormattingToMarker();
                    _mode = InsertionMode.InRow;
                    return;
                case "body" or "caption" or "col" or "colgroup" or "html":
                    Err(HtmlParseError.UnexpectedEndTag);
                    return;
                case "table" or "tbody" or "tfoot" or "thead" or "tr":
                    if (!InScope(t.Name, ScopeKind.Table))
                    {
                        Err(HtmlParseError.UnexpectedEndTag);
                        return;
                    }

                    CloseCell(null);
                    Reprocess(t);
                    return;
            }
        }
        else if (t.Kind == HtmlTokenKind.StartTag && t.Name is "caption" or "col" or "colgroup" or "tbody" or "td" or "tfoot" or "th" or "thead" or "tr")
        {
            if (!InTableScopeAny("td", "th"))
            {
                Err(HtmlParseError.UnexpectedStartTag);
                return;
            }

            CloseCell(null);
            Reprocess(t);
            return;
        }

        InBody(t);
    }

    // ---- template ----

    private void InTemplate(HtmlToken t)
    {
        switch (t.Kind)
        {
            case HtmlTokenKind.Character:
            case HtmlTokenKind.Comment:
            case HtmlTokenKind.ProcessingInstruction:
            case HtmlTokenKind.Doctype:
                InBody(t);
                return;
            case HtmlTokenKind.StartTag:
                switch (t.Name)
                {
                    case "base" or "basefont" or "bgsound" or "link" or "meta" or "noframes" or "script" or "style" or "template" or "title":
                        InHead(t);
                        return;
                    case "caption" or "colgroup" or "tbody" or "tfoot" or "thead":
                        SwitchTemplateMode(InsertionMode.InTable, t);
                        return;
                    case "col":
                        SwitchTemplateMode(InsertionMode.InColumnGroup, t);
                        return;
                    case "tr":
                        SwitchTemplateMode(InsertionMode.InTableBody, t);
                        return;
                    case "td" or "th":
                        SwitchTemplateMode(InsertionMode.InRow, t);
                        return;
                    default:
                        SwitchTemplateMode(InsertionMode.InBody, t);
                        return;
                }

            case HtmlTokenKind.EndTag:
                if (t.Name == "template")
                {
                    InHead(t);
                }
                else
                {
                    Err(HtmlParseError.UnexpectedEndTag);
                }

                return;
            default:
                if (!HasHtmlOnStack("template"))
                {
                    Stop();
                    return;
                }

                Err(HtmlParseError.UnexpectedEof);
                PopUntilName("template", null);
                ClearFormattingToMarker();
                if (_templateModes.Count > 0)
                {
                    _templateModes.RemoveAt(_templateModes.Count - 1);
                }

                ResetInsertionMode();
                Reprocess(t);
                return;
        }
    }

    private void SwitchTemplateMode(InsertionMode mode, HtmlToken t)
    {
        if (_templateModes.Count > 0)
        {
            _templateModes.RemoveAt(_templateModes.Count - 1);
        }

        _templateModes.Add(mode);
        _mode = mode;
        Reprocess(t);
    }

    // ---- after body and framesets ----

    private void InAfterBody(HtmlToken t)
    {
        switch (t.Kind)
        {
            case HtmlTokenKind.Character when t.CharKind == CharKind.Whitespace:
                InBody(t);
                return;
            case HtmlTokenKind.Comment:
            case HtmlTokenKind.ProcessingInstruction:
                InsertComment(t, _stack[0]);
                return;
            case HtmlTokenKind.Doctype:
                Err(HtmlParseError.UnexpectedDoctype);
                return;
            case HtmlTokenKind.StartTag when t.Name == "html":
                InBody(t);
                return;
            case HtmlTokenKind.EndTag when t.Name == "html":
                if (_fragment)
                {
                    Err(HtmlParseError.UnexpectedEndTag);
                    return;
                }

                _stack[0].EndTagSpan = t.Span;
                _mode = InsertionMode.AfterAfterBody;
                return;
            case HtmlTokenKind.EndOfFile:
                Stop();
                return;
            default:
                Err(HtmlParseError.UnexpectedCharacter);
                _mode = InsertionMode.InBody;
                Reprocess(t);
                return;
        }
    }

    private void InFrameset(HtmlToken t)
    {
        switch (t.Kind)
        {
            case HtmlTokenKind.Character when t.CharKind == CharKind.Whitespace:
                InsertCharacters(t);
                return;
            case HtmlTokenKind.Comment:
            case HtmlTokenKind.ProcessingInstruction:
                InsertComment(t);
                return;
            case HtmlTokenKind.Doctype:
                Err(HtmlParseError.UnexpectedDoctype);
                return;
            case HtmlTokenKind.StartTag when t.Name == "html":
                InBody(t);
                return;
            case HtmlTokenKind.StartTag when t.Name == "frameset":
                InsertElement(t);
                return;
            case HtmlTokenKind.EndTag when t.Name == "frameset":
                if (_stack.Count == 1)
                {
                    Err(HtmlParseError.UnexpectedEndTag);
                    return;
                }

                Pop().EndTagSpan = t.Span;
                if (!_fragment && !CurrentIs("frameset"))
                {
                    _mode = InsertionMode.AfterFrameset;
                }

                return;
            case HtmlTokenKind.StartTag when t.Name == "frame":
                InsertVoid(t);
                return;
            case HtmlTokenKind.StartTag when t.Name == "noframes":
                InHead(t);
                return;
            case HtmlTokenKind.EndOfFile:
                if (_stack.Count != 1)
                {
                    Err(HtmlParseError.UnexpectedEof);
                }

                Stop();
                return;
            default:
                Err(HtmlParseError.UnexpectedStartTag);
                return;
        }
    }

    private void InAfterFrameset(HtmlToken t)
    {
        switch (t.Kind)
        {
            case HtmlTokenKind.Character when t.CharKind == CharKind.Whitespace:
                InsertCharacters(t);
                return;
            case HtmlTokenKind.Comment:
            case HtmlTokenKind.ProcessingInstruction:
                InsertComment(t);
                return;
            case HtmlTokenKind.Doctype:
                Err(HtmlParseError.UnexpectedDoctype);
                return;
            case HtmlTokenKind.StartTag when t.Name == "html":
                InBody(t);
                return;
            case HtmlTokenKind.EndTag when t.Name == "html":
                _stack[0].EndTagSpan = t.Span;
                _mode = InsertionMode.AfterAfterFrameset;
                return;
            case HtmlTokenKind.StartTag when t.Name == "noframes":
                InHead(t);
                return;
            case HtmlTokenKind.EndOfFile:
                Stop();
                return;
            default:
                Err(HtmlParseError.UnexpectedStartTag);
                return;
        }
    }

    private void InAfterAfterBody(HtmlToken t)
    {
        switch (t.Kind)
        {
            case HtmlTokenKind.Comment:
            case HtmlTokenKind.ProcessingInstruction:
                InsertComment(t, _document);
                return;
            case HtmlTokenKind.Doctype:
            case HtmlTokenKind.Character when t.CharKind == CharKind.Whitespace:
                InBody(t);
                return;
            case HtmlTokenKind.StartTag when t.Name == "html":
                InBody(t);
                return;
            case HtmlTokenKind.EndOfFile:
                Stop();
                return;
            default:
                Err(HtmlParseError.UnexpectedCharacter);
                _mode = InsertionMode.InBody;
                Reprocess(t);
                return;
        }
    }

    private void InAfterAfterFrameset(HtmlToken t)
    {
        switch (t.Kind)
        {
            case HtmlTokenKind.Comment:
            case HtmlTokenKind.ProcessingInstruction:
                InsertComment(t, _document);
                return;
            case HtmlTokenKind.Doctype:
            case HtmlTokenKind.Character when t.CharKind == CharKind.Whitespace:
                InBody(t);
                return;
            case HtmlTokenKind.StartTag when t.Name == "html":
                InBody(t);
                return;
            case HtmlTokenKind.EndOfFile:
                Stop();
                return;
            case HtmlTokenKind.StartTag when t.Name == "noframes":
                InHead(t);
                return;
            default:
                Err(HtmlParseError.UnexpectedStartTag);
                return;
        }
    }
}
