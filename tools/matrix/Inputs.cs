using System.Text.Json;
using System.Text.RegularExpressions;

namespace Kweb.Matrix;

/// <summary>A conformance case found on disk (its feature links come from the kweb-case metadata block).</summary>
internal sealed record CaseInfo(string Id, IReadOnlyList<string> Features);

/// <summary>One report.json produced by Kweb.Conformance.Compare.</summary>
internal sealed record ReportCaseInfo(string Id, string Verdict, IReadOnlyList<string> Features);

internal sealed record ReportInfo(string File, string CandidateEngine, string GeneratedAt, IReadOnlyList<ReportCaseInfo> Cases);

internal static partial class CaseIndex
{
    public static IReadOnlyList<CaseInfo> Scan(string casesDir)
    {
        var result = new List<CaseInfo>();
        if (!Directory.Exists(casesDir))
        {
            return result;
        }

        foreach (string file in Directory.EnumerateFiles(casesDir, "*.html", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            Match m = MetaBlock().Match(File.ReadAllText(file));
            if (!m.Success)
            {
                throw new InvalidDataException($"{file}: no kweb-case metadata block");
            }

            using JsonDocument doc = JsonDocument.Parse(m.Groups[1].Value);
            string id = doc.RootElement.GetProperty("id").GetString()!;
            string[] features = [.. doc.RootElement.GetProperty("features").EnumerateArray().Select(e => e.GetString()!)];
            result.Add(new CaseInfo(id, features));
        }

        return result;
    }

    [GeneratedRegex("""<script\s+type="application/json"\s+id="kweb-case"\s*>([\s\S]*?)</script>""")]
    private static partial Regex MetaBlock();
}

internal static class ReportReader
{
    public static ReportInfo Read(string file)
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(file));
        JsonElement root = doc.RootElement;
        string engine = root.GetProperty("candidate").GetProperty("name").GetString()!;
        string generated = root.GetProperty("generatedAt").GetString()!;
        var cases = new List<ReportCaseInfo>();
        foreach (JsonElement c in root.GetProperty("cases").EnumerateArray())
        {
            cases.Add(new ReportCaseInfo(
                c.GetProperty("id").GetString()!,
                c.GetProperty("verdict").GetString()!,
                [.. c.GetProperty("features").EnumerateArray().Select(e => e.GetString()!)]));
        }

        return new ReportInfo(file, engine, generated, cases);
    }
}

/// <summary>docs/support-matrix/behaviours.json: the documented behaviour ids that a feature needs a passing case for.</summary>
internal static class BehaviourFile
{
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Read(string file)
    {
        var map = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (!File.Exists(file))
        {
            return map;
        }

        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(file));
        foreach (JsonProperty p in doc.RootElement.GetProperty("behaviours").EnumerateObject())
        {
            map[p.Name] = [.. p.Value.EnumerateArray().Select(e => e.GetString()!)];
        }

        return map;
    }
}
