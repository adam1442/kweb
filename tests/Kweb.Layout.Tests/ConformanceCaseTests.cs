using System.Text.Json;
using System.Text.RegularExpressions;
using Kweb.Layout.Dump;

namespace Kweb.Layout.Tests;

/// <summary>
/// Lays out every block layout conformance case and dumps it. The comparison with Chromium happens in the conformance
/// workflow; set KWEB_DUMP_DIR to keep the dumps (validated there against result.schema.json).
/// </summary>
public sealed partial class ConformanceCaseTests
{
    private static string Root => Path.Combine(AppContext.BaseDirectory, "cases");

    public static TheoryData<string> Cases() => [.. Directory.GetFiles(Root, "*.html").Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal)];

    [GeneratedRegex("<script type=\"application/json\" id=\"kweb-case\">(.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex Metadata();

    [Theory]
    [MemberData(nameof(Cases))]
    public void Case_lays_out_and_dumps_every_probe(string file)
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
        Assert.All(result.RootElement.GetProperty("probes").EnumerateArray(), p => Assert.NotEqual(0, p.GetProperty("elements").GetArrayLength()));
        if (Environment.GetEnvironmentVariable("KWEB_DUMP_DIR") is { Length: > 0 } directory)
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, id + ".json"), json);
        }
    }
}
