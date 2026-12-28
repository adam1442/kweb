using System.Collections;
using System.Globalization;
using System.Text;
using Kweb.Dom.Selectors;
using Kweb.Syntax;
using Kweb.Syntax.Html;

namespace Kweb.Dom;

/// <summary>Behaviour classes of HTML elements; typed wrappers are a runtime layer.</summary>
public enum HtmlElementKind
{
    /// <summary>Not an HTML element with special behaviour.</summary>
    Other,
    /// <summary><c>a</c></summary>
    Anchor,
    /// <summary><c>area</c></summary>
    Area,
    /// <summary><c>body</c></summary>
    Body,
    /// <summary><c>button</c></summary>
    Button,
    /// <summary><c>details</c></summary>
    Details,
    /// <summary><c>dialog</c></summary>
    Dialog,
    /// <summary><c>fieldset</c></summary>
    FieldSet,
    /// <summary><c>form</c></summary>
    Form,
    /// <summary><c>head</c></summary>
    Head,
    /// <summary><c>html</c></summary>
    Html,
    /// <summary><c>input</c></summary>
    Input,
    /// <summary><c>label</c></summary>
    Label,
    /// <summary><c>legend</c></summary>
    Legend,
    /// <summary><c>optgroup</c></summary>
    OptGroup,
    /// <summary><c>option</c></summary>
    Option,
    /// <summary><c>select</c></summary>
    Select,
    /// <summary><c>summary</c></summary>
    Summary,
    /// <summary><c>template</c></summary>
    Template,
    /// <summary><c>textarea</c></summary>
    TextArea,
    /// <summary><c>bdi</c></summary>
    Bdi,
}

/// <summary>Dynamic element state set by the input pipeline and runtime.</summary>
[Flags]
public enum ElementState
{
    /// <summary>No state.</summary>
    None = 0,
    /// <summary>:hover</summary>
    Hover = 1 << 0,
    /// <summary>:active</summary>
    Active = 1 << 1,
    /// <summary>:focus (maintained by the document; one element at a time).</summary>
    Focus = 1 << 2,
    /// <summary>:focus-visible</summary>
    FocusVisible = 1 << 3,
    /// <summary>:focus-within (maintained by the document).</summary>
    FocusWithin = 1 << 4,
    /// <summary>Checkedness, used instead of the <c>checked</c>/<c>selected</c> attribute when <see cref="CheckedDirty"/> is set.</summary>
    Checked = 1 << 5,
    /// <summary>The checkedness was set by script or user.</summary>
    CheckedDirty = 1 << 6,
    /// <summary>Disabled by the runtime in addition to the attribute rules.</summary>
    Disabled = 1 << 7,
    /// <summary>Required in addition to the attribute.</summary>
    Required = 1 << 8,
    /// <summary>:valid</summary>
    Valid = 1 << 9,
    /// <summary>:invalid</summary>
    Invalid = 1 << 10,
    /// <summary>:indeterminate</summary>
    Indeterminate = 1 << 11,
    /// <summary>:placeholder-shown</summary>
    PlaceholderShown = 1 << 12,
    /// <summary>:target</summary>
    Target = 1 << 13,
    /// <summary>A custom element that has been defined.</summary>
    Defined = 1 << 14,
    /// <summary>:user-valid</summary>
    UserValid = 1 << 15,
    /// <summary>:user-invalid</summary>
    UserInvalid = 1 << 16,
    /// <summary>:in-range</summary>
    InRange = 1 << 17,
    /// <summary>:out-of-range</summary>
    OutOfRange = 1 << 18,
}

/// <summary>Text direction.</summary>
public enum TextDirectionality
{
    /// <summary>Left to right.</summary>
    Ltr,
    /// <summary>Right to left.</summary>
    Rtl,
}

/// <summary>An attribute.</summary>
public sealed class DomAttribute
{
    internal DomAttribute(string localName, string value, string? prefix = null, HtmlNamespace ns = HtmlNamespace.None)
    {
        LocalName = localName;
        Value = value;
        Prefix = prefix;
        Namespace = ns;
        Name = prefix is null ? localName : prefix + ":" + localName;
    }

    /// <summary>The qualified name.</summary>
    public string Name { get; }

    /// <summary>The local name.</summary>
    public string LocalName { get; }

    /// <summary>The prefix.</summary>
    public string? Prefix { get; }

    /// <summary>The namespace.</summary>
    public HtmlNamespace Namespace { get; }

    /// <summary>The value.</summary>
    public string Value { get; internal set; }
}

/// <summary>An element.</summary>
public sealed class Element : Node
{
    private readonly List<DomAttribute> _attributes = [];
    private string[] _classes = [];
    private DomTokenList? _classList;
    private DomStringMap? _dataset;
    private CssStyleDeclaration? _style;

    internal Element(Document document, string localName, HtmlNamespace ns, string? prefix)
        : base(document)
    {
        LocalName = localName;
        Namespace = ns;
        Prefix = prefix;
        Kind = ns == HtmlNamespace.Html ? KindOf(localName) : HtmlElementKind.Other;
        if (Kind == HtmlElementKind.Template)
        {
            TemplateContent = new DocumentFragment(document);
        }
    }

    /// <summary>The local name.</summary>
    public string LocalName { get; }

    /// <summary>The namespace.</summary>
    public HtmlNamespace Namespace { get; }

    /// <summary>The prefix.</summary>
    public string? Prefix { get; }

    /// <summary>The behaviour kind.</summary>
    public HtmlElementKind Kind { get; }

    /// <summary>Whether this is an HTML element (name matching is then ASCII case-insensitive).</summary>
    public bool IsHtml => Namespace == HtmlNamespace.Html;

    /// <summary>The <c>tagName</c> (upper-case for HTML elements).</summary>
    public string TagName => IsHtml ? NodeName : LocalName;

    /// <inheritdoc/>
    public override string NodeName
    {
        get
        {
            string name = Prefix is null ? LocalName : Prefix + ":" + LocalName;
            return IsHtml ? string.Concat(name.Select(c => char.IsAsciiLetterLower(c) ? (char)(c & ~0x20) : c)) : name;
        }
    }

    /// <inheritdoc/>
    public override NodeType NodeType => NodeType.Element;

    /// <summary>The template contents, for <c>template</c> elements.</summary>
    public DocumentFragment? TemplateContent { get; }

    /// <summary>The attributes in order.</summary>
    public IReadOnlyList<DomAttribute> Attributes => _attributes;

    /// <summary>The <c>id</c>, or the empty string.</summary>
    public string Id
    {
        get => GetAttribute("id") ?? string.Empty;
        set => SetAttribute("id", value);
    }

    /// <summary>The <c>class</c> attribute.</summary>
    public string ClassName
    {
        get => GetAttribute("class") ?? string.Empty;
        set => SetAttribute("class", value);
    }

    /// <summary>The class tokens.</summary>
    public DomTokenList ClassList => _classList ??= new DomTokenList(this, "class");

    /// <summary>The <c>data-*</c> attributes.</summary>
    public DomStringMap Dataset => _dataset ??= new DomStringMap(this);

    /// <summary>The inline style holder.</summary>
    public CssStyleDeclaration Style => _style ??= new CssStyleDeclaration(this);

    /// <summary>The current state flags.</summary>
    public ElementState State { get; private set; }

    /// <summary>The <c>tabIndex</c> (HTML: 0 for focusable elements without the attribute, else -1).</summary>
    public int TabIndex
    {
        get
        {
            if (TryParseInteger(GetAttribute("tabindex"), out int value))
            {
                return value;
            }

            bool focusable = Kind switch
            {
                HtmlElementKind.Anchor or HtmlElementKind.Area => HasAttribute("href"),
                HtmlElementKind.Button or HtmlElementKind.Input or HtmlElementKind.Select or HtmlElementKind.TextArea or HtmlElementKind.Summary => true,
                _ => false,
            };
            return focusable ? 0 : -1;
        }

        set => SetAttribute("tabindex", value.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>The language of the nearest <c>xml:lang</c>/<c>lang</c> attribute, or the empty string.</summary>
    public string Language
    {
        get
        {
            for (Element? e = this; e is not null; e = e.ParentElement)
            {
                string? xml = e._attributes.Find(a => a.Namespace == HtmlNamespace.Xml && a.LocalName == "lang")?.Value;
                string? lang = xml ?? e._attributes.Find(a => a.Namespace == HtmlNamespace.None && a.LocalName == "lang")?.Value;
                if (lang is not null)
                {
                    return lang;
                }
            }

            return string.Empty;
        }
    }

    /// <summary>The HTML directionality from <c>dir</c>, <c>bdi</c> and telephone-input rules.</summary>
    public TextDirectionality Directionality
    {
        get
        {
            for (Element? e = this; e is not null; e = e.ParentElement)
            {
                string dir = DomNames.AsciiLower(e.GetAttribute("dir") ?? string.Empty);
                switch (dir)
                {
                    case "ltr":
                        return TextDirectionality.Ltr;
                    case "rtl":
                        return TextDirectionality.Rtl;
                    case "auto":
                        return e.AutoDirectionality() ?? TextDirectionality.Ltr;
                }

                if (e.Kind == HtmlElementKind.Bdi)
                {
                    return e.AutoDirectionality() ?? TextDirectionality.Ltr;
                }

                if (e.Kind == HtmlElementKind.Input && string.Equals(e.GetAttribute("type"), "tel", StringComparison.OrdinalIgnoreCase))
                {
                    return TextDirectionality.Ltr;
                }
            }

            return TextDirectionality.Ltr;
        }
    }

    /// <summary>The serialized children; setting parses with the HTML fragment algorithm.</summary>
    public string InnerHtml
    {
        get => HtmlMarkup.Serialize(this, includeSelf: false);
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            (TemplateContent ?? (Node)this).ReplaceAll(HtmlMarkup.ParseFragment(this, value));
        }
    }

    /// <summary>The serialized element; setting replaces it with the parsed markup.</summary>
    public string OuterHtml
    {
        get => HtmlMarkup.Serialize(this, includeSelf: true);
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (ParentNode is not { } parent)
            {
                return;
            }

            if (parent is Document)
            {
                throw new DomException("NoModificationAllowedError", "The document element has no replaceable markup.");
            }

            Element context = parent as Element ?? NodeDocument.CreateElement("body");
            ReplaceWith(HtmlMarkup.ParseFragment(context, value));
        }
    }

    private protected override bool CanHaveChildren => true;

    internal ReadOnlySpan<string> Classes => _classes;

    internal string? IdValue { get; private set; }

    /// <summary>Gets an attribute by qualified name.</summary>
    /// <param name="name">The name (ASCII-lower-cased for HTML elements).</param>
    /// <returns>The value or null.</returns>
    public string? GetAttribute(string name) => Find(name)?.Value;

    /// <summary>Whether the attribute exists.</summary>
    /// <param name="name">The name.</param>
    /// <returns>True if present.</returns>
    public bool HasAttribute(string name) => Find(name) is not null;

    /// <summary>Sets an attribute.</summary>
    /// <param name="name">The name.</param>
    /// <param name="value">The value.</param>
    public void SetAttribute(string name, string value)
    {
        ArgumentNullException.ThrowIfNull(name);
        DomNames.ValidateAttributeName(name);
        value ??= string.Empty;
        DomAttribute? existing = Find(name);
        if (existing is null)
        {
            _attributes.Add(new DomAttribute(IsHtml ? DomNames.AsciiLower(name) : name, value));
            Changed(_attributes[^1], null, value);
        }
        else
        {
            string old = existing.Value;
            existing.Value = value;
            Changed(existing, old, value);
        }
    }

    /// <summary>Removes an attribute.</summary>
    /// <param name="name">The name.</param>
    public void RemoveAttribute(string name)
    {
        if (Find(name) is { } attribute)
        {
            _attributes.Remove(attribute);
            Changed(attribute, attribute.Value, null);
        }
    }

    /// <summary>Toggles a boolean attribute.</summary>
    /// <param name="name">The name.</param>
    /// <param name="force">Forces presence or absence.</param>
    /// <returns>Whether the attribute is now present.</returns>
    public bool ToggleAttribute(string name, bool? force = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        DomNames.ValidateAttributeName(name);
        bool present = HasAttribute(name);
        bool wanted = force ?? !present;
        if (wanted && !present)
        {
            SetAttribute(name, string.Empty);
        }
        else if (!wanted && present)
        {
            RemoveAttribute(name);
        }

        return wanted;
    }

    /// <summary>Sets or clears state flags. Focus flags also maintain <see cref="Document.FocusedElement"/>.</summary>
    /// <param name="flags">The flags.</param>
    /// <param name="value">Set or clear.</param>
    public void SetState(ElementState flags, bool value)
    {
        flags &= ~ElementState.FocusWithin;
        if ((flags & ElementState.Focus) != 0)
        {
            if (value)
            {
                NodeDocument.SetFocused(this);
            }
            else if (ReferenceEquals(NodeDocument.FocusedElement, this))
            {
                NodeDocument.SetFocused(null);
            }

            flags &= ~ElementState.Focus;
        }

        ChangeState(flags, value);
    }

    /// <summary>Sets the checkedness, overriding the attribute.</summary>
    /// <param name="value">Checked or not.</param>
    public void SetChecked(bool value)
    {
        ElementState old = State;
        State = (value ? State | ElementState.Checked : State & ~ElementState.Checked) | ElementState.CheckedDirty;
        if (old != State)
        {
            NodeDocument.StateChanged(this, old);
        }
    }

    /// <summary>Whether the selector list matches this element.</summary>
    /// <param name="selectors">The selectors.</param>
    /// <returns>Match result.</returns>
    public bool Matches(string selectors) => SelectorQuery.Compile(selectors).Matches(this, this);

    /// <summary>The closest inclusive ancestor matching the selectors.</summary>
    /// <param name="selectors">The selectors.</param>
    /// <returns>The element or null.</returns>
    public Element? Closest(string selectors)
    {
        SelectorQuery query = SelectorQuery.Compile(selectors);
        for (Element? e = this; e is not null; e = e.ParentElement)
        {
            if (query.Matches(e, this))
            {
                return e;
            }
        }

        return null;
    }

    internal void ChangeState(ElementState flags, bool value)
    {
        ElementState old = State;
        State = value ? State | flags : State & ~flags;
        if (old != State)
        {
            NodeDocument.StateChanged(this, old);
        }
    }

    internal void AddParsedAttribute(string name, string? prefix, HtmlNamespace ns, string value)
    {
        var attribute = new DomAttribute(name, value, prefix, ns);
        _attributes.Add(attribute);
        Changed(attribute, null, value);
    }

    internal override Node CloneShallow(Document document)
    {
        var copy = new Element(document, LocalName, Namespace, Prefix);
        foreach (DomAttribute a in _attributes)
        {
            copy.AddParsedAttribute(a.LocalName, a.Prefix, a.Namespace, a.Value);
        }

        copy.State = State & (ElementState.Checked | ElementState.CheckedDirty | ElementState.Indeterminate);
        return copy;
    }

    private static bool TryParseInteger(string? text, out int value)
    {
        // HTML "rules for parsing integers": leading ASCII whitespace, sign, digits; trailing garbage is ignored.
        value = 0;
        if (text is null)
        {
            return false;
        }

        ReadOnlySpan<char> s = text.AsSpan().TrimStart("\t\n\f\r ");
        int i = s.Length > 0 && s[0] is '-' or '+' ? 1 : 0;
        int end = i;
        while (end < s.Length && char.IsAsciiDigit(s[end]))
        {
            end++;
        }

        return end > i && int.TryParse(s[..end], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
    }

    private static HtmlElementKind KindOf(string name) => name switch
    {
        "a" => HtmlElementKind.Anchor,
        "area" => HtmlElementKind.Area,
        "body" => HtmlElementKind.Body,
        "button" => HtmlElementKind.Button,
        "details" => HtmlElementKind.Details,
        "dialog" => HtmlElementKind.Dialog,
        "fieldset" => HtmlElementKind.FieldSet,
        "form" => HtmlElementKind.Form,
        "head" => HtmlElementKind.Head,
        "html" => HtmlElementKind.Html,
        "input" => HtmlElementKind.Input,
        "label" => HtmlElementKind.Label,
        "legend" => HtmlElementKind.Legend,
        "optgroup" => HtmlElementKind.OptGroup,
        "option" => HtmlElementKind.Option,
        "select" => HtmlElementKind.Select,
        "summary" => HtmlElementKind.Summary,
        "template" => HtmlElementKind.Template,
        "textarea" => HtmlElementKind.TextArea,
        "bdi" => HtmlElementKind.Bdi,
        _ => HtmlElementKind.Other,
    };

    // First strong character. Right-to-left scripts are recognised by code-point block (Hebrew, Arabic, Syriac, Thaana, NKo
    // and the presentation forms); this approximates Bidi_Class R/AL until the bidi tables arrive (prompt 18).
    private TextDirectionality? AutoDirectionality()
    {
        if (Kind is HtmlElementKind.Input or HtmlElementKind.TextArea)
        {
            return FirstStrong(Kind == HtmlElementKind.Input ? GetAttribute("value") ?? string.Empty : TextContent ?? string.Empty);
        }

        Node? n = FirstChild;
        while (n is not null)
        {
            if (n is Text t && FirstStrong(t.Data) is { } found)
            {
                return found;
            }

            bool skip = n is Element e && (e.LocalName is "bdi" or "script" or "style" or "textarea" || e.HasAttribute("dir"));
            Node? next = skip ? null : n.FirstChild;
            for (Node? m = n; next is null && m is not null && !ReferenceEquals(m, this); m = m.ParentNode)
            {
                next = m.NextSibling;
            }

            n = next;
        }

        return null;
    }

    private static TextDirectionality? FirstStrong(string text)
    {
        foreach (Rune r in text.EnumerateRunes())
        {
            int c = r.Value;
            if (c is (>= 0x0590 and <= 0x08FF) or (>= 0xFB1D and <= 0xFDFF) or (>= 0xFE70 and <= 0xFEFF) or (>= 0x10800 and <= 0x10FFF) or (>= 0x1E800 and <= 0x1EFFF) or 0x200F)
            {
                if (Rune.IsLetter(r) || c == 0x200F)
                {
                    return TextDirectionality.Rtl;
                }
            }
            else if (Rune.IsLetter(r) || c == 0x200E)
            {
                return TextDirectionality.Ltr;
            }
        }

        return null;
    }

    private DomAttribute? Find(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        string key = IsHtml ? DomNames.AsciiLower(name) : name;
        foreach (DomAttribute a in _attributes)
        {
            if (string.Equals(a.Name, key, StringComparison.Ordinal))
            {
                return a;
            }
        }

        return null;
    }

    private void Changed(DomAttribute attribute, string? old, string? value)
    {
        if (attribute.Namespace == HtmlNamespace.None)
        {
            if (attribute.Name == "class")
            {
                _classes = DomTokenList.Split(value);
            }
            else if (attribute.Name == "id")
            {
                string? previous = IdValue;
                IdValue = string.IsNullOrEmpty(value) ? null : value;
                NodeDocument.IdChanged(this, previous, IdValue);
            }
        }

        NodeDocument.AttributeChanged(this, attribute.Name, old);
    }
}

/// <summary>An ordered set of space-separated tokens (<c>classList</c>).</summary>
public sealed class DomTokenList : IReadOnlyList<string>
{
    private readonly Element _element;
    private readonly string _attribute;

    internal DomTokenList(Element element, string attribute)
    {
        _element = element;
        _attribute = attribute;
    }

    /// <summary>The number of tokens.</summary>
    public int Count => Tokens().Length;

    /// <summary>The attribute value.</summary>
    public string Value
    {
        get => _element.GetAttribute(_attribute) ?? string.Empty;
        set => _element.SetAttribute(_attribute, value);
    }

    /// <summary>The token at an index.</summary>
    /// <param name="index">The index.</param>
    public string this[int index] => Tokens()[index];

    /// <summary>Whether the token is present.</summary>
    /// <param name="token">The token.</param>
    /// <returns>True if present.</returns>
    public bool Contains(string token) => Array.IndexOf(Tokens(), token) >= 0;

    /// <summary>Adds tokens.</summary>
    /// <param name="tokens">Tokens.</param>
    public void Add(params string[] tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        Array.ForEach(tokens, Validate);
        Update(Tokens().Concat(tokens).Distinct(StringComparer.Ordinal));
    }

    /// <summary>Removes tokens.</summary>
    /// <param name="tokens">Tokens.</param>
    public void Remove(params string[] tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        Array.ForEach(tokens, Validate);
        Update(Tokens().Except(tokens, StringComparer.Ordinal));
    }

    /// <summary>Toggles a token.</summary>
    /// <param name="token">The token.</param>
    /// <param name="force">Forces presence or absence.</param>
    /// <returns>Whether the token is now present.</returns>
    public bool Toggle(string token, bool? force = null)
    {
        Validate(token);
        if (Contains(token))
        {
            if (force == true)
            {
                return true;
            }

            Remove(token);
            return false;
        }

        if (force == false)
        {
            return false;
        }

        Add(token);
        return true;
    }

    /// <summary>Replaces a token.</summary>
    /// <param name="token">The old token.</param>
    /// <param name="newToken">The new token.</param>
    /// <returns>False when the old token is absent.</returns>
    public bool Replace(string token, string newToken)
    {
        if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(newToken))
        {
            throw new DomException("SyntaxError", "Empty token.");
        }

        Validate(token);
        Validate(newToken);
        if (!Contains(token))
        {
            return false;
        }

        Update(Tokens().Select(t => t == token ? newToken : t).Distinct(StringComparer.Ordinal));
        return true;
    }

    /// <inheritdoc/>
    public IEnumerator<string> GetEnumerator() => ((IEnumerable<string>)Tokens()).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    internal static string[] Split(string? value) => string.IsNullOrEmpty(value)
        ? []
        : value.Split(['\t', '\n', '\f', '\r', ' '], StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.Ordinal).ToArray();

    private static void Validate(string token)
    {
        if (string.IsNullOrEmpty(token))
        {
            throw new DomException("SyntaxError", "Empty token.");
        }

        if (token.AsSpan().IndexOfAny("\t\n\f\r ") >= 0)
        {
            throw new DomException("InvalidCharacterError", "Token contains whitespace.");
        }
    }

    private string[] Tokens() => Split(_element.GetAttribute(_attribute));

    private void Update(IEnumerable<string> tokens)
    {
        string value = string.Join(' ', tokens);
        if (value.Length > 0 || _element.HasAttribute(_attribute))
        {
            _element.SetAttribute(_attribute, value);
        }
    }
}

/// <summary>The <c>dataset</c> view of <c>data-*</c> attributes.</summary>
public sealed class DomStringMap
{
    private readonly Element _element;

    internal DomStringMap(Element element) => _element = element;

    /// <summary>The names in camel case.</summary>
    public IEnumerable<string> Keys => _element.Attributes
        .Where(a => a.Namespace == HtmlNamespace.None && a.Name.StartsWith("data-", StringComparison.Ordinal) && !a.Name.AsSpan(5).ContainsAnyInRange('A', 'Z'))
        .Select(a => ToCamel(a.Name));

    /// <summary>Gets (null when absent), sets, or removes (with null) a data attribute.</summary>
    /// <param name="name">Camel-case name.</param>
    public string? this[string name]
    {
        get => Keys.Contains(name, StringComparer.Ordinal) ? _element.GetAttribute(ToAttribute(name)) : null;
        set
        {
            if (value is null)
            {
                Remove(name);
                return;
            }

            ArgumentNullException.ThrowIfNull(name);
            for (int i = 0; i + 1 < name.Length; i++)
            {
                if (name[i] == '-' && char.IsAsciiLetterLower(name[i + 1]))
                {
                    throw new DomException("SyntaxError", "A dataset name cannot contain '-' followed by a lower-case letter.");
                }
            }

            _element.SetAttribute(ToAttribute(name), value);
        }
    }

    /// <summary>Removes a data attribute.</summary>
    /// <param name="name">Camel-case name.</param>
    public void Remove(string name) => _element.RemoveAttribute(ToAttribute(name));

    private static string ToCamel(string attribute)
    {
        var sb = new StringBuilder();
        for (int i = 5; i < attribute.Length; i++)
        {
            if (attribute[i] == '-' && i + 1 < attribute.Length && char.IsAsciiLetterLower(attribute[i + 1]))
            {
                sb.Append(char.ToUpperInvariant(attribute[++i]));
            }
            else
            {
                sb.Append(attribute[i]);
            }
        }

        return sb.ToString();
    }

    private static string ToAttribute(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var sb = new StringBuilder("data-");
        foreach (char c in name)
        {
            if (char.IsAsciiLetterUpper(c))
            {
                sb.Append('-').Append((char)(c | 0x20));
            }
            else
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }
}

/// <summary>Holder of the <c>style</c> attribute. Property-level access arrives with Kweb.Style.</summary>
public sealed class CssStyleDeclaration
{
    private readonly Element _element;

    internal CssStyleDeclaration(Element element) => _element = element;

    /// <summary>The text of the <c>style</c> attribute.</summary>
    public string CssText
    {
        get => _element.GetAttribute("style") ?? string.Empty;
        set => _element.SetAttribute("style", value);
    }
}
