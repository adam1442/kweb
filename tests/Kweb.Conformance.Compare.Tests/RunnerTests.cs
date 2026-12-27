using System.Text.Json;
using SkiaSharp;
using static Kweb.Conformance.Compare.Tests.TestData;

namespace Kweb.Conformance.Compare.Tests;

public class RunnerTests
{
    private static readonly PixelBuffer Blank = PixelBuffer.Solid(40, 30, SKColors.White);

    private static RunOptions Options(string r, string c, string o, bool strict = false, string? summary = null) =>
        new(r, c, o, summary, strict, false, "2026-12-27T00:00:00Z");

    [Fact]
    public void Identical_runs_pass_strictly_and_write_all_outputs()
    {
        string root = TempDir();
        ResultDocument doc = Doc("a.case", Element(R(0, 0, 10, 10)));
        WriteResult(Path.Combine(root, "a"), doc, Blank);
        WriteResult(Path.Combine(root, "b"), doc, Blank);
        string summary = Path.Combine(root, "summary.md");

        (Report report, int code) = Runner.Run(Options(Path.Combine(root, "a"), Path.Combine(root, "b"), Path.Combine(root, "out"), strict: true, summary: summary));

        Assert.Equal(0, code);
        Assert.Equal(1, report.Summary.Pass);
        Assert.True(File.Exists(Path.Combine(root, "out", "report.json")));
        Assert.Contains("<html", File.ReadAllText(Path.Combine(root, "out", "report.html")), StringComparison.Ordinal);
        Assert.Contains("| `a.case` | pass |", File.ReadAllText(summary), StringComparison.Ordinal);
        using JsonDocument json = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "out", "report.json")));
        Assert.Equal("a.case", json.RootElement.GetProperty("cases")[0].GetProperty("id").GetString());
        Assert.Equal("pass", json.RootElement.GetProperty("cases")[0].GetProperty("verdict").GetString());
        Directory.Delete(root, true);
    }

    [Fact]
    public void A_regression_gives_exit_code_one_and_a_diff_image()
    {
        string root = TempDir();
        WriteResult(Path.Combine(root, "a"), Doc("a.case", Element(R(0, 0, 10, 10))), Blank);
        WriteResult(Path.Combine(root, "b"), Doc("a.case", Element(R(5, 0, 10, 10)), "kweb"), Image((x, y) => x < 20 ? SKColors.Black : SKColors.White));

        (Report report, int code) = Runner.Run(Options(Path.Combine(root, "a"), Path.Combine(root, "b"), Path.Combine(root, "out")));

        Assert.Equal(1, code);
        Assert.Equal(1, report.Summary.Fail);
        Assert.True(File.Exists(Path.Combine(root, "out", "images", "a.case.diff.png")));
        Directory.Delete(root, true);
    }

    [Fact]
    public void A_case_missing_from_the_candidate_is_a_regression()
    {
        string root = TempDir();
        WriteResult(Path.Combine(root, "a"), Doc("one", Element(R(0, 0, 10, 10))), Blank);
        WriteResult(Path.Combine(root, "a"), Doc("two", Element(R(0, 0, 10, 10))), Blank);
        WriteResult(Path.Combine(root, "b"), Doc("one", Element(R(0, 0, 10, 10)), "kweb"), Blank);

        (Report report, int code) = Runner.Run(Options(Path.Combine(root, "a"), Path.Combine(root, "b"), Path.Combine(root, "out")));

        Assert.Equal(1, code);
        Assert.Contains(report.Cases, c => c.Id == "two" && c.Verdict == Verdicts.Fail && c.Findings[0].Category == "missing");
        Directory.Delete(root, true);
    }

    [Fact]
    public void An_unexpected_pass_fails_the_run_and_an_expected_failure_does_not()
    {
        string root = TempDir();
        var expected = new ExpectedFailure("known gap in line breaking", "KW-2");
        WriteResult(Path.Combine(root, "a"), Doc("gap.fails", Element(R(0, 0, 10, 10)), expectedFailure: expected), Blank);
        WriteResult(Path.Combine(root, "a"), Doc("gap.passes", Element(R(0, 0, 10, 10)), expectedFailure: expected), Blank);
        WriteResult(Path.Combine(root, "b"), Doc("gap.fails", Element(R(9, 0, 10, 10)), "kweb"), Blank);
        WriteResult(Path.Combine(root, "b"), Doc("gap.passes", Element(R(0, 0, 10, 10)), "kweb"), Blank);

        (Report report, int code) = Runner.Run(Options(Path.Combine(root, "a"), Path.Combine(root, "b"), Path.Combine(root, "out")));

        Assert.Equal(1, code);
        Assert.Equal(1, report.Summary.ExpectedFailure);
        Assert.Equal(1, report.Summary.UnexpectedPass);
        Directory.Delete(root, true);
    }

    [Fact]
    public void Missing_directories_are_input_errors()
    {
        Assert.Throws<DirectoryNotFoundException>(() => Runner.Run(Options("/definitely/not/here", "/nor/here", Path.Combine(TempDir(), "out"))));
    }
}
