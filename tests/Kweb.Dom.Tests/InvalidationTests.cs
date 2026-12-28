using Kweb.Dom.Selectors;
using Kweb.Syntax.Css;

namespace Kweb.Dom.Tests;

public sealed class InvalidationTests
{
    public static TheoryData<int, bool> Seeds
    {
        get
        {
            var data = new TheoryData<int, bool>();
            for (int i = 0; i < 100; i++)
            {
                data.Add(i, i % 2 == 0);
            }

            return data;
        }
    }

    // Oracle: recompute everything; every element whose result changed must be in the invalidated set.
    [Theory]
    [MemberData(nameof(Seeds))]
    public void Invalidation_covers_every_change(int seed, bool allowHas)
    {
        var random = new RandomDom(seed, allowHas);
        Document document = random.Tree(25);
        var sets = new InvalidationSets();
        var queries = new List<(string Text, SelectorQuery Query)>();
        for (int i = 0; i < 25; i++)
        {
            string text = random.Selector();
            CssSelectorList list = CssSelectors.Parse(text)!;
            sets.Add(list);
            queries.Add((text, SelectorQuery.Compile(list)));
        }

        var recorder = new Recorder();
        document.AddObserver(recorder);
        for (int step = 0; step < 60; step++)
        {
            Dictionary<Element, string> before = Snapshot(document, queries);
            List<Element> elements = before.Keys.ToList();
            Element target = random.Pick(elements);
            switch (random.Next(10))
            {
                case 0:
                    target.SetState(ElementState.Hover, (target.State & ElementState.Hover) == 0);
                    break;
                case 1:
                    target.SetState(ElementState.Focus, true);
                    break;
                case 2 when target != document.DocumentElement:
                    target.Remove();
                    break;
                case 3 when elements.Count < 40:
                    Element added = document.CreateElement("span");
                    random.Decorate(added);
                    target.InsertBefore(added, target.FirstChild);
                    break;
                case 4:
                    if (target.FirstChild is Text text)
                    {
                        text.Remove();
                    }
                    else
                    {
                        target.Prepend("t");
                    }

                    break;
                default:
                    random.Decorate(target);
                    break;
            }

            var invalid = new HashSet<Element>();
            recorder.Batch.Clear();
            document.FlushMutations();
            foreach (DomMutation mutation in recorder.Batch)
            {
                invalid.UnionWith(sets.For(mutation));
            }

            foreach ((Element element, string result) in Snapshot(document, queries))
            {
                string old = before.TryGetValue(element, out string? value) ? value : "new";
                if (old != result && !invalid.Contains(element))
                {
                    Assert.Fail($"seed {seed} step {step}: {element.OuterHtml} {old} -> {result}; selectors: "
                        + string.Join(" | ", queries.Select(q => q.Text).Where((_, i) => old.Length > i && old[i] != result[i])));
                }
            }
        }
    }

    [Fact]
    public void Invalidation_is_narrow_for_simple_selectors()
    {
        Document document = new RandomDom(1).Tree(1);
        Element root = document.DocumentElement!;
        root.InnerHtml = "<ul><li class=k><b></b></li><li></li></ul><p><em></em></p>";
        var sets = new InvalidationSets();
        sets.Add(CssSelectors.Parse(".on > b, .on + li")!);
        Element li = root.QuerySelector("li")!;
        li.ClassList.Add("on");
        Assert.Equal(new[] { "b", "li" }, sets.ForAttribute(li, "class", "k").Select(e => e.LocalName).Order());
        li.ClassList.Add("unused");
        Assert.Empty(sets.ForAttribute(li, "class", "k on"));
        Assert.Empty(sets.ForState(li, ElementState.Hover));
    }

    [Fact]
    public void Direction_changes_on_a_descendant_invalidate_dir_auto_ancestors()
    {
        Document document = new RandomDom(1).Tree(1);
        Element root = document.DocumentElement!;
        root.InnerHtml = "<div dir=auto><b>\u05d0</b><i>a</i></div>";
        var sets = new InvalidationSets();
        sets.Add(CssSelectors.Parse(":dir(rtl)")!);
        Element div = root.QuerySelector("div")!;
        Assert.True(div.Matches(":dir(rtl)"));
        Element b = root.QuerySelector("b")!;
        b.SetAttribute("dir", "rtl");
        Assert.False(div.Matches(":dir(rtl)"));
        Assert.Contains(div, sets.ForAttribute(b, "dir", null));
    }

    private static Dictionary<Element, string> Snapshot(Document document, List<(string Text, SelectorQuery Query)> queries) =>
        document.DescendantElements().ToDictionary(e => e, e => string.Concat(queries.Select(q => q.Query.Matches(e, (Element?)null) ? '1' : '0')));

    private sealed class Recorder : IDomObserver
    {
        public List<DomMutation> Batch { get; } = [];

        public void OnMutations(IReadOnlyList<DomMutation> mutations) => Batch.AddRange(mutations);
    }
}
