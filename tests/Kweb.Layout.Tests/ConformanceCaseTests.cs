using System.Text.Json;
using System.Text.RegularExpressions;
using Kweb.Layout.Dump;

namespace Kweb.Layout.Tests;

/// <summary>
/// Lays out every block layout conformance case, dumps it and compares the geometry and listed computed values with what
/// Chromium reported (0.02 px tolerance). Set KWEB_DUMP_DIR to keep the dumps.
/// </summary>
public sealed partial class ConformanceCaseTests
{
    private static string Root => Path.Combine(AppContext.BaseDirectory, "cases");

    // Every property Chromium captured must be present and equal; textFragments are not part of the reference.
    private static void Compare(JsonElement expected, JsonElement actual, string path, List<string> differences)
    {
        switch (expected.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (JsonProperty p in expected.EnumerateObject())
                {
                    Compare(p.Value, actual.GetProperty(p.Name), path + "." + p.Name, differences);
                }

                break;
            case JsonValueKind.Array when expected.GetArrayLength() == actual.GetArrayLength():
                for (int i = 0; i < expected.GetArrayLength(); i++)
                {
                    Compare(expected[i], actual[i], $"{path}[{i}]", differences);
                }

                break;
            case JsonValueKind.Number when Math.Abs(expected.GetDouble() - actual.GetDouble()) < 0.02:
                break;
            default:
                if (expected.ValueKind == JsonValueKind.Number || expected.ToString() != actual.ToString())
                {
                    differences.Add($"{path}: Chromium {expected}, kweb {actual}");
                }

                break;
        }
    }

    public static TheoryData<string> Cases() => [.. Directory.GetFiles(Root, "*.html").Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal)];

    [GeneratedRegex("<script type=\"application/json\" id=\"kweb-case\">(.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex Metadata();

    [Theory]
    [MemberData(nameof(Cases))]
    public void Case_matches_Chromium(string file)
    {
        string html = File.ReadAllText(Path.Combine(Root, file));
        using var meta = JsonDocument.Parse(Metadata().Match(html).Groups[1].Value);
        JsonElement viewport = meta.RootElement.GetProperty("viewport");
        var lay = new Lay(html, viewport.GetProperty("w").GetInt32(), viewport.GetProperty("h").GetInt32());
        string id = meta.RootElement.GetProperty("id").GetString()!;
        Assert.Empty(lay.Tree.Diagnostics);

        string json = FragmentDump.Write(lay.Document, lay.Tree, new DumpRequest(id, meta.RootElement, "0.1.0", id + ".png"));

        using var result = JsonDocument.Parse(json);
        Assert.Equal(1, result.RootElement.GetProperty("schema").GetInt32());
        using var chromium = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "chromium-layout.json")));
        JsonElement reference = chromium.RootElement.GetProperty(id);
        var differences = new List<string>();
        Compare(reference.GetProperty("document"), result.RootElement.GetProperty("document"), "document", differences);
        Compare(reference.GetProperty("probes"), result.RootElement.GetProperty("probes"), "probes", differences);
        Assert.True(differences.Count == 0, string.Join('\n', differences));
        if (Environment.GetEnvironmentVariable("KWEB_DUMP_DIR") is { Length: > 0 } directory)
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, id + ".json"), json);
        }
    }
}
