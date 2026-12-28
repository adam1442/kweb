using Kweb.Dom.Selectors;
using Kweb.Syntax.Css;

namespace Kweb.Dom.Tests;

public sealed class DifferentialTests
{
    public static TheoryData<int> Seeds => new(Enumerable.Range(0, 100));

    // 100 seeds x 5 trees x 20 selectors = 10 000 (tree, selector) pairs, each compared on every element.
    [Theory]
    [MemberData(nameof(Seeds))]
    public void Optimised_matcher_and_rule_index_agree_with_the_naive_matcher(int seed)
    {
        var random = new RandomDom(seed);
        for (int tree = 0; tree < 5; tree++)
        {
            Document document = random.Tree(2 + random.Next(18));
            List<Element> elements = document.DescendantElements().ToList();
            elements[random.Next(elements.Count)].SetState(ElementState.Hover, true);
            elements[random.Next(elements.Count)].SetState(ElementState.Focus, true);
            var index = new RuleIndex<int>();
            var expected = new List<HashSet<Element>>();
            for (int i = 0; i < 20; i++)
            {
                string text = random.Selector();
                CssSelectorList list = CssSelectors.Parse(text) ?? throw new InvalidOperationException("Generator produced " + text);
                expected.Add(NaiveMatcher.Match(list, document));
                SelectorQuery query = SelectorQuery.Compile(list);
                foreach (Element e in elements)
                {
                    Assert.True(expected[i].Contains(e) == query.Matches(e, (Element?)null), $"{text} on {e.OuterHtml} in {document.DocumentElement!.OuterHtml}");
                }

                index.Add(list, i);
            }

            var seen = new List<Element>();
            index.MatchTree(document, (e, matches) =>
            {
                seen.Add(e);
                IEnumerable<int> wanted = Enumerable.Range(0, 20).Where(i => expected[i].Contains(e));
                Assert.Equal(wanted, matches.Select(m => m.Data).Distinct());
            });
            Assert.Equal(elements, seen);
        }
    }
}
