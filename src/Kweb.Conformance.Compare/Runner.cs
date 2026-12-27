using System.Globalization;
using System.Text.Json;

namespace Kweb.Conformance.Compare;

internal sealed record RunOptions(string ReferenceDir, string CandidateDir, string OutDir, string? SummaryFile, bool Strict, bool AllImages, string GeneratedAt);

/// <summary>Compares two result sets and writes report.json, report.html, images and the step summary.</summary>
internal static class Runner
{
    public static (Report Report, int ExitCode) Run(RunOptions o)
    {
        ResultSet reference = ResultSet.Load(o.ReferenceDir);
        ResultSet candidate = ResultSet.Load(o.CandidateDir);
        Directory.CreateDirectory(o.OutDir);
        string images = Path.Combine(o.OutDir, "images");

        var cases = new List<CaseReport>();
        foreach ((string id, ResultDocument refDoc) in reference.Documents)
        {
            if (!candidate.Documents.TryGetValue(id, out ResultDocument? candDoc))
            {
                cases.Add(CaseComparer.Missing(refDoc, o.Strict));
                continue;
            }

            PixelBuffer? rp = TryDecode(reference.ScreenshotPath(refDoc));
            PixelBuffer? cp = TryDecode(candidate.ScreenshotPath(candDoc));
            (CaseReport caseReport, PixelBuffer? diff) = CaseComparer.Compare(refDoc, candDoc, rp, cp, o.Strict);
            cases.Add(caseReport);

            if (o.AllImages || caseReport.Verdict != Verdicts.Pass)
            {
                Directory.CreateDirectory(images);
                if (File.Exists(reference.ScreenshotPath(refDoc)))
                {
                    File.Copy(reference.ScreenshotPath(refDoc), Path.Combine(images, id + ".ref.png"), true);
                }

                if (File.Exists(candidate.ScreenshotPath(candDoc)))
                {
                    File.Copy(candidate.ScreenshotPath(candDoc), Path.Combine(images, id + ".cand.png"), true);
                }

                if (diff is not null)
                {
                    File.WriteAllBytes(Path.Combine(images, id + ".diff.png"), diff.EncodePng());
                }
            }
        }

        foreach (string extra in candidate.Documents.Keys.Where(k => !reference.Documents.ContainsKey(k)))
        {
            CaseResultStub(cases, candidate.Documents[extra]);
        }

        var summary = new Summary(
            cases.Count,
            cases.Count(c => c.Verdict == Verdicts.Pass),
            cases.Count(c => c.Verdict == Verdicts.Fail),
            cases.Count(c => c.Verdict == Verdicts.ExpectedFailure),
            cases.Count(c => c.Verdict == Verdicts.UnexpectedPass));
        var report = new Report(1, o.GeneratedAt, o.Strict ? "strict" : "parity", reference.EngineOf(), candidate.EngineOf(), summary, cases);

        File.WriteAllText(Path.Combine(o.OutDir, "report.json"), JsonSerializer.Serialize(report, ResultSet.JsonOptions) + "\n");
        File.WriteAllText(Path.Combine(o.OutDir, "report.html"), HtmlReport.Render(report));
        if (o.SummaryFile is not null)
        {
            File.AppendAllText(o.SummaryFile, MarkdownSummary.Render(report));
        }

        return (report, summary.Fail > 0 || summary.UnexpectedPass > 0 ? 1 : 0);
    }

    private static void CaseResultStub(List<CaseReport> cases, ResultDocument extra) =>
        cases.Add(new CaseReport(
            extra.CaseId,
            extra.Case.Kind,
            extra.Case.Features,
            false,
            "pass",
            Verdicts.Fail,
            new ToleranceReport(0, 0, 0, false),
            [new Finding("structure", null, "candidate produced a result for a case the reference does not have", null, null)],
            [],
            null,
            null));

    private static PixelBuffer? TryDecode(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return PixelBuffer.Decode(path);
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    internal static string Percent(double fraction) => (fraction * 100).ToString("0.####", CultureInfo.InvariantCulture) + " %";
}
