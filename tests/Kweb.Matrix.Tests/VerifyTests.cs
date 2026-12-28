namespace Kweb.Matrix.Tests;

public class VerifyTests
{
    private static string[] Verify(string root, params string[] reports) =>
        [.. Verifier.Verify(MatrixPaths.ForRoot(root), [.. reports.Select(ReportReader.Read)])];

    [Fact]
    public void The_committed_matrix_is_verified()
    {
        Assert.Empty(Verify(Repo.Root));
    }

    [Fact]
    public void A_hand_edited_supported_status_is_rejected()
    {
        string root = Repo.Scratch();
        string features = Path.Combine(root, "docs", "support-matrix", "features.json");
        string text = File.ReadAllText(features);
        int at = text.IndexOf("\"id\": \"css:display\"", StringComparison.Ordinal);
        int status = text.IndexOf("\"status\": \"not-supported\"", at, StringComparison.Ordinal);
        File.WriteAllText(features, text[..status] + "\"status\": \"supported\"" + text[(status + "\"status\": \"not-supported\"".Length)..]);

        string[] problems = Verify(root);

        Assert.Contains(problems, p => p.Contains("'css:display' claims status 'supported' but the results prove 'not-supported'", StringComparison.Ordinal));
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
        Directory.Delete(Path.Combine(root, "tests", "conformance", "cases", "style"), recursive: true);
        Directory.Delete(Path.Combine(root, "tests", "conformance", "cases", "layout-block"), recursive: true);
        MatrixPaths paths = MatrixPaths.ForRoot(root);
        File.WriteAllText(paths.Behaviours, """{ "schema": 1, "behaviours": { "css:display": ["block", "none"] } }""");
        string report = Repo.WriteReport(
            root,
            "kweb",
            ("layout.block.auto-size", "pass", ["css:display#block"]),
            ("layout.block.explicit-size", "pass", ["css:display#block"]),
            ("layout.display.none", "pass", ["css:display#none"]));

        // features.json still says not-supported, so the files are stale with respect to the report.
        Assert.Contains(Verify(root, report), p => p.Contains("'css:display' claims status 'not-supported' but the results prove 'supported'", StringComparison.Ordinal));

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
