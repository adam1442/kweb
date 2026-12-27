using System.Globalization;
using System.Text;

namespace Kweb.Conformance.Compare;

/// <summary>GitHub step-summary markdown.</summary>
internal static class MarkdownSummary
{
    public static string Render(Report r)
    {
        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"### Conformance comparison ({r.Mode}): {r.Reference.Name} {r.Reference.Version} vs {r.Candidate.Name} {r.Candidate.Version}\n\n");
        sb.Append(CultureInfo.InvariantCulture, $"{r.Summary.Total} cases: **{r.Summary.Pass} pass**, {r.Summary.Fail} fail, {r.Summary.ExpectedFailure} expected-failure, {r.Summary.UnexpectedPass} unexpected-pass.\n\n");
        sb.Append("| case | verdict | boxes (max delta px) | pixels differing | findings |\n|---|---|---|---|---|\n");
        foreach (CaseReport c in r.Cases)
        {
            double maxBox = c.Probes.Count == 0 ? 0 : c.Probes.Max(p => p.MaxBoxDelta);
            string px = c.Pixels is null ? "n/a" : Runner.Percent(c.Pixels.Fraction);
            string first = c.Findings.Count == 0 ? string.Empty : c.Findings[0].Message.Replace("|", "\\|", StringComparison.Ordinal);
            sb.Append(CultureInfo.InvariantCulture, $"| `{c.Id}` | {c.Verdict} | {maxBox:0.####} | {px} | {c.Findings.Count}{(first.Length > 0 ? ": " + first : string.Empty)} |\n");
        }

        sb.Append('\n');
        return sb.ToString();
    }
}
