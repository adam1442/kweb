using System.Globalization;

namespace Kweb.Conformance.Compare;

internal static class Program
{
    private const string Usage = """
        Kweb.Conformance.Compare --reference <dir> --candidate <dir> --out <dir> [options]
          --summary <file>       append a GitHub step-summary table to <file>
          --strict               zero tolerance, no anti-aliasing allowance, expected-failure ignored (determinism check)
          --images all           also copy images of passing cases (default: only non-passing)
          --generated-at <iso>   timestamp written to report.json (default: now, UTC)
        Exit codes: 0 no regression, 1 regression or unexpected pass, 2 usage or input error.
        """;

    private static int Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            Dictionary<string, string> a = Parse(args);
            string Need(string k) => a.TryGetValue(k, out string? v) ? v : throw new ArgumentException($"missing --{k}");
            var options = new RunOptions(
                Need("reference"),
                Need("candidate"),
                Need("out"),
                a.GetValueOrDefault("summary"),
                a.ContainsKey("strict"),
                a.GetValueOrDefault("images") == "all",
                a.GetValueOrDefault("generated-at") ?? DateTimeOffset.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
            (Report report, int code) = Runner.Run(options);
            Console.WriteLine($"{report.Mode}: {report.Summary.Total} cases, {report.Summary.Pass} pass, {report.Summary.Fail} fail, {report.Summary.ExpectedFailure} expected-failure, {report.Summary.UnexpectedPass} unexpected-pass");
            foreach (CaseReport c in report.Cases.Where(c => c.Verdict is Verdicts.Fail or Verdicts.UnexpectedPass))
            {
                Console.Error.WriteLine($"{c.Verdict.ToUpperInvariant()} {c.Id}: {c.Findings.Count} finding(s); first: {(c.Findings.Count > 0 ? c.Findings[0].Message : "(passed although a failure was expected)")}");
            }

            return code;
        }
        catch (Exception e) when (e is ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(e.Message);
            Console.Error.WriteLine(Usage);
            return 2;
        }
    }

    private static Dictionary<string, string> Parse(string[] args)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"unexpected argument '{args[i]}'");
            }

            string key = args[i][2..];
            if (key == "strict")
            {
                map[key] = "true";
            }
            else if (i + 1 < args.Length)
            {
                map[key] = args[++i];
            }
            else
            {
                throw new ArgumentException($"--{key} needs a value");
            }
        }

        return map;
    }
}
