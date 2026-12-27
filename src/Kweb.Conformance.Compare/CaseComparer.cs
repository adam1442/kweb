namespace Kweb.Conformance.Compare;

/// <summary>Full comparison of one case: boxes, styles, text, pixels, tolerance policy and expected-failure state.</summary>
internal static class CaseComparer
{
    public static (CaseReport Report, PixelBuffer? Diff) Compare(
        ResultDocument reference,
        ResultDocument candidate,
        PixelBuffer? referencePixels,
        PixelBuffer? candidatePixels,
        bool strict)
    {
        bool hasText = reference.Probes.Any(p => p.Elements.Any(e => e.TextFragments.Count > 0));
        (Tolerance tol, IReadOnlyList<string> problems) = strict
            ? (Tolerance.Strict, (IReadOnlyList<string>)[])
            : Tolerance.Resolve(reference.Case.Tolerance, hasText);

        var findings = new List<Finding>();
        foreach (string p in problems)
        {
            findings.Add(new Finding("tolerance", null, p, null, null));
        }

        if (reference.CaseId != candidate.CaseId)
        {
            findings.Add(new Finding("structure", null, $"case id differs: {reference.CaseId} vs {candidate.CaseId}", null, null));
        }

        (List<Finding> boxFindings, List<ProbeDelta> probes) = BoxComparer.Compare(reference, candidate, tol);
        findings.AddRange(boxFindings);

        PixelReport? pixelReport = null;
        PixelBuffer? diff = null;
        if (referencePixels is null || candidatePixels is null)
        {
            findings.Add(new Finding("pixels", null, "screenshot missing or unreadable in " + (referencePixels is null ? "reference" : "candidate"), null, null));
        }
        else if (referencePixels.Width != candidatePixels.Width || referencePixels.Height != candidatePixels.Height)
        {
            findings.Add(new Finding("pixels", null, $"screenshot size differs: {referencePixels.Width}x{referencePixels.Height} vs {candidatePixels.Width}x{candidatePixels.Height}", null, null));
        }
        else
        {
            PixelResult pr = PixelComparer.Compare(referencePixels, candidatePixels, tol);
            diff = pr.Diff;
            pixelReport = new PixelReport(referencePixels.Width, referencePixels.Height, pr.Total, pr.Differing, pr.AntiAliasIgnored, pr.Fraction, pr.MaxPerceptualDelta);
            if (Math.Round(pr.Fraction, 9) > tol.PixelFraction)
            {
                findings.Add(new Finding("pixels", null, $"{pr.Differing} of {pr.Total} pixels differ ({pr.Fraction:P4}); {pr.AntiAliasIgnored} anti-aliasing-only pixels ignored", pr.Fraction, tol.PixelFraction));
            }
        }

        ExpectedFailure? expected = strict ? null : reference.Case.ExpectedFailure;
        bool failed = findings.Count > 0;
        string verdict = (expected is not null, failed) switch
        {
            (false, false) => Verdicts.Pass,
            (false, true) => Verdicts.Fail,
            (true, true) => Verdicts.ExpectedFailure,
            (true, false) => Verdicts.UnexpectedPass,
        };

        var report = new CaseReport(
            reference.CaseId,
            reference.Case.Kind,
            reference.Case.Features,
            hasText,
            expected is null ? "pass" : "expected-failure",
            verdict,
            new ToleranceReport(tol.BoxPx, tol.PixelFraction, tol.ChannelDelta, tol.IgnoreAntiAliasing),
            findings,
            probes,
            pixelReport,
            expected);
        return (report, diff);
    }

    /// <summary>Report entry for a case that the candidate did not produce.</summary>
    public static CaseReport Missing(ResultDocument reference, bool strict)
    {
        bool hasText = reference.Probes.Any(p => p.Elements.Any(e => e.TextFragments.Count > 0));
        Tolerance tol = strict ? Tolerance.Strict : Tolerance.DefaultFor(hasText);
        ExpectedFailure? expected = strict ? null : reference.Case.ExpectedFailure;
        return new CaseReport(
            reference.CaseId,
            reference.Case.Kind,
            reference.Case.Features,
            hasText,
            expected is null ? "pass" : "expected-failure",
            expected is null ? Verdicts.Fail : Verdicts.ExpectedFailure,
            new ToleranceReport(tol.BoxPx, tol.PixelFraction, tol.ChannelDelta, tol.IgnoreAntiAliasing),
            [new Finding("missing", null, "candidate produced no result for this case", null, null)],
            [],
            null,
            expected);
    }
}
