using System.Globalization;
using System.Net;
using System.Text;

namespace Kweb.Conformance.Compare;

/// <summary>Self-contained report.html: summary, per-case findings, per-probe deltas and side-by-side images.</summary>
internal static class HtmlReport
{
    public static string Render(Report r)
    {
        static string E(string s) => WebUtility.HtmlEncode(s);
        var sb = new StringBuilder();
        sb.Append("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>kweb conformance report</title><style>");
        sb.Append("body{font:14px/1.4 system-ui,sans-serif;margin:16px;color:#111}table{border-collapse:collapse;margin:6px 0}td,th{border:1px solid #bbb;padding:2px 8px;text-align:left}");
        sb.Append(".pass{color:#060}.fail,.unexpected-pass{color:#b00;font-weight:bold}.expected-failure{color:#850}details{margin:8px 0;border:1px solid #ccc;padding:4px 8px}");
        sb.Append(".imgs{display:flex;gap:12px;flex-wrap:wrap}.imgs figure{margin:0}.imgs img{border:1px solid #888;max-width:100%;image-rendering:pixelated}");
        sb.Append("</style></head><body>");
        sb.Append(CultureInfo.InvariantCulture, $"<h1>Conformance report ({E(r.Mode)})</h1>");
        sb.Append(CultureInfo.InvariantCulture, $"<p>reference: {E(r.Reference.Name)} {E(r.Reference.Version)} &middot; candidate: {E(r.Candidate.Name)} {E(r.Candidate.Version)} &middot; generated {E(r.GeneratedAt)}</p>");
        sb.Append(CultureInfo.InvariantCulture, $"<p>{r.Summary.Total} cases: {r.Summary.Pass} pass, {r.Summary.Fail} fail, {r.Summary.ExpectedFailure} expected-failure, {r.Summary.UnexpectedPass} unexpected-pass</p>");
        foreach (CaseReport c in r.Cases)
        {
            sb.Append(CultureInfo.InvariantCulture, $"<details{(c.Verdict == Verdicts.Pass ? string.Empty : " open")}><summary><span class=\"{E(c.Verdict)}\">{E(c.Verdict)}</span> <code>{E(c.Id)}</code> ({E(c.Kind)})</summary>");
            sb.Append(CultureInfo.InvariantCulture, $"<p>features: {E(string.Join(", ", c.Features))}<br>tolerance: box {c.Tolerance.BoxPx} px, pixels {Runner.Percent(c.Tolerance.PixelFraction)} at channel delta {c.Tolerance.ChannelDelta}, anti-aliasing ignored: {c.Tolerance.IgnoreAntiAliasing}</p>");
            if (c.ExpectedFailure is not null)
            {
                sb.Append(CultureInfo.InvariantCulture, $"<p>expected failure: {E(c.ExpectedFailure.Reason)} ({E(c.ExpectedFailure.Issue)})</p>");
            }

            if (c.Pixels is not null)
            {
                sb.Append(CultureInfo.InvariantCulture, $"<p>pixels: {c.Pixels.Differing} differing, {c.Pixels.AntiAliasIgnored} anti-aliasing only, of {c.Pixels.Total} ({Runner.Percent(c.Pixels.Fraction)}); max perceptual delta {c.Pixels.MaxPerceptualDelta:0.0000}</p>");
            }

            if (c.Findings.Count > 0)
            {
                sb.Append("<table><tr><th>category</th><th>probe</th><th>message</th><th>delta</th><th>limit</th></tr>");
                foreach (Finding f in c.Findings)
                {
                    sb.Append(CultureInfo.InvariantCulture, $"<tr><td>{E(f.Category)}</td><td>{E(f.Probe ?? string.Empty)}</td><td>{E(f.Message)}</td><td>{f.Delta?.ToString("0.####", CultureInfo.InvariantCulture)}</td><td>{f.Limit?.ToString("0.####", CultureInfo.InvariantCulture)}</td></tr>");
                }

                sb.Append("</table>");
            }

            if (c.Probes.Count > 0)
            {
                sb.Append("<table><tr><th>probe</th><th>max box delta (px)</th><th>style mismatches</th><th>text mismatches</th></tr>");
                foreach (ProbeDelta p in c.Probes)
                {
                    sb.Append(CultureInfo.InvariantCulture, $"<tr><td>{E(p.Selector)}[{p.Index}]</td><td>{p.MaxBoxDelta:0.####}</td><td>{p.StyleMismatches}</td><td>{p.TextMismatches}</td></tr>");
                }

                sb.Append("</table>");
            }

            string id = Uri.EscapeDataString(c.Id);
            sb.Append(CultureInfo.InvariantCulture, $"<div class=\"imgs\"><figure><figcaption>reference</figcaption><img src=\"images/{id}.ref.png\" alt=\"\" onerror=\"this.parentNode.remove()\"></figure><figure><figcaption>candidate</figcaption><img src=\"images/{id}.cand.png\" alt=\"\" onerror=\"this.parentNode.remove()\"></figure><figure><figcaption>diff (red = counted, yellow = anti-aliasing only)</figcaption><img src=\"images/{id}.diff.png\" alt=\"\" onerror=\"this.parentNode.remove()\"></figure></div></details>");
        }

        sb.Append("</body></html>\n");
        return sb.ToString();
    }
}
