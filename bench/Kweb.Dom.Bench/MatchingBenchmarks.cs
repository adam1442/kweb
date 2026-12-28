using BenchmarkDotNet.Attributes;
using Kweb.Dom.Selectors;
using Kweb.Syntax.Css;

namespace Kweb.Dom.Bench;

/// <summary>Matches every rule of a generated stylesheet against every element of a generated page.</summary>
[MemoryDiagnoser]
public class MatchingBenchmarks
{
    /// <summary>Rules and elements.</summary>
    public const int Size = 5000;

    private static readonly string[] Tags = ["div", "span", "p", "a", "li", "ul", "section", "button"];
    private readonly RuleIndex<int> _index = new();
    private Document _document = new();
    private List<Element> _elements = [];
    private readonly List<RuleMatch<int>> _matches = [];

    /// <summary>Builds the page and the rules (seeded).</summary>
    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(5);
        string Class() => "c" + random.Next(800);
        string Tag() => Tags[random.Next(Tags.Length)];
        var elements = new List<Element> { _document.AppendChild(_document.CreateElement("html")) };
        while (elements.Count < Size)
        {
            // Prefer recent parents: depth of a few dozen, like a real page.
            Element parent = elements[Math.Max(0, elements.Count - 1 - random.Next(40))];
            Element e = parent.AppendChild(_document.CreateElement(Tag()));
            e.ClassName = Class() + " " + Class();
            if (random.Next(20) == 0)
            {
                e.Id = "i" + random.Next(500);
            }

            elements.Add(e);
        }

        for (int i = 0; i < Size; i++)
        {
            string selector = random.Next(10) switch
            {
                0 => "." + Class(),
                1 => Tag() + "." + Class(),
                2 => "." + Class() + " ." + Class(),
                3 => "." + Class() + " > " + Tag(),
                4 => "#i" + random.Next(500) + " ." + Class(),
                5 => "." + Class() + ":hover",
                6 => "." + Class() + " + ." + Class(),
                7 => "." + Class() + " " + Tag() + " ." + Class(),
                8 => Tag() + "." + Class() + ":first-child",
                _ => "." + Class() + " ." + Class() + " " + Tag(),
            };
            _index.Add(CssSelectors.Parse(selector)!, i);
        }

        _elements = [.. _document.DescendantElements()];
    }

    /// <summary>Tree walk with the ancestor filter.</summary>
    /// <returns>Total matches.</returns>
    [Benchmark]
    public int IndexWithFilter()
    {
        int total = 0;
        _index.MatchTree(_document, (_, m) => total += m.Count);
        return total;
    }

    /// <summary>Each element on its own, without the filter.</summary>
    /// <returns>Total matches.</returns>
    [Benchmark]
    public int IndexWithoutFilter()
    {
        int total = 0;
        foreach (Element e in _elements)
        {
            _matches.Clear();
            _index.Match(e, _matches);
            total += _matches.Count;
        }

        return total;
    }
}
