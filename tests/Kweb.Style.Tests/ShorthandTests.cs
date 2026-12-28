using System.Collections.Immutable;
using Kweb.Syntax.Css;
using Xunit;
using static Kweb.Style.Tests.Util;

namespace Kweb.Style.Tests;

public class ShorthandTests
{
    // css-box-4, css-backgrounds-3, css-fonts-4, css-flexbox-1 §7.1, css-grid-2 §7-8, css-ui-4, css-lists-3, css-transitions-1, css-animations-1.
    [Theory]
    [InlineData("margin: 1px", "margin-left", "1px")]
    [InlineData("margin: 1px 2px", "margin", "1px 2px")]
    [InlineData("margin: 1px 2px 3px", "margin-left", "2px")]
    [InlineData("margin: 1px 2px 3px 4px", "margin", "1px 2px 3px 4px")]
    [InlineData("margin: 10px auto", "margin-right", "auto")]
    [InlineData("padding: 1em", "padding-top", "16px")]
    [InlineData("inset: 1px 2px", "right", "2px")]
    [InlineData("border: 1px solid red", "border-left-color", "rgb(255, 0, 0)")]
    [InlineData("border: solid", "border-top-width", "3px")]
    [InlineData("border: 2px solid", "border", "2px solid rgb(0, 0, 0)")]
    [InlineData("border-top: red dotted 4px", "border-top-width", "4px")]
    [InlineData("border-width: 1px 2px; border-style: solid", "border-width", "1px 2px")]
    [InlineData("border-radius: 1px 2px / 3px", "border-top-right-radius", "2px 3px")]
    [InlineData("border-radius: 5px", "border-radius", "5px")]
    [InlineData("outline: 2px dashed blue", "outline-style", "dashed")]
    [InlineData("background: red", "background-color", "rgb(255, 0, 0)")]
    [InlineData("background: url(a.png) no-repeat left top / cover, linear-gradient(red, blue) #fff", "background-repeat", "no-repeat, repeat")]
    [InlineData("background: url(a.png) no-repeat left top / cover, linear-gradient(red, blue) #fff", "background-size", "cover, auto")]
    [InlineData("background: url(a.png) no-repeat left top / cover, linear-gradient(red, blue) #fff", "background-color", "rgb(255, 255, 255)")]
    [InlineData("background: content-box red", "background-clip", "content-box")]
    [InlineData("font: italic bold 20px/1.5 serif", "font-weight", "700")]
    [InlineData("font: italic bold 20px/1.5 serif", "line-height", "30px")]
    [InlineData("font: italic bold 20px/1.5 serif", "font-style", "italic")]
    [InlineData("font: 12px \"Noto Sans\", sans-serif", "font-family", "\"Noto Sans\", sans-serif")]
    [InlineData("font: 12px monospace", "font-size", "12px")]
    [InlineData("flex: 1", "flex", "1 1 0%")]
    [InlineData("flex: 2 3", "flex", "2 3 0%")]
    [InlineData("flex: auto", "flex", "1 1 auto")]
    [InlineData("flex: none", "flex", "0 0 auto")]
    [InlineData("flex: 10px", "flex", "1 1 10px")]
    [InlineData("flex: 0 0 50%", "flex-basis", "50%")]
    [InlineData("flex-flow: column wrap", "flex-wrap", "wrap")]
    [InlineData("gap: 1px 2px", "column-gap", "2px")]
    [InlineData("place-items: center start", "justify-items", "start")]
    [InlineData("place-content: center", "justify-content", "center")]
    [InlineData("overflow: hidden scroll", "overflow", "hidden scroll")]
    [InlineData("text-decoration: underline overline wavy red", "text-decoration-line", "underline overline")]
    [InlineData("text-decoration: underline wavy red", "text-decoration-style", "wavy")]
    [InlineData("list-style: none", "list-style-type", "none")]
    [InlineData("list-style: square inside", "list-style-position", "inside")]
    [InlineData("columns: 3 100px", "column-count", "3")]
    [InlineData("white-space: pre-wrap", "white-space", "pre-wrap")]
    [InlineData("white-space: nowrap", "text-wrap-mode", "nowrap")]
    [InlineData("transition: opacity 1s ease-in 2s", "transition-delay", "2s")]
    [InlineData("transition: opacity 1s, color 200ms linear", "transition-property", "opacity, color")]
    [InlineData("animation: 3s infinite alternate slide", "animation-name", "slide")]
    [InlineData("animation: 3s infinite alternate slide", "animation-iteration-count", "infinite")]
    [InlineData("grid-row: 1 / 3", "grid-row-end", "3")]
    [InlineData("grid-column: span 2", "grid-column-end", "auto")]
    [InlineData("grid-area: main", "grid-column-end", "main")]
    [InlineData("grid-area: 1 / 2 / 3 / 4", "grid-area", "1 / 2 / 3 / 4")]
    [InlineData("grid-template: 10px 20px / 1fr 2fr", "grid-template-columns", "1fr 2fr")]
    [InlineData("grid-template: \"a b\" 10px \"c d\" / 1fr 1fr", "grid-template-areas", "\"a b\" \"c d\"")]
    [InlineData("grid-template: \"a b\" 10px \"c d\" / 1fr 1fr", "grid-template-rows", "10px auto")]
    [InlineData("grid: auto-flow dense 10px / 1fr", "grid-auto-flow", "row dense")]
    [InlineData("grid: auto-flow dense 10px / 1fr", "grid-auto-rows", "10px")]
    [InlineData("grid: 1px / auto-flow 2px", "grid-auto-columns", "2px")]
    [InlineData("margin-block: 1px 2px", "margin-bottom", "2px")]
    [InlineData("margin-inline: 1px 2px", "margin-left", "1px")]
    [InlineData("direction: rtl; margin-inline: 1px 2px", "margin-left", "2px")]
    [InlineData("writing-mode: vertical-rl; margin-block-start: 3px", "margin-right", "3px")]
    [InlineData("writing-mode: vertical-rl; inline-size: 3px", "height", "3px")]
    [InlineData("padding-inline-start: 3px", "padding-left", "3px")]
    [InlineData("border-block: 1px solid", "border-bottom-width", "1px")]
    [InlineData("border-start-end-radius: 3px", "border-top-right-radius", "3px")]
    [InlineData("margin-left: 1px; margin-inline-start: 2px", "margin-left", "2px")]
    [InlineData("margin-inline-start: 2px; margin-left: 1px", "margin-inline-start", "1px")]
    public void Shorthand_expands(string declarations, string property, string expected) => Assert.Equal(expected, One(declarations, property));

    [Theory]
    [InlineData("margin: 1px 2px 3px 4px 5px")]
    [InlineData("margin: red")]
    [InlineData("flex: 1 1 1 1")]
    [InlineData("font: bold")]
    [InlineData("border: 1px 2px")]
    [InlineData("background: red, blue")]
    public void Invalid_shorthand_is_dropped_whole(string bad)
    {
        var (d, e) = Load("<div id=t></div>", "#t { " + bad + " }");
        e.Recalc();
        Assert.Equal("KWEB2102", Assert.Single(e.Diagnostics).Code);
    }

    // Property: expand -> serialize -> expand gives the same longhands.
    [Fact]
    public void Expand_serialize_expand_is_stable()
    {
        string[] lengths = ["0", "1px", "2em", "50%"];
        string[] styles = ["none", "solid", "dashed"];
        string[] colours = ["red", "rgb(1, 2, 3)"];
        var random = new Random(7);
        string Pick(string[] a) => a[random.Next(a.Length)];
        string Some(string[] a, int max) => string.Join(" ", Enumerable.Range(0, random.Next(1, max + 1)).Select(_ => Pick(a)));
        var generators = new (string Name, Func<string> Value)[]
        {
            ("margin", () => Some(lengths, 4)),
            ("padding", () => Some(lengths, 4)),
            ("inset", () => Some(lengths, 4)),
            ("border-radius", () => Some(lengths, 4) + " / " + Some(lengths, 4)),
            ("border-style", () => Some(styles, 4)),
            ("border-top", () => $"{Pick(lengths[..3])} {Pick(styles)} {Pick(colours)}"),
            ("outline", () => $"{Pick(styles)} {Pick(colours)}"),
            ("gap", () => Some(lengths, 2)),
            ("overflow", () => Some(["hidden", "scroll", "auto"], 2)),
            ("flex", () => $"{random.Next(3)} {random.Next(3)} {Pick(lengths)}"),
            ("flex-flow", () => Pick(["row", "column"]) + " " + Pick(["wrap", "nowrap"])),
            ("grid-area", () => string.Join(" / ", Enumerable.Range(0, random.Next(1, 5)).Select(_ => Pick(["1", "a", "auto", "span 2"])))),
            ("font", () => $"{Pick(["", "italic "])}{Pick(["", "bold "])}{Pick(["10px", "2em"])}{Pick(["", " / 1.5"])} serif"),
            ("white-space", () => Pick(["normal", "pre", "nowrap", "pre-wrap", "pre-line"])),
            ("list-style", () => Pick(["disc", "square inside", "decimal outside"])),
            ("columns", () => Pick(["2", "100px", "3 10em"])),
        };
        foreach ((string name, Func<string> value) in generators)
        {
            for (int i = 0; i < 100; i++)
            {
                string input = value();
                var first = Shorthands.Expand(name, Shorthands.Tokens(input));
                Assert.True(first is not null, name + ": " + input);
                Dictionary<string, string> Texts(Dictionary<string, ImmutableArray<CssComponentValue>> e) => Shorthands.Longhands(name)
                    .ToDictionary(l => l, l => ValueParser.Parse(PropertyRegistry.Find(l)!, e[l])!.Text);
                Dictionary<string, string> a = Texts(first);
                string serialized = Shorthands.Serialize(name, l => a[l]);
                var second = Shorthands.Expand(name, Shorthands.Tokens(serialized));
                Assert.True(second is not null, $"{name}: {input} -> {serialized}");
                Dictionary<string, string> b = Texts(second);
                Assert.True(a.All(p => b[p.Key] == p.Value), $"{name}: {input} -> {serialized}: " + string.Join(";", a.Where(p => b[p.Key] != p.Value).Select(p => $"{p.Key} {p.Value}|{b[p.Key]}")));
            }
        }
    }

    // Property: simplification keeps the value of a calculation at sample points.
    [Fact]
    public void Calc_simplification_preserves_value()
    {
        var random = new Random(3);
        string Expression(int depth) => depth > 3 || random.Next(3) == 0
            ? random.Next(3) switch { 0 => $"{random.Next(-9, 10)}px", 1 => $"{random.Next(1, 9)}em", _ => $"{random.Next(1, 90)}%" }
            : random.Next(5) switch
            {
                0 => $"({Expression(depth + 1)} + {Expression(depth + 1)})",
                1 => $"({Expression(depth + 1)} - {Expression(depth + 1)})",
                2 => $"({Expression(depth + 1)} * {random.Next(-3, 4)})",
                3 => $"min({Expression(depth + 1)}, {Expression(depth + 1)})",
                _ => $"max({Expression(depth + 1)}, {Expression(depth + 1)})",
            };

        static double Eval(CalcNode n, double basis) => n.Op switch
        {
            "leaf" => n.Unit switch { "%" => n.Value / 100 * basis, "em" => n.Value * 10, _ => n.Value },
            "+" => n.Children.Sum(c => Eval(c, basis)),
            "neg" => -Eval(n.Children[0], basis),
            "*" => n.Children.Aggregate(1.0, (p, c) => p * Eval(c, basis)),
            "min" => n.Children.Min(c => Eval(c, basis)),
            "max" => n.Children.Max(c => Eval(c, basis)),
            "calc" => Eval(n.Children[0], basis),
            _ => throw new InvalidOperationException(n.Op),
        };

        var context = new LengthContext { FontSize = 10 };
        for (int i = 0; i < 2000; i++)
        {
            string text = $"calc({Expression(0)})";
            CalcNode original = MathParser.Parse(Shorthands.Tokens(text)[0])!;
            CalcNode simplified = original.Simplify(context);
            CalcNode reparsed = MathParser.Parse(Shorthands.Tokens(new CssCalc(simplified).Text.StartsWith("calc", StringComparison.Ordinal) || !simplified.IsLeaf ? new CssCalc(simplified).Text : $"calc({new CssCalc(simplified).Text})")[0])!;
            foreach (double basis in (double[])[0, 100, 357])
            {
                Assert.Equal(Eval(original, basis), Eval(simplified, basis), 6);
                Assert.Equal(Eval(original, basis), Eval(reparsed, basis), 2);
            }
        }
    }
}
