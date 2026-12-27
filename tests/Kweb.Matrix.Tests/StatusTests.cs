namespace Kweb.Matrix.Tests;

public class StatusTests
{
    private static FeatureRow Row(string id) => new(id, FeatureKinds.CssProperty, id, null, "P0", "test", [], Statuses.NotSupported, [], "n/a", null);

    private static FeaturesFile File2(params string[] ids) =>
        new(1, new SourceInfo("2026-12-27", "MIT", new Dictionary<string, string>()), new Dictionary<string, int>(), [.. ids.Select(Row)]);

    private static CaseInfo Case(string id, params string[] features) => new(id, features);

    private static ReportInfo Report(string engine, params (string Id, string Verdict)[] results) =>
        new("r.json", engine, "2027-01-05T10:00:00Z", [.. results.Select(r => new ReportCaseInfo(r.Id, r.Verdict, []))]);

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Behaviours =
        new Dictionary<string, IReadOnlyList<string>> { ["css:width"] = ["length", "auto"] };

    private static readonly CaseInfo[] Cases = [Case("w.length", "css:width#length"), Case("w.auto", "css:width#auto")];

    private static FeatureRow Of(ComputeResult r) => r.File.Features.Single();

    [Fact]
    public void All_linked_cases_passing_and_all_behaviours_covered_is_supported()
    {
        ComputeResult r = StatusComputer.Compute(File2("css:width"), Cases, Behaviours, [Report("kweb", ("w.length", "pass"), ("w.auto", "pass"))]);
        Assert.Empty(r.Errors);
        Assert.Equal(Statuses.Supported, Of(r).Status);
        Assert.Equal(["w.auto", "w.length"], Of(r).Tests);
        Assert.Equal("2027-01-05", Of(r).LastVerified);
    }

    [Fact]
    public void One_failing_case_makes_it_partial_and_names_the_case()
    {
        ComputeResult r = StatusComputer.Compute(File2("css:width"), Cases, Behaviours, [Report("kweb", ("w.length", "pass"), ("w.auto", "fail"))]);
        Assert.Equal(Statuses.Partial, Of(r).Status);
        Assert.Contains("failing: w.auto", Of(r).Notes, StringComparison.Ordinal);
    }

    [Fact]
    public void No_passing_case_is_not_supported()
    {
        ComputeResult none = StatusComputer.Compute(File2("css:width"), Cases, Behaviours, []);
        Assert.Equal(Statuses.NotSupported, Of(none).Status);
        Assert.Null(Of(none).LastVerified);
        ComputeResult failing = StatusComputer.Compute(File2("css:width"), Cases, Behaviours, [Report("kweb", ("w.length", "fail"), ("w.auto", "fail"))]);
        Assert.Equal(Statuses.NotSupported, Of(failing).Status);
        ComputeResult unlinked = StatusComputer.Compute(File2("css:height"), Cases, Behaviours, [Report("kweb", ("w.length", "pass"))]);
        Assert.Equal(Statuses.NotSupported, Of(unlinked).Status);
    }

    [Fact]
    public void Expected_failure_unexpectedly_passing_is_an_error()
    {
        ComputeResult r = StatusComputer.Compute(File2("css:width"), Cases, Behaviours, [Report("kweb", ("w.length", "pass"), ("w.auto", "unexpected-pass"))]);
        Assert.Contains(r.Errors, e => e.Contains("w.auto", StringComparison.Ordinal) && e.Contains("passes", StringComparison.Ordinal));
    }

    [Fact]
    public void A_known_gap_keeps_the_feature_partial()
    {
        ComputeResult r = StatusComputer.Compute(File2("css:width"), Cases, Behaviours, [Report("kweb", ("w.length", "pass"), ("w.auto", "expected-failure"))]);
        Assert.Equal(Statuses.Partial, Of(r).Status);
        Assert.Contains("expected-failure", Of(r).Notes, StringComparison.Ordinal);
    }

    [Fact]
    public void A_missing_behaviour_or_an_undocumented_list_prevents_supported()
    {
        CaseInfo[] onlyLength = [Case("w.length", "css:width#length")];
        ComputeResult missing = StatusComputer.Compute(File2("css:width"), onlyLength, Behaviours, [Report("kweb", ("w.length", "pass"))]);
        Assert.Equal(Statuses.Partial, Of(missing).Status);
        Assert.Contains("auto", Of(missing).Notes, StringComparison.Ordinal);

        ComputeResult undocumented = StatusComputer.Compute(File2("css:width"), Cases, new Dictionary<string, IReadOnlyList<string>>(), [Report("kweb", ("w.length", "pass"), ("w.auto", "pass"))]);
        Assert.Equal(Statuses.Partial, Of(undocumented).Status);
    }

    [Fact]
    public void Only_kweb_runs_can_promote_a_status()
    {
        ComputeResult r = StatusComputer.Compute(File2("css:width"), Cases, Behaviours, [Report("chromium", ("w.length", "pass"), ("w.auto", "pass"))]);
        Assert.Equal(Statuses.NotSupported, Of(r).Status);
        Assert.Single(r.Warnings);
    }

    [Fact]
    public void A_case_in_two_reports_must_pass_in_both()
    {
        ComputeResult r = StatusComputer.Compute(File2("css:width"), Cases, Behaviours, [Report("kweb", ("w.length", "pass"), ("w.auto", "pass")), Report("kweb", ("w.auto", "fail"))]);
        Assert.Equal(Statuses.Partial, Of(r).Status);
    }

    [Fact]
    public void Linking_an_unknown_feature_id_is_an_error_but_foreign_prefixes_are_allowed()
    {
        CaseInfo[] cases = [Case("x", "css:no-such-property"), Case("y", "css-unit:em")];
        ComputeResult r = StatusComputer.Compute(File2("css:width"), cases, Behaviours, []);
        Assert.Single(r.Errors);
        Assert.Contains("css:no-such-property", r.Errors[0], StringComparison.Ordinal);
    }
}
