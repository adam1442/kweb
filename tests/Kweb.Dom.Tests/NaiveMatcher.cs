using Kweb.Syntax.Css;

namespace Kweb.Dom.Tests;

// Literal reading of Selectors 4: a complex selector matches the set of elements reachable left to right.
internal static class NaiveMatcher
{
    public static HashSet<Element> Match(CssSelectorList list, Document document) =>
        list.Selectors.SelectMany(s => Match(s, document, null)).ToHashSet();

    private static HashSet<Element> Match(CssComplexSelector selector, Document document, Element? anchor)
    {
        List<Element> all = document.DescendantElements().ToList();
        HashSet<Element> current = all.Where(e => Compound(selector.Compounds[0], e, document)).ToHashSet();
        if (anchor is not null)
        {
            current.RemoveWhere(e => !Related(anchor, selector.LeadingCombinator ?? CssCombinator.Descendant, e));
        }

        for (int i = 1; i < selector.Compounds.Length; i++)
        {
            CssCombinator combinator = selector.Combinators[i - 1];
            HashSet<Element> previous = current;
            current = all.Where(e => Compound(selector.Compounds[i], e, document) && previous.Any(p => Related(p, combinator, e))).ToHashSet();
        }

        return current;
    }

    private static List<Element> Siblings(Element e) => e.ParentNode!.Children.ToList();

    private static bool Related(Element left, CssCombinator combinator, Element right)
    {
        if (combinator == CssCombinator.Child)
        {
            return right.ParentNode == left;
        }

        if (combinator == CssCombinator.Descendant)
        {
            return left != right && left.Contains(right);
        }

        if (left.ParentNode != right.ParentNode)
        {
            return false;
        }

        List<Element> siblings = Siblings(left);
        int distance = siblings.IndexOf(right) - siblings.IndexOf(left);
        return combinator == CssCombinator.NextSibling ? distance == 1 : distance > 0;
    }

    private static bool Compound(CssCompoundSelector compound, Element e, Document document) => compound.Parts.All(p => Simple(p, e, document));

    private static bool Simple(CssSimpleSelector part, Element e, Document document)
    {
        switch (part)
        {
            case CssTypeSelector t:
                return t.IsUniversal || e.LocalName == t.LocalName;
            case CssClassSelector c:
                return e.ClassList.Contains(c.Name);
            case CssIdSelector i:
                return e.GetAttribute("id") == i.Name;
            case CssAttributeSelector a:
                string? value = e.GetAttribute(a.Name);
                if (value is null)
                {
                    return false;
                }

                string wanted = a.Value ?? string.Empty;
                if (a.CaseFlag == CssAttributeCase.Insensitive || a.Name == "type")
                {
                    value = value.ToUpperInvariant();
                    wanted = wanted.ToUpperInvariant();
                }

                return a.Match switch
                {
                    CssAttributeMatch.Exists => true,
                    CssAttributeMatch.Equals => value == wanted,
                    CssAttributeMatch.Includes => value.Split(' ').Contains(wanted) && wanted.Length > 0,
                    CssAttributeMatch.DashMatch => value == wanted || value.StartsWith(wanted + "-", StringComparison.Ordinal),
                    CssAttributeMatch.Prefix => wanted.Length > 0 && value.StartsWith(wanted, StringComparison.Ordinal),
                    CssAttributeMatch.Suffix => wanted.Length > 0 && value.EndsWith(wanted, StringComparison.Ordinal),
                    _ => wanted.Length > 0 && value.Contains(wanted, StringComparison.Ordinal),
                };
            case CssPseudoClassSelector p:
                return Pseudo(p, e, document);
            default:
                throw new InvalidOperationException("Unexpected selector " + part);
        }
    }

    private static bool Pseudo(CssPseudoClassSelector p, Element e, Document document)
    {
        List<Element> siblings = Siblings(e);
        List<Element> ofType = siblings.Where(s => s.LocalName == e.LocalName).ToList();
        if (p.Nth is { } nth)
        {
            List<Element> pool = p.Name.EndsWith("of-type", StringComparison.Ordinal) ? ofType : siblings;
            if (p.Selectors is { } of)
            {
                HashSet<Element> matched = Match(of, document);
                pool = pool.Where(matched.Contains).ToList();
            }

            int position = pool.IndexOf(e);
            if (position < 0)
            {
                return false;
            }

            int index = p.Name.Contains("last", StringComparison.Ordinal) ? pool.Count - position : position + 1;
            return Enumerable.Range(0, 200).Any(n => (nth.A * n) + nth.B == index);
        }

        switch (p.Name)
        {
            case "is" or "where":
                return Match(p.Selectors!, document).Contains(e);
            case "not":
                return !Match(p.Selectors!, document).Contains(e);
            case "has":
                return p.Selectors!.Selectors.Any(s => Match(s, document, e).Count > 0);
            case "first-child":
                return siblings[0] == e;
            case "last-child":
                return siblings[^1] == e;
            case "only-child":
                return siblings.Count == 1;
            case "first-of-type":
                return ofType[0] == e;
            case "last-of-type":
                return ofType[^1] == e;
            case "only-of-type":
                return ofType.Count == 1;
            case "empty":
                return !e.ChildNodes.Any(c => c is Element or Text);
            case "root":
                return e.ParentNode == document;
            case "link":
                return e.LocalName == "a" && e.HasAttribute("href");
            case "checked":
                return e.LocalName == "input" && e.GetAttribute("type") == "checkbox" && e.HasAttribute("checked");
            case "disabled":
                return CanDisable(e) && Disabled(e);
            case "enabled":
                return CanDisable(e) && !Disabled(e);
            case "lang":
                string? lang = Ancestors(e).Select(a => a.GetAttribute("lang")).FirstOrDefault(l => l is not null);
                return lang is "en" or "en-GB";
            case "hover":
                return (e.State & ElementState.Hover) != 0;
            case "focus":
                return document.FocusedElement == e;
            case "focus-within":
                return document.FocusedElement is { } focused && e.Contains(focused);
            default:
                throw new InvalidOperationException("Unexpected pseudo-class " + p.Name);
        }
    }

    private static IEnumerable<Element> Ancestors(Element e)
    {
        for (Element? x = e; x is not null; x = x.ParentElement)
        {
            yield return x;
        }
    }

    private static bool CanDisable(Element e) => e.LocalName is "input" or "fieldset";

    private static bool Disabled(Element e) => e.HasAttribute("disabled") || Ancestors(e).Skip(1).Any(a =>
        a.LocalName == "fieldset" && a.HasAttribute("disabled")
        && !(a.Children.FirstOrDefault(c => c.LocalName == "legend") is { } legend && legend.Contains(e)));
}
