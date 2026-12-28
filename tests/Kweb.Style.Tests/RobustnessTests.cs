using System.Text;
using Xunit;
using static Kweb.Style.Tests.Util;

namespace Kweb.Style.Tests;

public class RobustnessTests
{
    [Theory]
    [InlineData("box-shadow", "1px 1px red", ", ", 100)]
    [InlineData("font-family", "a", ", ", 200)]
    [InlineData("grid-template-columns", "10px", " ", 100)]
    [InlineData("transform", "rotate(1deg)", " ", 100)]
    [InlineData("background-image", "url(\"a\")", ", ", 100)]
    public void Long_lists_are_accepted(string property, string item, string separator, int count)
    {
        string value = string.Join(separator, Enumerable.Repeat(item, count));
        var (d, e) = Load("<div id=t></div>", $"#t {{ {property}: {value} }}");
        Assert.NotEqual(string.Empty, e.GetResolvedValue(d.GetElementById("t")!, property));
        Assert.Empty(e.Diagnostics);
    }

    // Behaves the same on a small caller stack (Windows threads are smaller than Linux ones).
    [Theory]
    [InlineData("box-shadow", "1px 1px red", ", ")]
    [InlineData("grid-template-columns", "10px", " ")]
    [InlineData("background-image", "none", ", ")]
    public void Very_long_lists_do_not_depend_on_the_caller_stack(string property, string item, string separator)
    {
        string value = string.Join(separator, Enumerable.Repeat(item, 1000));
        CssValue? parsed = null;
        var thread = new Thread(() => parsed = ValueParser.Parse(PropertyRegistry.Find(property)!, Shorthands.Tokens(value)), 256 * 1024);
        thread.Start();
        thread.Join();
        Assert.NotNull(parsed);
    }

    // Random declarations built from fragments never throw, in any supported property.
    [Fact]
    public void Fuzzed_declarations_never_throw()
    {
        string[] fragments =
        [
            "1px", "0", "-1", "2.5", "50%", "1em", "1s", "90deg", "1fr", "red", "#abc", "\"s\"", "url(x)", "auto", "none", "inherit", "revert", "revert-layer",
            "a", "--x", "/", ",", " ", " ", " ", " ", "(", ")", "[", "]", "{", "}", "!important", ";", "calc(", "min(", "var(--x", "var(--y,", "env(", "rgb(",
            "color-mix(in srgb,", "linear-gradient(", "repeat(", "span", "solid", "bold", "serif", "currentcolor", "auto-flow", "infinity", "from", "none", "attr(",
        ];
        string[] properties = [.. PropertyRegistry.All.Where(p => p.Supported).Select(p => p.Name), "all", "--x", "--y"];
        var random = new Random(11);
        for (int round = 0; round < 300; round++)
        {
            var css = new StringBuilder("#p { --x: 1px } #t {");
            for (int i = 0; i < 40; i++)
            {
                css.Append(properties[random.Next(properties.Length)]).Append(':');
                for (int k = random.Next(1, 7); k > 0; k--)
                {
                    css.Append(fragments[random.Next(fragments.Length)]).Append(random.Next(2) == 0 ? " " : string.Empty);
                }

                css.Append(';');
            }

            string text = css.Append('}').ToString();
            var (d, e) = Load("<div id=p><div id=t></div></div>", text);
            var style = e.GetComputedStyle(d.GetElementById("t")!)!;
            foreach (string name in properties)
            {
                Assert.NotNull(style.GetPropertyValue(name));
                Assert.NotNull(e.GetResolvedValue(d.GetElementById("t")!, name));
            }
        }
    }
}
