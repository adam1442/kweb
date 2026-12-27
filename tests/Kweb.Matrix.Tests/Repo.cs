using System.Text.Json;

namespace Kweb.Matrix.Tests;

internal static class Repo
{
    public static string Root { get; } = FindRoot();

    private static string FindRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "kweb.slnx")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("kweb.slnx not found above the test binaries");
    }

    public static string TempDir()
    {
        string d = Path.Combine(Path.GetTempPath(), "kweb-matrix-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        return d;
    }

    /// <summary>Copies the inputs of the matrix (snapshot, priority, behaviours, cases, generated files) into a scratch repository.</summary>
    public static string Scratch()
    {
        string target = TempDir();
        foreach (string rel in new[] { "tools/matrix/snapshot", "docs/support-matrix", "tests/conformance/cases" })
        {
            CopyDirectory(Path.Combine(Root, rel), Path.Combine(target, rel));
        }

        return target;
    }

    public static void CopyDirectory(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string f in Directory.EnumerateFiles(from))
        {
            File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
        }

        foreach (string d in Directory.EnumerateDirectories(from))
        {
            CopyDirectory(d, Path.Combine(to, Path.GetFileName(d)));
        }
    }

    public static string WriteReport(string dir, string engine, params (string Id, string Verdict, string[] Features)[] cases)
    {
        string path = Path.Combine(dir, $"report-{Guid.NewGuid():N}.json");
        var doc = new
        {
            schema = 1,
            generatedAt = "2027-01-05T10:00:00Z",
            mode = "parity",
            reference = new { name = "chromium", version = "1" },
            candidate = new { name = engine, version = "0.1" },
            cases = cases.Select(c => new { id = c.Id, verdict = c.Verdict, features = c.Features }).ToArray(),
        };
        File.WriteAllText(path, JsonSerializer.Serialize(doc));
        return path;
    }
}
