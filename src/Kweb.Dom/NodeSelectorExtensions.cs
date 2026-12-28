using Kweb.Dom.Selectors;

namespace Kweb.Dom;

/// <summary><c>querySelector</c> on any node.</summary>
public static class NodeSelectorExtensions
{
    /// <summary>The first descendant matching the selectors.</summary>
    /// <param name="root">The root.</param>
    /// <param name="selectors">The selectors.</param>
    /// <returns>The element or null.</returns>
    public static Element? QuerySelector(this Node root, string selectors) => SelectorQuery.Compile(selectors).QueryFirst(root);

    /// <summary>All descendants matching the selectors.</summary>
    /// <param name="root">The root.</param>
    /// <param name="selectors">The selectors.</param>
    /// <returns>A static list.</returns>
    public static IReadOnlyList<Element> QuerySelectorAll(this Node root, string selectors) => SelectorQuery.Compile(selectors).QueryAll(root);
}
