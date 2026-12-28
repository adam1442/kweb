using Xunit;

namespace Kweb.Style.Tests;

public class CounterStyleTests
{
    private static readonly CounterStyleSet Set = new();

    [Theory]
    [InlineData("decimal", 0, "0")]
    [InlineData("decimal", 42, "42")]
    [InlineData("decimal", -7, "-7")]
    [InlineData("decimal-leading-zero", 7, "07")]
    [InlineData("decimal-leading-zero", 12, "12")]
    [InlineData("decimal-leading-zero", 123, "123")]
    [InlineData("lower-roman", 1, "i")]
    [InlineData("lower-roman", 49, "xlix")]
    [InlineData("upper-roman", 1994, "MCMXCIV")]
    [InlineData("upper-roman", 3999, "MMMCMXCIX")]
    [InlineData("upper-roman", 4000, "4000")]
    [InlineData("upper-roman", 0, "0")]
    [InlineData("lower-alpha", 1, "a")]
    [InlineData("lower-alpha", 26, "z")]
    [InlineData("lower-alpha", 27, "aa")]
    [InlineData("lower-alpha", 52, "az")]
    [InlineData("lower-alpha", 53, "ba")]
    [InlineData("lower-alpha", 0, "0")]
    [InlineData("lower-alpha", -3, "-3")]
    [InlineData("upper-latin", 703, "AAA")]
    [InlineData("lower-greek", 1, "\u03B1")]
    [InlineData("disc", 5, "\u2022")]
    [InlineData("circle", 1, "\u25E6")]
    [InlineData("square", 1, "\u25A0")]
    [InlineData("arabic-indic", 123, "\u0661\u0662\u0663")]
    [InlineData("persian", 1234567890, "\u06F1\u06F2\u06F3\u06F4\u06F5\u06F6\u06F7\u06F8\u06F9\u06F0")]
    [InlineData("persian", -5, "-\u06F5")]
    [InlineData("thai", 10, "\u0E51\u0E50")]
    [InlineData("devanagari", 7, "\u096D")]
    [InlineData("cjk-decimal", 10, "\u4E00\u3007")]
    [InlineData("hebrew", 5, "\u05D4")]
    [InlineData("nonexistent-style", 3, "3")]
    public void Predefined_styles(string style, long value, string expected) => Assert.Equal(expected, Set.Format(style, value));

    // The examples of CSS Counter Styles 3, section 7.2, and the Chinese rows of the table in section 7.1.
    [Theory]
    [InlineData("ethiopic-numeric", 100, "\u137B")]
    [InlineData("ethiopic-numeric", 78010092, "\u1378\u1370\u137B\u1369\u137C\u137A\u136A")]
    [InlineData("ethiopic-numeric", 780100000092, "\u1378\u1370\u137B\u1369\u137C\u137C\u137A\u136A")]
    [InlineData("simp-chinese-informal", 11, "十一")]
    [InlineData("simp-chinese-informal", 101, "一百零一")]
    [InlineData("simp-chinese-formal", 6001, "陆仟零壹")]
    [InlineData("trad-chinese-informal", -2, "負二")]
    [InlineData("trad-chinese-formal", 99, "玖拾玖")]
    public void Algorithmic_styles_follow_the_specification(string style, long value, string expected) => Assert.Equal(expected, Set.Format(style, value));

    [Fact]
    public void Markers_use_prefix_and_suffix()
    {
        Assert.Equal("3. ", Set.Marker("decimal", 3));
        Assert.Equal("\u2022 ", Set.Marker("disc", 3));
        Assert.Equal("\u06F3. ", Set.Marker("persian", 3));
    }

    [Fact]
    public void Custom_styles_follow_the_algorithms_of_the_specification()
    {
        var s = new CounterStyleSet();
        Assert.True(s.Add("@counter-style stars { system: symbolic; symbols: '*' '+'; }"));
        Assert.Equal(["*", "+", "**", "++", "***"], Enumerable.Range(1, 5).Select(i => s.Format("stars", i)));
        Assert.Equal("0", s.Format("stars", 0));
        Assert.True(s.Add("@counter-style abc { system: alphabetic; symbols: a b c; }"));
        Assert.Equal(["a", "b", "c", "aa", "ab", "ac", "ba"], Enumerable.Range(1, 7).Select(i => s.Format("abc", i)));
        Assert.True(s.Add("@counter-style dice { system: additive; additive-symbols: 6 \"6\", 5 \"5\", 1 \"1\"; suffix: ' '; }"));
        Assert.Equal("66", s.Format("dice", 12));
        Assert.Equal("61", s.Format("dice", 7));
        Assert.Equal("0", s.Format("dice", 0));
        Assert.True(s.Add("@counter-style f { system: fixed 3; symbols: A B; }"));
        Assert.Equal(["2", "A", "B", "5"], new[] { 2, 3, 4, 5 }.Select(i => s.Format("f", i)));
        Assert.True(s.Add("@counter-style tri { system: numeric; symbols: '0' '1' '2'; negative: '(' ')'; }"));
        Assert.Equal("(10)", s.Format("tri", -3));
        Assert.True(s.Add("@counter-style cyc { system: cyclic; symbols: x y z; }"));
        Assert.Equal(["x", "y", "z", "x", "y"], new[] { 1, 2, 3, 4, -1 }.Select(i => s.Format("cyc", i)));
        Assert.True(s.Add("@counter-style padded { system: extends decimal; pad: 4 '0'; range: 0 999; fallback: upper-roman; }"));
        Assert.Equal("0042", s.Format("padded", 42));
        Assert.Equal("MC", s.Format("padded", 1100));
        Assert.True(s.Add("@counter-style child { system: extends lower-roman; suffix: ') '; }"));
        Assert.Equal("iv) ", s.Marker("child", 4));
    }

    [Theory]
    [InlineData("@counter-style a { system: additive; additive-symbols: 1 'a', 5 'b'; }")]
    [InlineData("@counter-style a { system: cyclic; }")]
    [InlineData("@counter-style a { system: numeric; symbols: x; }")]
    [InlineData("@counter-style a { system: bogus; symbols: x y; }")]
    [InlineData("@counter-style none { system: cyclic; symbols: x; }")]
    [InlineData("@counter-style a { system: cyclic; symbols: url(x.png); }")]
    [InlineData("@counter-style { system: cyclic; symbols: x; }")]
    public void Invalid_rules_are_rejected(string rule) => Assert.False(new CounterStyleSet().Add(rule));
}
