using Xunit;
using static Kweb.Style.Tests.Util;

namespace Kweb.Style.Tests;

public class ValueTests
{
    // css-color-4 §4-§10, §15 (serialization); css-color-5 §2 (color-mix) and §4 (relative colour).
    [Theory]
    [InlineData("red", "rgb(255, 0, 0)")]
    [InlineData("RebeccaPurple", "rgb(102, 51, 153)")]
    [InlineData("transparent", "rgba(0, 0, 0, 0)")]
    [InlineData("#f00", "rgb(255, 0, 0)")]
    [InlineData("#0f08", "rgba(0, 255, 0, 0.533)")]
    [InlineData("#00ff0080", "rgba(0, 255, 0, 0.5)")]
    [InlineData("rgb(1, 2, 3)", "rgb(1, 2, 3)")]
    [InlineData("rgb(100%, 0%, 50%)", "rgb(255, 0, 128)")]
    [InlineData("rgba(1, 2, 3, 0.4)", "rgba(1, 2, 3, 0.4)")]
    [InlineData("rgb(1 2 3 / 50%)", "rgba(1, 2, 3, 0.5)")]
    [InlineData("rgb(none 2 3)", "color(srgb none 0.00784314 0.0117647)")]
    [InlineData("rgb(300 -5 0)", "rgb(255, 0, 0)")]
    [InlineData("rgb(calc(100 + 20) 0 0)", "rgb(120, 0, 0)")]
    [InlineData("hsl(120 100% 25%)", "rgb(0, 128, 0)")]
    [InlineData("hsl(120, 100%, 50%)", "rgb(0, 255, 0)")]
    [InlineData("hsla(240deg 100% 50% / .25)", "rgba(0, 0, 255, 0.25)")]
    [InlineData("hwb(0 0% 0%)", "rgb(255, 0, 0)")]
    [InlineData("hwb(90 60% 60%)", "rgb(128, 128, 128)")]
    [InlineData("lab(50% 40 -20)", "lab(50 40 -20)")]
    [InlineData("lab(29.2345 39.3825 20.0664 / 100%)", "lab(29.2345 39.3825 20.0664)")]
    [InlineData("lch(52.2345% 72.2 56.2 / .5)", "lch(52.2345 72.2 56.2 / 0.5)")]
    [InlineData("oklab(40.101% 0.1147 0.0453)", "oklab(0.40101 0.1147 0.0453)")]
    [InlineData("oklch(70% 0.15 200)", "oklch(0.7 0.15 200)")]
    [InlineData("oklch(0.5 none 0)", "oklch(0.5 none 0)")]
    [InlineData("color(display-p3 1 0.5 0)", "color(display-p3 1 0.5 0)")]
    [InlineData("color(srgb 50% 0 0 / 0.25)", "color(srgb 0.5 0 0 / 0.25)")]
    [InlineData("color(xyz 0.1 0.2 0.3)", "color(xyz-d65 0.1 0.2 0.3)")]
    [InlineData("color-mix(in srgb, red, blue)", "color(srgb 0.5 0 0.5)")]
    [InlineData("color-mix(in srgb, red 25%, blue)", "color(srgb 0.25 0 0.75)")]
    [InlineData("color-mix(in srgb, red 20%, blue 20%)", "color(srgb 0.5 0 0.5 / 0.4)")]
    [InlineData("color-mix(in lab, lab(20 10 10), lab(40 30 30))", "lab(30 20 20)")]
    [InlineData("color-mix(in hsl, red, lime)", "color(srgb 1 1 0)")]
    [InlineData("color-mix(in oklch, oklch(0.5 0.1 350), oklch(0.5 0.1 30))", "oklch(0.5 0.1 10)")]
    [InlineData("color-mix(in oklch longer hue, oklch(0.5 0.1 350), oklch(0.5 0.1 30))", "oklch(0.5 0.1 190)")]
    [InlineData("rgb(from red 0 g r)", "color(srgb 0 0 1)")]
    [InlineData("oklch(from oklch(0.5 0.1 100) calc(l + 0.1) c h)", "oklch(0.6 0.1 100)")]
    [InlineData("canvastext", "rgb(0, 0, 0)")]
    [InlineData("currentcolor", "rgb(0, 0, 0)")]
    public void Colour_computes_and_serializes(string input, string expected) => Assert.Equal(expected, One("color: " + input, "color"));

    [Theory]
    [InlineData("#12")]
    [InlineData("rgb(1 2)")]
    [InlineData("rgb(1, 2 3)")]
    [InlineData("rgb(1, 50%, 3)")]
    [InlineData("hsl(1, 2, 3)")]
    [InlineData("lab(1, 2, 3)")]
    [InlineData("color(nope 1 2 3)")]
    [InlineData("color-mix(red, blue)")]
    [InlineData("notacolor")]
    public void Invalid_colour_is_dropped(string input) => Assert.Equal("rgb(1, 2, 3)", One("color: rgb(1,2,3); color: " + input, "color"));

    // css-color-4 §10: converting to another space and back keeps the colour.
    [Fact]
    public void Colour_conversions_round_trip()
    {
        var random = new Random(1);
        foreach (CssColorSpace space in Enum.GetValues<CssColorSpace>())
        {
            for (int i = 0; i < 200; i++)
            {
                var c = new CssColor(CssColorSpace.Srgb, random.NextDouble(), random.NextDouble(), random.NextDouble());
                CssColor back = c.ConvertTo(space).ConvertTo(CssColorSpace.Srgb);
                Assert.InRange(back.C1 - c.C1, -1e-4, 1e-4);
                Assert.InRange(back.C2 - c.C2, -1e-4, 1e-4);
                Assert.InRange(back.C3 - c.C3, -1e-4, 1e-4);
            }
        }
    }

    // css-values-4 §10: math functions, evaluated against width.
    [Theory]
    [InlineData("calc(1px + 2px)", "3px")]
    [InlineData("calc(2 * (3px + 4px))", "14px")]
    [InlineData("calc(10px / 4)", "2.5px")]
    [InlineData("calc(1in)", "96px")]
    [InlineData("calc(50% - 10px)", "calc(50% - 10px)")]
    [InlineData("calc(10px + 50%)", "calc(50% + 10px)")]
    [InlineData("calc(2 * (50% + 1px))", "calc(100% + 2px)")]
    [InlineData("calc(1px - 5px)", "0px")]
    [InlineData("min(10px, 5px, 8px)", "5px")]
    [InlineData("max(10px, 5px)", "10px")]
    [InlineData("min(10%, 20px)", "min(10%, 20px)")]
    [InlineData("clamp(10px, 5px, 20px)", "10px")]
    [InlineData("clamp(10px, 50px, 20px)", "20px")]
    [InlineData("clamp(none, 50px, 20px)", "20px")]
    [InlineData("round(17px, 5px)", "15px")]
    [InlineData("round(up, 17px, 5px)", "20px")]
    [InlineData("round(down, 19px, 5px)", "15px")]
    [InlineData("round(to-zero, 19px, 5px)", "15px")]
    [InlineData("mod(18px, 5px)", "3px")]
    [InlineData("calc(10px + mod(-18px, 5px))", "12px")]
    [InlineData("calc(10px + rem(-18px, 5px))", "7px")]
    [InlineData("abs(-3px)", "3px")]
    [InlineData("calc(sign(-3px) * -5px)", "5px")]
    [InlineData("calc(sin(90deg) * 10px)", "10px")]
    [InlineData("calc(cos(0) * 10px)", "10px")]
    [InlineData("calc(tan(45deg) * 10px)", "10px")]
    [InlineData("calc(sin(asin(0.5)) * 10px)", "5px")]
    [InlineData("calc(cos(acos(0.5)) * 10px)", "5px")]
    [InlineData("calc(tan(atan(2)) * 10px)", "20px")]
    [InlineData("calc(tan(atan2(1px, 1px)) * 10px)", "10px")]
    [InlineData("calc(pow(2, 3) * 1px)", "8px")]
    [InlineData("calc(sqrt(16) * 1px)", "4px")]
    [InlineData("hypot(3px, 4px)", "5px")]
    [InlineData("calc(log(8, 2) * 1px)", "3px")]
    [InlineData("calc(exp(0) * 1px)", "1px")]
    [InlineData("calc(pi * 100px)", "314.159px")]
    public void Math_computes(string input, string expected) => Assert.Equal(expected, One("width: " + input, "width"));

    [Theory]
    [InlineData("calc(1px + 2)")]
    [InlineData("calc(1px * 2px)")]
    [InlineData("calc(1px+2px)")]
    [InlineData("calc(1px + 1s)")]
    [InlineData("calc()")]
    [InlineData("min()")]
    [InlineData("calc(2)")]
    [InlineData("-5px")]
    [InlineData("10")]
    public void Math_type_errors_and_ranges_drop_the_declaration(string input) => Assert.Equal("7px", One("width: 7px; width: " + input, "width"));

    // css-values-4 §6: relative units with font-size 20px, root 16px, viewport 800x600.
    [Theory]
    [InlineData("1em", "20px")]
    [InlineData("1rem", "16px")]
    [InlineData("2ex", "20px")]
    [InlineData("2ch", "20px")]
    [InlineData("1ic", "20px")]
    [InlineData("1cap", "14px")]
    [InlineData("1lh", "30px")]
    [InlineData("10vw", "80px")]
    [InlineData("10vh", "60px")]
    [InlineData("10vmin", "60px")]
    [InlineData("10vmax", "80px")]
    [InlineData("10vi", "80px")]
    [InlineData("10vb", "60px")]
    [InlineData("10svw", "80px")]
    [InlineData("10lvh", "60px")]
    [InlineData("10dvmax", "80px")]
    [InlineData("10cqw", "80px")]
    [InlineData("10cqh", "60px")]
    [InlineData("10cqmin", "60px")]
    [InlineData("1cm", "37.7953px")]
    [InlineData("4q", "3.77953px")]
    [InlineData("12pt", "16px")]
    [InlineData("1pc", "16px")]
    public void Units_resolve_to_px(string input, string expected) => Assert.Equal(expected, One("font-size: 20px; line-height: 30px; width: " + input, "width"));

    [Theory]
    [InlineData("font-size", "x-large", "24px")]
    [InlineData("font-size", "150%", "24px")]
    [InlineData("font-size", "2em", "32px")]
    [InlineData("font-size", "smaller", "13.3333px")]
    [InlineData("font-weight", "bold", "700")]
    [InlineData("font-weight", "bolder", "700")]
    [InlineData("font-weight", "lighter", "100")]
    [InlineData("opacity", "50%", "0.5")]
    [InlineData("opacity", "7", "1")]
    [InlineData("z-index", "calc(1.6)", "2")]
    [InlineData("transition-duration", "500ms, 2s", "0.5s, 2s")]
    [InlineData("rotate", "0.5turn", "180deg")]
    [InlineData("background-position", "right top", "100% 0%")]
    [InlineData("background-position", "center", "50% 50%")]
    [InlineData("border-top-width", "thick", "0px")]
    [InlineData("width", "fit-content(10em)", "auto")]
    [InlineData("font-family", "Arial, \"Noto Sans\", sans-serif", "Arial, \"Noto Sans\", sans-serif")]
    [InlineData("content", "\"a\\\"b\"", "\"a\\\"b\"")]
    [InlineData("background-image", "url(a.png)", "url(\"a.png\")")]
    [InlineData("background-image", "linear-gradient(to right, red 0%, blue 100%)", "linear-gradient(to right, rgb(255, 0, 0) 0%, rgb(0, 0, 255) 100%)")]
    [InlineData("background-image", "linear-gradient(45deg, red, 30%, blue)", "linear-gradient(45deg, rgb(255, 0, 0), 30%, rgb(0, 0, 255))")]
    [InlineData("box-shadow", "1px 2px 3px red inset", "rgb(255, 0, 0) 1px 2px 3px 0px inset")]
    [InlineData("box-shadow", "1em 0 black, 0 0 2px", "rgb(0, 0, 0) 16px 0px 0px 0px, rgb(0, 0, 0) 0px 0px 2px 0px")]
    [InlineData("transform", "translate(1em, 50%) rotate(90deg)", "translate(16px, 50%) rotate(90deg)")]
    [InlineData("grid-template-columns", "[a] 1fr repeat(2, minmax(10px, 1em)) [b]", "[a] 1fr repeat(2, minmax(10px, 16px)) [b]")]
    [InlineData("animation-name", "MyAnim", "MyAnim")]
    [InlineData("display", "InLiNe-FlEx", "inline-flex")]
    public void Property_values_compute(string property, string input, string expected) => Assert.Equal(expected, One($"{property}: {input}", property));

    // Every supported longhand parses its own initial value, so the generated data and the grammar engine agree.
    [Fact]
    public void Every_supported_longhand_parses_its_initial_value()
    {
        var failures = PropertyRegistry.All.Where(p => p.Supported && !p.IsShorthand && p.LegacyAliasOf is null)
            .Where(p => ValueParser.Parse(p, Shorthands.Tokens(p.Initial ?? string.Empty)) is null)
            .Select(p => $"{p.Name}: '{p.Initial}' !~ {p.Syntax}").ToList();
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [Fact]
    public void Every_supported_shorthand_has_supported_longhands()
    {
        foreach (PropertyDefinition p in PropertyRegistry.All.Where(p => p.Supported && p.IsShorthand && p.Name != "all"))
        {
            Assert.Contains(Shorthands.Longhands(p.Name), l => PropertyRegistry.Find(l)!.Supported);
        }
    }

    // ADR-0005: the generated table equals the snapshot it was generated from.
    [Fact]
    public void Registry_matches_the_webref_snapshot()
    {
        using var css = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "tools", "matrix", "snapshot", "css.json")));
        var names = css.RootElement.GetProperty("properties").EnumerateArray().Select(p => p.GetProperty("name").GetString()!).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(names, PropertyRegistry.All.Select(p => p.Name));
        foreach (var p in css.RootElement.GetProperty("properties").EnumerateArray())
        {
            string name = p.GetProperty("name").GetString()!;
            bool inherited = p.TryGetProperty("inherited", out var i) && i.GetString() == "yes";
            Assert.True(PropertyRegistry.All.Single(d => d.Name == name).Inherited == inherited, name);
        }
    }

    [Fact]
    public void Unsupported_and_unknown_properties_are_diagnosed()
    {
        var (d, e) = Load("<div id=t></div>", "#t { -webkit-box-flex: 1; zzz: 2; width: nope }");
        e.GetComputedStyle(d.GetElementById("t")!);
        Assert.Equal(["KWEB2101", "KWEB2100", "KWEB2102"], e.Diagnostics.Select(x => x.Code));
    }
}
