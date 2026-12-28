namespace Kweb.Matrix;

internal sealed record MatrixPaths(string Snapshot, string Priority, string Features, string Cases, string Behaviours, string MatrixDir)
{
    public static MatrixPaths ForRoot(string root) => new(
        Path.Combine(root, "tools", "matrix", "snapshot"),
        Path.Combine(root, "docs", "support-matrix", "priority.json"),
        Path.Combine(root, "docs", "support-matrix", "features.json"),
        Path.Combine(root, "tests", "conformance", "cases"),
        Path.Combine(root, "docs", "support-matrix", "behaviours.json"),
        Path.Combine(root, "docs", "support-matrix"));
}

/// <summary>Rebuilds the matrix from source data and results and reports every place where the files on disk claim more (or anything else) than that.</summary>
internal static class Verifier
{
    public static ComputeResult Build(MatrixPaths p, IReadOnlyList<ReportInfo> reports)
    {
        FeaturesFile imported = WebrefImporter.Import(p.Snapshot, p.Priority);
        return StatusComputer.Compute(imported, CaseIndex.Scan(p.Cases), BehaviourFile.Read(p.Behaviours), reports);
    }

    public static IReadOnlyList<string> Verify(MatrixPaths p, IReadOnlyList<ReportInfo> reports)
    {
        var problems = new List<string>();
        ComputeResult expected = Build(p, reports);
        problems.AddRange(expected.Errors);

        if (!File.Exists(p.Features))
        {
            problems.Add($"{p.Features} does not exist");
            return problems;
        }

        string diskText = File.ReadAllText(p.Features);
        FeaturesFile disk = FeaturesFile.Parse(diskText);
        Dictionary<string, FeatureRow> have = disk.Features.ToDictionary(r => r.Id, StringComparer.Ordinal);
        expected = expected with { File = KeepEarlierDates(expected.File, have) };
        Dictionary<string, FeatureRow> want = expected.File.Features.ToDictionary(r => r.Id, StringComparer.Ordinal);

        foreach (FeatureRow row in disk.Features)
        {
            if (!want.TryGetValue(row.Id, out FeatureRow? w))
            {
                problems.Add($"row '{row.Id}' is not in the source data");
            }
            else if (row.Status != w.Status)
            {
                problems.Add($"row '{row.Id}' claims status '{row.Status}' but the results prove '{w.Status}'");
            }
            else if (row != w && !row.Tests.SequenceEqual(w.Tests) || row.Tier != w.Tier || row.Notes != w.Notes || row.LastVerified != w.LastVerified)
            {
                problems.Add($"row '{row.Id}' differs from the generated row (tests, tier, notes or lastVerified)");
            }
        }

        problems.AddRange(want.Keys.Where(k => !have.ContainsKey(k)).Select(k => $"row '{k}' is missing from features.json"));

        if (problems.Count == 0 && !string.Equals(diskText, expected.File.Serialize(), StringComparison.Ordinal))
        {
            problems.Add("features.json is not byte-identical to the generated output (header, counts or formatting)");
        }

        foreach ((string name, string content) in MatrixRenderer.Render(expected.File))
        {
            string path = Path.Combine(p.MatrixDir, name);
            if (!File.Exists(path))
            {
                problems.Add($"{name} is missing; run 'render'");
            }
            else if (!string.Equals(File.ReadAllText(path), content, StringComparison.Ordinal))
            {
                string[] a = File.ReadAllText(path).Split('\n');
                string[] b = content.Split('\n');
                int i = 0;
                while (i < Math.Min(a.Length, b.Length) && a[i] == b[i])
                {
                    i++;
                }

                string claim = i < a.Length ? a[i] : "(end of file)";
                problems.Add($"{name} differs from the generated output at line {i + 1}: '{(claim.Length > 160 ? claim[..160] : claim)}'");
            }
        }

        return problems;
    }

    // lastVerified is the day of the run that produced the statuses, not a capability claim: a later run that proves the
    // same row must not make the committed files stale. A date newer than the results is still rejected.
    private static FeaturesFile KeepEarlierDates(FeaturesFile expected, Dictionary<string, FeatureRow> disk) => expected with
    {
        Features = [.. expected.Features.Select(row =>
            row.LastVerified is { } proven && disk.TryGetValue(row.Id, out FeatureRow? d) && d.LastVerified is { } claimed
            && string.CompareOrdinal(claimed, proven) <= 0
                ? row with { LastVerified = claimed }
                : row)],
    };
}
