using System.Text;

namespace Kweb.Syntax.Css;

/// <summary>CSSOM "serialize a selector" (<c>selectorText</c>).</summary>
internal static class CssSelectorSerializer
{
    public static void Write(CssSelectorNode node, StringBuilder sb)
    {
        switch (node)
        {
            case CssSelectorList list:
                for (int i = 0; i < list.Selectors.Length; i++)
                {
                    if (i > 0)
                    {
                        sb.Append(", ");
                    }

                    Write(list.Selectors[i], sb);
                }

                break;
            case CssComplexSelector c:
                WriteComplex(c, sb);
                break;
            case CssCompoundSelector comp:
                foreach (CssSimpleSelector p in comp.Parts)
                {
                    Write(p, sb);
                }

                break;
            case CssTypeSelector t:
                if (t.Namespace is not null)
                {
                    sb.Append(t.Namespace == "*" ? "*" : CssSerializer.SerializeIdentifier(t.Namespace)).Append('|');
                }

                sb.Append(t.IsUniversal ? "*" : CssSerializer.SerializeIdentifier(t.LocalName));
                break;
            case CssClassSelector cls:
                sb.Append('.');
                CssSerializer.AppendIdentifier(sb, cls.Name);
                break;
            case CssIdSelector id:
                sb.Append('#');
                CssSerializer.AppendIdentifier(sb, id.Name);
                break;
            case CssNestingSelector:
                sb.Append('&');
                break;
            case CssAttributeSelector a:
                WriteAttribute(a, sb);
                break;
            case CssPseudoClassSelector pc:
                WritePseudoClass(pc, sb);
                break;
            case CssPseudoElementSelector pe:
                sb.Append("::");
                sb.Append(pe.Name);
                if (pe.IsFunctional)
                {
                    sb.Append('(');
                    if (pe.Selectors is not null)
                    {
                        Write(pe.Selectors, sb);
                    }
                    else
                    {
                        CssSerializer.AppendValues(sb, pe.RawArguments);
                    }

                    sb.Append(')');
                }

                break;
        }
    }

    private static void WriteComplex(CssComplexSelector c, StringBuilder sb)
    {
        if (c.IsImplicitlyNested)
        {
            sb.Append('&');
            if (c.LeadingCombinator is { } lc)
            {
                sb.Append(' ').Append(Symbol(lc));
            }

            sb.Append(' ');
        }
        else if (c.LeadingCombinator is { } l)
        {
            sb.Append(Symbol(l)).Append(' ');
        }

        for (int i = 0; i < c.Compounds.Length; i++)
        {
            if (i > 0)
            {
                CssCombinator comb = c.Combinators[i - 1];
                if (comb == CssCombinator.Descendant)
                {
                    sb.Append(' ');
                }
                else
                {
                    sb.Append(' ').Append(Symbol(comb)).Append(' ');
                }
            }

            Write(c.Compounds[i], sb);
        }
    }

    private static string Symbol(CssCombinator c) => c switch
    {
        CssCombinator.Child => ">",
        CssCombinator.NextSibling => "+",
        CssCombinator.SubsequentSibling => "~",
        CssCombinator.Column => "||",
        _ => string.Empty,
    };

    private static void WriteAttribute(CssAttributeSelector a, StringBuilder sb)
    {
        sb.Append('[');
        if (a.Namespace is not null)
        {
            sb.Append(a.Namespace == "*" ? "*" : CssSerializer.SerializeIdentifier(a.Namespace)).Append('|');
        }

        CssSerializer.AppendIdentifier(sb, a.Name);
        if (a.Match != CssAttributeMatch.Exists)
        {
            sb.Append(a.Match switch
            {
                CssAttributeMatch.Includes => "~=",
                CssAttributeMatch.DashMatch => "|=",
                CssAttributeMatch.Prefix => "^=",
                CssAttributeMatch.Suffix => "$=",
                CssAttributeMatch.Substring => "*=",
                _ => "=",
            });
            CssSerializer.AppendString(sb, a.Value ?? string.Empty);
            if (a.CaseFlag != CssAttributeCase.Default)
            {
                sb.Append(a.CaseFlag == CssAttributeCase.Insensitive ? " i" : " s");
            }
        }

        sb.Append(']');
    }

    private static void WritePseudoClass(CssPseudoClassSelector pc, StringBuilder sb)
    {
        sb.Append(':').Append(pc.Name);
        if (!pc.IsFunctional)
        {
            return;
        }

        sb.Append('(');
        if (pc.Nth is { } nth)
        {
            sb.Append(nth.ToString());
            if (pc.Selectors is not null)
            {
                sb.Append(" of ");
                Write(pc.Selectors, sb);
            }
        }
        else if (pc.Selectors is not null)
        {
            Write(pc.Selectors, sb);
        }
        else
        {
            CssSerializer.AppendValues(sb, pc.RawArguments);
        }

        sb.Append(')');
    }
}

/// <summary>Specificity calculation (Selectors 4 §17, with the nesting selector rule of CSS Nesting 1 §4).</summary>
internal static class CssSpecificityCalculator
{
    public static CssSpecificity MaxOf(CssSelectorList? list, CssSelectorList? parent)
    {
        CssSpecificity max = CssSpecificity.Zero;
        if (list is null)
        {
            return max;
        }

        foreach (CssComplexSelector c in list.Selectors)
        {
            max = CssSpecificity.Max(max, Of(c, parent));
        }

        return max;
    }

    public static CssSpecificity Of(CssComplexSelector sel, CssSelectorList? parent)
    {
        CssSpecificity s = sel.IsImplicitlyNested ? MaxOf(parent, null) : CssSpecificity.Zero;
        foreach (CssCompoundSelector comp in sel.Compounds)
        {
            foreach (CssSimpleSelector p in comp.Parts)
            {
                s += Of(p, parent);
            }
        }

        return s;
    }

    private static CssSpecificity Of(CssSimpleSelector p, CssSelectorList? parent) => p switch
    {
        CssTypeSelector t => t.IsUniversal ? default : new CssSpecificity(0, 0, 1),
        CssIdSelector => new CssSpecificity(1, 0, 0),
        CssClassSelector or CssAttributeSelector => new CssSpecificity(0, 1, 0),
        CssNestingSelector => MaxOf(parent, null),
        CssPseudoElementSelector pe => new CssSpecificity(0, 0, 1) + (pe.Name == "slotted" ? MaxOf(pe.Selectors, parent) : default),
        CssPseudoClassSelector pc => pc.Name switch
        {
            "where" => default,
            "is" or "not" or "has" => MaxOf(pc.Selectors, parent),
            _ => new CssSpecificity(0, 1, 0) + MaxOf(pc.Selectors, parent),
        },
        _ => default,
    };
}
