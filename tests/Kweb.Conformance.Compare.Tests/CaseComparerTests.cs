using SkiaSharp;
using static Kweb.Conformance.Compare.Tests.TestData;

namespace Kweb.Conformance.Compare.Tests;

public class CaseComparerTests
{
    private static readonly PixelBuffer Blank = PixelBuffer.Solid(40, 30, SKColors.White);

    private static CaseReport Run(ResultDocument r, ResultDocument c, bool strict = false) => CaseComparer.Compare(r, c, Blank, Blank, strict).Report;

    [Theory]
    [InlineData(0.5, true)] // exactly the text-free tolerance
    [InlineData(0.515625, false)] // one LayoutUnit (1/64 px) above
    public void Box_delta_at_exactly_the_tolerance_passes(double dx, bool passes)
    {
        ResultDocument r = Doc("t", Element(R(10, 10, 100, 50)));
        ResultDocument c = Doc("t", Element(R(10 + dx, 10, 100, 50)), "kweb");
        CaseReport report = Run(r, c);
        Assert.Equal(passes, report.Verdict == Verdicts.Pass);
        Assert.Equal(passes, report.Findings.All(f => f.Category != "box" || f.Delta <= 0.5));
    }

    [Theory]
    [InlineData(1.0, true)]
    [InlineData(1.015625, false)]
    public void Text_cases_allow_one_pixel(double dx, bool passes)
    {
        ResultDocument r = Doc("t", Element(R(10, 10, 100, 20), "hello"));
        ResultDocument c = Doc("t", Element(R(10 + dx, 10, 100, 20), "hello"), "kweb");
        Assert.True(Run(r, c).HasText);
        Assert.Equal(passes, Run(r, c).Verdict == Verdicts.Pass);
    }

    [Fact]
    public void Different_line_breaks_fail_even_within_tolerance()
    {
        ResultDocument r = Doc("t", Element(R(10, 10, 100, 20), "hello world"));
        ElementResult two = Element(R(10, 10, 100, 20), "hello") with { TextFragments = [new TextFragment(0, "hello", R(10, 10, 50, 20)), new TextFragment(0, "world", R(10, 30, 50, 20))] };
        CaseReport report = Run(r, Doc("t", two, "kweb"));
        Assert.Equal(Verdicts.Fail, report.Verdict);
        Assert.Contains(report.Findings, f => f.Category == "text");
    }

    [Fact]
    public void Client_rect_count_must_match()
    {
        ElementResult one = Element(R(0, 0, 10, 10));
        ElementResult two = Element(R(0, 0, 10, 10), clientRects: [R(0, 0, 5, 10), R(5, 0, 5, 10)]);
        Assert.Equal(Verdicts.Fail, Run(Doc("t", one), Doc("t", two, "kweb")).Verdict);
    }

    [Fact]
    public void Styles_are_compared_after_normalisation()
    {
        ResultDocument r = Doc("t", Element(R(0, 0, 10, 10), color: "rgb(0, 0, 0)"));
        Assert.Equal(Verdicts.Pass, Run(r, Doc("t", Element(R(0, 0, 10, 10), color: "rgba(0, 0, 0, 1)"), "kweb")).Verdict);
        CaseReport bad = Run(r, Doc("t", Element(R(0, 0, 10, 10), color: "rgb(0, 0, 1)"), "kweb"));
        Assert.Equal(Verdicts.Fail, bad.Verdict);
        Assert.Contains(bad.Findings, f => f.Category == "style");
    }

    [Fact]
    public void Loosening_a_tolerance_without_an_adr_is_rejected()
    {
        var loose = new ToleranceOverride(2.0, null, null, "because the text rendering differs", null);
        ResultDocument r = Doc("t", Element(R(0, 0, 10, 10)), tolerance: loose);
        CaseReport report = Run(r, Doc("t", Element(R(1.5, 0, 10, 10)), "kweb"));
        Assert.Equal(Verdicts.Fail, report.Verdict);
        Assert.Contains(report.Findings, f => f.Category == "tolerance");
    }

    [Fact]
    public void Loosening_with_an_adr_and_tightening_both_apply()
    {
        var loose = new ToleranceOverride(2.0, null, null, "documented in the ADR", "ADR-0042");
        CaseReport ok = Run(Doc("t", Element(R(0, 0, 10, 10)), tolerance: loose), Doc("t", Element(R(1.5, 0, 10, 10)), "kweb"));
        Assert.Equal(Verdicts.Pass, ok.Verdict);

        var tight = new ToleranceOverride(0.1, null, null, "this case is exact by construction", null);
        CaseReport bad = Run(Doc("t", Element(R(0, 0, 10, 10)), tolerance: tight), Doc("t", Element(R(0.3, 0, 10, 10)), "kweb"));
        Assert.Equal(Verdicts.Fail, bad.Verdict);
    }

    [Fact]
    public void Expected_failure_is_reported_separately_and_unexpected_pass_is_an_error()
    {
        var expected = new ExpectedFailure("flex gap not implemented yet", "KW-1");
        ResultDocument failing = Doc("t", Element(R(0, 0, 10, 10)), expectedFailure: expected);
        Assert.Equal(Verdicts.ExpectedFailure, Run(failing, Doc("t", Element(R(5, 0, 10, 10)), "kweb")).Verdict);
        Assert.Equal(Verdicts.UnexpectedPass, Run(failing, Doc("t", Element(R(0, 0, 10, 10)), "kweb")).Verdict);
        // strict (determinism) mode ignores the expected state: a difference is simply a failure
        Assert.Equal(Verdicts.Fail, Run(failing, Doc("t", Element(R(5, 0, 10, 10)), "kweb"), strict: true).Verdict);
    }

    [Fact]
    public void Strict_mode_rejects_any_difference_and_accepts_identity()
    {
        ResultDocument r = Doc("t", Element(R(0, 0, 10, 10)));
        Assert.Equal(Verdicts.Pass, Run(r, Doc("t", Element(R(0, 0, 10, 10)), "chromium"), strict: true).Verdict);
        Assert.Equal(Verdicts.Fail, Run(r, Doc("t", Element(R(0.015625, 0, 10, 10)), "chromium"), strict: true).Verdict);
    }

    [Fact]
    public void Screenshot_size_mismatch_and_pixel_budget_are_findings()
    {
        ResultDocument r = Doc("t", Element(R(0, 0, 10, 10)));
        PixelBuffer big = PixelBuffer.Solid(41, 30, SKColors.White);
        Assert.Contains(CaseComparer.Compare(r, r, Blank, big, false).Report.Findings, f => f.Category == "pixels");

        PixelBuffer dirty = Image((x, y) => x < 10 && y < 10 ? SKColors.Black : SKColors.White); // 100 of 1200 pixels = 8.3 %
        CaseReport report = CaseComparer.Compare(r, r, Blank, dirty, false).Report;
        Assert.Equal(Verdicts.Fail, report.Verdict);
        Assert.Equal(100, report.Pixels!.Differing);
    }
}
