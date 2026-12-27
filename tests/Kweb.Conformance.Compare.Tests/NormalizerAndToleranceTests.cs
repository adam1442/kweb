namespace Kweb.Conformance.Compare.Tests;

public class NormalizerAndToleranceTests
{
    [Theory]
    [InlineData("rgba(0, 0, 0, 1)", "rgb(0, 0, 0)")]
    [InlineData("#ff0000", "rgb(255, 0, 0)")]
    [InlineData("#f00", "rgb(255, 0, 0)")]
    [InlineData("#00000080", "rgba(0, 0, 0, 0.502)")]
    [InlineData("rgb(0 0 0 / 50%)", "rgba(0, 0, 0, 0.5)")]
    [InlineData("RGB(1,2,3)", "rgb(1, 2, 3)")]
    [InlineData("33.33333px", "33.333px")]
    [InlineData("0.0004px", "0px")]
    [InlineData("  10px   20px ", "10px 20px")]
    [InlineData("\"Noto Sans\", sans-serif", "\"Noto Sans\", sans-serif")]
    public void Normalisation(string input, string expected) => Assert.Equal(expected, StyleNormalizer.Normalize(input));

    [Fact]
    public void Defaults_follow_spec_section_4()
    {
        Assert.Equal(new Tolerance(0.5, 0.002, 24, false), Tolerance.DefaultFor(false));
        Assert.Equal(new Tolerance(1.0, 0.02, 24, true), Tolerance.DefaultFor(true));
    }

    [Fact]
    public void Equal_to_default_needs_no_adr()
    {
        (Tolerance t, IReadOnlyList<string> problems) = Tolerance.Resolve(new ToleranceOverride(0.5, 0.002, 24, "explicitly the default", null), false);
        Assert.Empty(problems);
        Assert.Equal(Tolerance.DefaultFor(false), t);
    }

    [Fact]
    public void Each_loosened_value_is_reported()
    {
        (_, IReadOnlyList<string> problems) = Tolerance.Resolve(new ToleranceOverride(0.6, 0.5, 30, "everything is looser here", null), false);
        Assert.Equal(3, problems.Count);
    }
}
