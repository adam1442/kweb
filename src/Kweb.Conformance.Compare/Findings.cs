namespace Kweb.Conformance.Compare;

internal sealed record Finding(string Category, string? Probe, string Message, double? Delta, double? Limit);

internal sealed record ProbeDelta(string Selector, int Index, double MaxBoxDelta, int StyleMismatches, int TextMismatches);

internal sealed record ToleranceReport(double BoxPx, double PixelFraction, int ChannelDelta, bool IgnoreAntiAliasing);

internal sealed record PixelReport(int Width, int Height, long Total, long Differing, long AntiAliasIgnored, double Fraction, double MaxPerceptualDelta);

internal static class Verdicts
{
    public const string Pass = "pass";
    public const string Fail = "fail";
    public const string ExpectedFailure = "expected-failure";
    public const string UnexpectedPass = "unexpected-pass";
}

internal sealed record CaseReport(
    string Id,
    string Kind,
    IReadOnlyList<string> Features,
    bool HasText,
    string Expected,
    string Verdict,
    ToleranceReport Tolerance,
    IReadOnlyList<Finding> Findings,
    IReadOnlyList<ProbeDelta> Probes,
    PixelReport? Pixels,
    ExpectedFailure? ExpectedFailure);

internal sealed record Summary(int Total, int Pass, int Fail, int ExpectedFailure, int UnexpectedPass);

internal sealed record Report(
    int Schema,
    string GeneratedAt,
    string Mode,
    Engine Reference,
    Engine Candidate,
    Summary Summary,
    IReadOnlyList<CaseReport> Cases);
