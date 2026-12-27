using System.Globalization;

namespace Kweb.Matrix;

internal static class Program
{
    private const string Usage = """
        Kweb.Matrix <command> [--root <repo>] [--reports <report.json>...]
          import-webref   build docs/support-matrix/features.json from tools/matrix/snapshot (all rows not-supported)
          compute         recompute statuses of features.json from linked cases and kweb reports (rewrites the file)
          render          write the Markdown tables next to features.json
          verify          fail when features.json or a Markdown table claims anything the results do not prove
        Reports whose candidate engine is not 'kweb' are ignored with a warning.
        Exit codes: 0 ok, 1 problems found, 2 usage or input error.
        """;

    private static int Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            if (args.Length == 0)
            {
                throw new ArgumentException("missing command");
            }

            string command = args[0];
            string root = Directory.GetCurrentDirectory();
            var reportFiles = new List<string>();
            for (int i = 1; i < args.Length; i++)
            {
                if (args[i] == "--root" && i + 1 < args.Length)
                {
                    root = args[++i];
                }
                else if (args[i] == "--reports")
                {
                    while (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                    {
                        reportFiles.Add(args[++i]);
                    }
                }
                else
                {
                    throw new ArgumentException($"unexpected argument '{args[i]}'");
                }
            }

            MatrixPaths p = MatrixPaths.ForRoot(Path.GetFullPath(root));
            ReportInfo[] reports = [.. reportFiles.Select(ReportReader.Read)];
            switch (command)
            {
                case "import-webref":
                    FeaturesFile imported = WebrefImporter.Import(p.Snapshot, p.Priority);
                    File.WriteAllText(p.Features, imported.Serialize());
                    Console.WriteLine($"features.json: {imported.Features.Count} rows ({string.Join(", ", imported.Counts.Select(c => $"{c.Key} {c.Value}"))})");
                    return 0;
                case "compute":
                    ComputeResult computed = StatusComputer.Compute(FeaturesFile.Parse(File.ReadAllText(p.Features)), CaseIndex.Scan(p.Cases), BehaviourFile.Read(p.Behaviours), reports);
                    Print(computed);
                    if (computed.Errors.Count > 0)
                    {
                        return 1;
                    }

                    File.WriteAllText(p.Features, computed.File.Serialize());
                    Console.WriteLine($"statuses: {string.Join(", ", computed.File.Features.GroupBy(r => r.Status).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Key} {g.Count()}"))}");
                    return 0;
                case "render":
                    foreach ((string name, string content) in MatrixRenderer.Render(FeaturesFile.Parse(File.ReadAllText(p.Features))))
                    {
                        File.WriteAllText(Path.Combine(p.MatrixDir, name), content);
                        Console.WriteLine($"wrote {name}");
                    }

                    return 0;
                case "verify":
                    IReadOnlyList<string> problems = Verifier.Verify(p, reports);
                    foreach (string problem in problems)
                    {
                        Console.Error.WriteLine("MATRIX: " + problem);
                    }

                    Console.WriteLine(problems.Count == 0 ? "matrix verified: every claimed status is proven by the results" : $"{problems.Count} problem(s)");
                    return problems.Count == 0 ? 0 : 1;
                default:
                    throw new ArgumentException($"unknown command '{command}'");
            }
        }
        catch (Exception e) when (e is ArgumentException or IOException or InvalidDataException or System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException)
        {
            Console.Error.WriteLine(e.Message);
            Console.Error.WriteLine(Usage);
            return 2;
        }
    }

    private static void Print(ComputeResult r)
    {
        foreach (string w in r.Warnings)
        {
            Console.Error.WriteLine("warning: " + w);
        }

        foreach (string e in r.Errors)
        {
            Console.Error.WriteLine("error: " + e);
        }
    }
}
