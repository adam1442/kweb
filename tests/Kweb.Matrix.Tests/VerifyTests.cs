namespace Kweb.Matrix.Tests;

public class VerifyTests
{
    private static string[] Verify(string root, params string[] reports) =>
        [.. Verifier.Verify(MatrixPaths.ForRoot(root), [.. reports.Select(ReportReader.Read)])];

    // The slimmed report of the last CI parity run (tools/slim-report.py). CI verifies the same files against a fresh run.
    private static string Evidence => Path.Combine(Repo.Root, "tests", "conformance", "evidence", "kweb-parity.json");

    [Fact]
    public void The_committed_matrix_is_verified()
    {
        Assert.Empty(Verify(Repo.Root, Evidence));
    }

    [Fact]
    public void A_later_run_keeps_the_committed_date_but_a_date_newer_than_the_results_is_rejected()
    {
        string root = Repo.Scratch();
        string report = Path.Combine(root, "later.json");
        File.WriteAllText(report, System.Text.RegularExpressions.Regex.Replace(
            File.ReadAllText(Evidence), "\"generatedAt\":\"[^\"]*\"", "\"generatedAt\":\"2999-01-01T00:00:00Z\""));
        Assert.Empty(Verify(root, report));

        File.WriteAllText(report, System.Text.RegularExpressions.Regex.Replace(
            File.ReadAllText(Evidence), "\"generatedAt\":\"[^\"]*\"", "\"generatedAt\":\"2000-01-01T00:00:00Z\""));
        Assert.Contains(Verify(root, report), p => p.Contains("lastVerified", StringComparison.Ordinal));
        Directory.Delete(root, true);
    }

    [Fact]
    public void A_hand_edited_supported_status_is_rejected()
    {
        string root = Repo.Scratch();
        string features = Path.Combine(root, "docs", "support-matrix", "features.json");
        string text = File.ReadAllText(features);
        // Any row that the committed evidence proves as partial works; picking it from the file keeps this test independent of
        // which features happen to be partial at a given time.
        string id = FeaturesFile.Parse(text).Features.First(r => r.Status == Statuses.Partial).Id;
        var status = new System.Text.RegularExpressions.Regex("(\"id\": \"" + System.Text.RegularExpressions.Regex.Escape(id) + "\",[\\s\\S]*?\"status\": \")partial\"");
        Assert.Matches(status, text);
        File.WriteAllText(features, status.Replace(text, "$1supported\"", 1));

        string[] problems = Verify(root, Evidence);

        Assert.Contains(problems, p => p.Contains($"'{id}' claims status 'supported' but the results prove 'partial'", StringComparison.Ordinal));
        Directory.Delete(root, true);
    }

    [Fact]
    public void A_hand_edited_markdown_table_is_rejected()
    {
        string root = Repo.Scratch();
        string md = Path.Combine(root, "docs", "support-matrix", "css-properties.md");
        string text = File.ReadAllText(md);
        File.WriteAllText(md, text.Replace("| P0 | not-supported |", "| P0 | supported |", StringComparison.Ordinal));
        Assert.Contains(Verify(root), p => p.StartsWith("css-properties.md differs", StringComparison.Ordinal));
        Directory.Delete(root, true);
    }

    [Fact]
    public void A_proven_status_is_accepted_after_compute_and_render_and_stale_files_are_rejected()
    {
        string root = Repo.Scratch();
        // The synthetic report below proves css:display with the layout cases only; other real cases that link it are left out.
        foreach (string directory in Directory.GetDirectories(Path.Combine(root, "tests", "conformance", "cases")).Where(d => Path.GetFileName(d) != "layout"))
        {
            Directory.Delete(directory, recursive: true);
        }

        MatrixPaths paths = MatrixPaths.ForRoot(root);
        File.WriteAllText(paths.Behaviours, """{ "schema": 1, "behaviours": { "css:display": ["block", "none"] } }""");
        string report = Repo.WriteReport(
            root,
            "kweb",
            ("layout.block.auto-size", "pass", ["css:display#block"]),
            ("layout.block.explicit-size", "pass", ["css:display#block"]),
            ("layout.display.none", "pass", ["css:display#none"]));

        // The committed features.json is regenerated from the full evidence; put the row back to the state before this report proved it,
        // so the files are stale with respect to the report.
        string stale = paths.Features;
        File.WriteAllText(stale, new System.Text.RegularExpressions.Regex("(\"id\": \"css:display\",[\\s\\S]*?\"status\": \")[a-z-]+\"")
            .Replace(File.ReadAllText(stale), "$1partial\"", 1));
        Assert.Contains(Verify(root, report), p => p.Contains("'css:display' claims status 'partial' but the results prove 'supported'", StringComparison.Ordinal));

        ComputeResult computed = Verifier.Build(paths, [ReportReader.Read(report)]);
        Assert.Empty(computed.Errors);
        File.WriteAllText(paths.Features, computed.File.Serialize());
        foreach ((string name, string content) in MatrixRenderer.Render(computed.File))
        {
            File.WriteAllText(Path.Combine(paths.MatrixDir, name), content);
        }

        Assert.Empty(Verify(root, report));
        Assert.Equal(Statuses.Supported, computed.File.Features.Single(r => r.Id == "css:display").Status);
        // the same files are rejected as soon as the proving report is gone
        Assert.NotEmpty(Verify(root));
        Directory.Delete(root, true);
    }

    [Fact]
    public void Render_is_deterministic_and_escapes_table_pipes()
    {
        FeaturesFile f = FeaturesFile.Parse(File.ReadAllText(MatrixPaths.ForRoot(Repo.Root).Features));
        IReadOnlyDictionary<string, string> a = MatrixRenderer.Render(f);
        IReadOnlyDictionary<string, string> b = MatrixRenderer.Render(f);
        Assert.Equal(a.OrderBy(x => x.Key), b.OrderBy(x => x.Key));
        Assert.Contains("`css-combinator:\\|\\|`", a["css-selectors.md"], StringComparison.Ordinal);
    }
}
