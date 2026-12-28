using Kweb.Dom;
using Xunit;
using static Kweb.Style.Tests.Util;

namespace Kweb.Style.Tests;

public class VariableTests
{
    // css-variables-1 §2-3 (examples 1-20 reproduce the behaviour of the prose examples), css-env-1 §2, css-properties-values-api-1 §2-3.
    [Theory]
    [InlineData("--a: 10px; width: var(--a)", "width", "10px")]
    [InlineData("width: var(--none, 7px)", "width", "7px")]
    [InlineData("width: var(--none, var(--other, 8px))", "width", "8px")]
    [InlineData("--a: 2; width: calc(var(--a) * 5px)", "width", "10px")]
    [InlineData("--c: 0 128 0; color: rgb(var(--c))", "color", "rgb(0, 128, 0)")]
    [InlineData("--a: 1px 2px; margin: var(--a)", "margin", "1px 2px")]
    [InlineData("--a: 1px; margin: var(--a) 3px", "margin-right", "3px")]
    [InlineData("--a: 1px; margin: var(--a); margin-left: 9px", "margin", "1px 1px 1px 9px")]
    [InlineData("--a: 20; width: var(--a)px", "width", "auto")]
    [InlineData("--a: red; width: 5px; width: var(--a)", "width", "auto")]
    [InlineData("--a: var(--b); --b: var(--a); width: var(--a, 4px)", "width", "4px")]
    [InlineData("--a: var(--a, 1px); width: var(--a, 4px)", "width", "4px")]
    [InlineData("--a: var(--b, 1px); --b: var(--c); --c: var(--a); --d: var(--a, 6px)", "--d", "6px")]
    [InlineData("--a: var(--none, var(--a)); --b: ok", "--a", "")]
    [InlineData("--a:   foo  bar ", "--a", "foo  bar")]
    [InlineData("--A: 1; --a: 2", "--A", "1")]
    [InlineData("--a: {x:y}", "--a", "{x:y}")]
    [InlineData("--a: initial; width: var(--a, 3px)", "width", "3px")]
    [InlineData("--a: green; color: var(--a) !important; color: red", "color", "rgb(0, 128, 0)")]
    [InlineData("--w: inherit; width: var(--none, inherit)", "width", "auto")]
    [InlineData("width: env(safe-area-inset-top, 5px)", "width", "0px")]
    [InlineData("width: env(unknown-thing, 5px)", "width", "5px")]
    public void Substitution(string declarations, string property, string expected) => Assert.Equal(expected, One(declarations, property));

    [Fact]
    public void Custom_properties_inherit_and_resolve_where_declared()
    {
        string css = "#p{--a:1px; --b: var(--a)} #t{--a:2px; width: var(--b); height: var(--a)}";
        Assert.Equal("1px", Get(css, "width"));
        Assert.Equal("2px", Get(css, "height"));
    }

    [Fact]
    public void Exponential_expansion_is_bounded()
    {
        string css = "#t{--a0: aaaaaaaaaaaaaaaa;" + string.Concat(Enumerable.Range(1, 40).Select(i => $"--a{i}: var(--a{i - 1}) var(--a{i - 1});")) + "}";
        Assert.Equal(string.Empty, Get(css, "--a40"));
    }

    [Fact]
    public void Long_chains_and_cycles_do_not_overflow()
    {
        string css = "#t{" + string.Concat(Enumerable.Range(0, 3000).Select(i => $"--a{i}: var(--a{i + 1});")) + "--a3000: var(--a0); width: var(--a0, 2px)}";
        Assert.Equal("2px", Get(css, "width"));
    }

    [Fact]
    public void Registered_properties_are_typed()
    {
        string css = "@property --len { syntax: '<length>'; inherits: false; initial-value: 5px } @property --col { syntax: '<color>'; inherits: true; initial-value: red }"
            + " #p{--len: 3em; --col: blue} #t{font-size: 20px; --x: var(--len); width: var(--x); color: var(--col)}";
        Assert.Equal("5px", Get(css, "width"));
        Assert.Equal("rgb(0, 0, 255)", Get(css, "color"));
        Assert.Equal("32px", Get("@property --l { syntax: '<length>'; inherits: true; initial-value: 0px } #p{--l: 2em} #t{font-size: 40px}", "--l"));
        Assert.Equal("5px", Get(css + "#t{--len: red}", "--len"));
    }

    [Fact]
    public void Invalid_registrations_are_rejected()
    {
        var (d, e) = Load("<div id=t></div>", "@property --a { syntax: '<length>'; inherits: false; initial-value: 2em } @property --b { syntax: '<length>'; inherits: false }");
        e.Recalc();
        Assert.Equal(2, e.Diagnostics.Count(x => x.Code == "KWEB2105"));
        e.Register(new CustomPropertyRegistration("--r", "<number> | <custom-ident>", true, "1"));
        Assert.Equal("1", e.GetResolvedValue(d.GetElementById("t")!, "--r"));
        Assert.Throws<ArgumentException>(() => e.Register(new CustomPropertyRegistration("--r", "*", true, null)));
    }
}
