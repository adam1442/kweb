namespace Kweb.Conformance.Compare;

/// <summary>Compares boxes, client rect lists, scroll metrics, computed styles and text fragments (SPEC section 4, items 1 and 2).</summary>
internal static class BoxComparer
{
    public static (List<Finding> Findings, List<ProbeDelta> Probes) Compare(ResultDocument reference, ResultDocument candidate, Tolerance tol)
    {
        var findings = new List<Finding>();
        var deltas = new List<ProbeDelta>();

        if (reference.Viewport != candidate.Viewport)
        {
            findings.Add(new Finding("structure", null, $"viewport differs: {reference.Viewport} vs {candidate.Viewport}", null, null));
        }

        double docMax = 0;
        Number(findings, ref docMax, "box", "document", "scrollWidth", reference.Document.ScrollWidth, candidate.Document.ScrollWidth, tol.BoxPx);
        Number(findings, ref docMax, "box", "document", "scrollHeight", reference.Document.ScrollHeight, candidate.Document.ScrollHeight, tol.BoxPx);

        foreach (ProbeResult rp in reference.Probes)
        {
            ProbeResult? cp = candidate.Probes.FirstOrDefault(p => p.Selector == rp.Selector);
            if (cp is null)
            {
                findings.Add(new Finding("structure", rp.Selector, "probe missing in candidate", null, null));
                continue;
            }

            if (rp.Elements.Count != cp.Elements.Count)
            {
                findings.Add(new Finding("structure", rp.Selector, $"matched elements: reference {rp.Elements.Count}, candidate {cp.Elements.Count}", null, null));
            }

            foreach (ElementResult re in rp.Elements)
            {
                ElementResult? ce = cp.Elements.FirstOrDefault(e => e.Index == re.Index);
                if (ce is null)
                {
                    continue;
                }

                deltas.Add(CompareElement(findings, $"{rp.Selector}[{re.Index}]", rp.Selector, re, ce, tol));
            }
        }

        return (findings, deltas);
    }

    private static ProbeDelta CompareElement(List<Finding> f, string label, string selector, ElementResult r, ElementResult c, Tolerance tol)
    {
        double max = 0;
        int styleMismatches = 0;
        int textMismatches = 0;

        if (r.Tag != c.Tag)
        {
            f.Add(new Finding("structure", label, $"tag differs: {r.Tag} vs {c.Tag}", null, null));
        }

        if (r.HasBox != c.HasBox)
        {
            f.Add(new Finding("box", label, $"hasBox differs: {r.HasBox} vs {c.HasBox}", null, null));
        }

        RectCheck(f, ref max, label, "rect", r.Rect, c.Rect, tol.BoxPx);

        if (r.ClientRects.Count != c.ClientRects.Count)
        {
            f.Add(new Finding("box", label, $"getClientRects count: reference {r.ClientRects.Count}, candidate {c.ClientRects.Count}", null, null));
        }
        else
        {
            for (int i = 0; i < r.ClientRects.Count; i++)
            {
                RectCheck(f, ref max, label, $"clientRects[{i}]", r.ClientRects[i], c.ClientRects[i], tol.BoxPx);
            }
        }

        if ((r.Offset is null) != (c.Offset is null))
        {
            f.Add(new Finding("box", label, "offset metrics present in only one result", null, null));
        }
        else if (r.Offset is not null && c.Offset is not null)
        {
            MetricsCheck(f, ref max, label, "offset", r.Offset, c.Offset, tol.BoxPx);
        }

        MetricsCheck(f, ref max, label, "client", r.Client, c.Client, tol.BoxPx);
        MetricsCheck(f, ref max, label, "scroll", r.Scroll, c.Scroll, tol.BoxPx);

        foreach ((string prop, string rv) in r.Styles.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            string nr = StyleNormalizer.Normalize(rv);
            if (!c.Styles.TryGetValue(prop, out string? cv))
            {
                styleMismatches++;
                f.Add(new Finding("style", label, $"{prop}: missing in candidate (reference '{nr}')", null, null));
                continue;
            }

            string nc = StyleNormalizer.Normalize(cv);
            if (!string.Equals(nr, nc, StringComparison.Ordinal))
            {
                styleMismatches++;
                f.Add(new Finding("style", label, $"{prop}: reference '{nr}', candidate '{nc}'", null, null));
            }
        }

        if (r.TextFragments.Count != c.TextFragments.Count)
        {
            textMismatches++;
            f.Add(new Finding("text", label, $"line fragments: reference {r.TextFragments.Count}, candidate {c.TextFragments.Count} (line breaks differ)", null, null));
        }
        else
        {
            for (int i = 0; i < r.TextFragments.Count; i++)
            {
                TextFragment rt = r.TextFragments[i];
                TextFragment ct = c.TextFragments[i];
                if (!string.Equals(rt.Text, ct.Text, StringComparison.Ordinal) || rt.Node != ct.Node)
                {
                    textMismatches++;
                    f.Add(new Finding("text", label, $"fragment[{i}] text: reference '{rt.Text}', candidate '{ct.Text}'", null, null));
                    continue;
                }

                RectCheck(f, ref max, label, $"textFragments[{i}]", rt.Rect, ct.Rect, tol.BoxPx);
            }
        }

        return new ProbeDelta(selector, r.Index, max, styleMismatches, textMismatches);
    }

    private static void RectCheck(List<Finding> f, ref double max, string label, string field, Rect a, Rect b, double tol)
    {
        Number(f, ref max, "box", label, $"{field}.x", a.X, b.X, tol);
        Number(f, ref max, "box", label, $"{field}.y", a.Y, b.Y, tol);
        Number(f, ref max, "box", label, $"{field}.w", a.W, b.W, tol);
        Number(f, ref max, "box", label, $"{field}.h", a.H, b.H, tol);
    }

    private static void MetricsCheck(List<Finding> f, ref double max, string label, string field, Metrics a, Metrics b, double tol)
    {
        Number(f, ref max, "box", label, $"{field}.width", a.Width, b.Width, tol);
        Number(f, ref max, "box", label, $"{field}.height", a.Height, b.Height, tol);
        Number(f, ref max, "box", label, $"{field}.left", a.Left, b.Left, tol);
        Number(f, ref max, "box", label, $"{field}.top", a.Top, b.Top, tol);
    }

    /// <summary>A delta equal to the tolerance passes; deltas are rounded to 1e-6 so representation noise cannot flip the verdict.</summary>
    private static void Number(List<Finding> f, ref double max, string category, string label, string field, double a, double b, double tol)
    {
        double delta = Math.Round(Math.Abs(a - b), 6);
        if (delta > max)
        {
            max = delta;
        }

        if (delta > tol)
        {
            f.Add(new Finding(category, label, $"{field}: reference {a:0.####}, candidate {b:0.####}", delta, tol));
        }
    }
}
