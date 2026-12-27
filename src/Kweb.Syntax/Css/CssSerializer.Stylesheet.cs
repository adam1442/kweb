using System.Collections.Immutable;
using System.Text;

namespace Kweb.Syntax.Css;

/// <summary>Output style of the style sheet serializer.</summary>
public enum CssSerializationStyle
{
    /// <summary>No optional whitespace, no trailing semicolons.</summary>
    Minimal,

    /// <summary>Two-space indentation, one declaration or rule per line.</summary>
    Pretty,
}

public static partial class CssSerializer
{
    /// <summary>Serializes a style sheet; <c>Serialize(Parse(Serialize(Parse(x))))</c> equals <c>Serialize(Parse(x))</c>.</summary>
    public static string Serialize(CssStylesheetSyntax stylesheet, CssSerializationStyle style)
    {
        ArgumentNullException.ThrowIfNull(stylesheet);
        var w = new StylesheetWriter(style);
        w.Rules(stylesheet.Rules.Cast<CssBlockItemSyntax>().ToImmutableArray(), 0, top: true);
        return w.ToString();
    }

    private sealed class StylesheetWriter(CssSerializationStyle style)
    {
        private readonly StringBuilder _sb = new();
        private readonly bool _pretty = style == CssSerializationStyle.Pretty;

        public override string ToString() => _sb.ToString();

        public void Rules(ImmutableArray<CssBlockItemSyntax> items, int depth, bool top)
        {
            bool firstItem = true;
            foreach (CssBlockItemSyntax item in items)
            {
                if (_pretty && !firstItem && top)
                {
                    _sb.Append('\n');
                }

                firstItem = false;
                Item(item, depth, last: false);
            }
        }

        private void Indent(int depth)
        {
            if (_pretty)
            {
                _sb.Append(' ', depth * 2);
            }
        }

        private void Newline()
        {
            if (_pretty)
            {
                _sb.Append('\n');
            }
        }

        private void Block(ImmutableArray<CssBlockItemSyntax> items, int depth)
        {
            if (items.Length == 0)
            {
                _sb.Append(_pretty ? "{}" : "{}");
                Newline();
                return;
            }

            _sb.Append('{');
            Newline();
            for (int i = 0; i < items.Length; i++)
            {
                Item(items[i], depth + 1, last: i == items.Length - 1);
            }

            Indent(depth);
            _sb.Append('}');
            Newline();
        }

        private void Item(CssBlockItemSyntax item, int depth, bool last)
        {
            Indent(depth);
            switch (item)
            {
                case CssDeclarationSyntax d:
                    AppendIdentifier(_sb, d.Name);
                    _sb.Append(':');
                    if (_pretty && d.Value.Length > 0)
                    {
                        _sb.Append(' ');
                    }

                    if (d.IsCustomProperty && d.OriginalValueText is { } orig)
                    {
                        AppendValues(_sb, d.Value);
                        _ = orig;
                    }
                    else
                    {
                        AppendValues(_sb, d.Value);
                    }

                    if (d.Important)
                    {
                        _sb.Append(_pretty ? " !important" : "!important");
                    }

                    if (!last || _pretty)
                    {
                        _sb.Append(';');
                    }

                    Newline();
                    break;
                case CssStyleRuleSyntax s:
                    _sb.Append(s.Selectors.ToString());
                    _sb.Append(_pretty ? " " : string.Empty);
                    Block(s.Items, depth);
                    break;
                case CssKeyframeRuleSyntax k:
                    AppendValues(_sb, Trim(k.Prelude));
                    _sb.Append(_pretty ? " " : string.Empty);
                    Block(k.Items, depth);
                    break;
                case CssAtRuleSyntax a:
                    AtRule(a, depth, last);
                    break;
            }
        }

        private void AtRule(CssAtRuleSyntax a, int depth, bool last)
        {
            if (a is CssCharsetRuleSyntax cs)
            {
                _sb.Append("@charset ");
                AppendString(_sb, cs.Encoding);
                _sb.Append(';');
                Newline();
                return;
            }

            _sb.Append('@');
            AppendIdentifier(_sb, a.Name);
            var prelude = Trim(a.Prelude);
            if (prelude.Length > 0)
            {
                _sb.Append(' ');
                AppendValues(_sb, prelude);
            }

            if (!a.HasBlock)
            {
                _sb.Append(';');
                Newline();
                return;
            }

            _sb.Append(_pretty || prelude.Length == 0 ? string.Empty : string.Empty);
            if (_pretty)
            {
                _sb.Append(' ');
            }

            switch (a)
            {
                case CssGroupRuleSyntax g:
                    Block(g.Items, depth);
                    break;
                case CssDeclarationBlockRuleSyntax b:
                    Block(b.Items, depth);
                    break;
                case CssKeyframesRuleSyntax k:
                    Block([.. k.Keyframes], depth);
                    break;
                case CssUnknownAtRuleSyntax u:
                    _sb.Append('{');
                    AppendValues(_sb, u.Block!.Value);
                    _sb.Append('}');
                    Newline();
                    break;
                default:
                    _sb.Append("{}");
                    Newline();
                    break;
            }

            _ = last;
        }
    }
}
