using System.Text.Json;

namespace Kweb.Conformance.Compare;

/// <summary>All results of one engine run (a directory of &lt;id&gt;.json and &lt;id&gt;.png files).</summary>
internal sealed class ResultSet
{
    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        NewLine = "\n",
    };

    private ResultSet(string directory, SortedDictionary<string, ResultDocument> documents)
    {
        Directory = directory;
        Documents = documents;
    }

    public string Directory { get; }

    public SortedDictionary<string, ResultDocument> Documents { get; }

    public static ResultSet Load(string directory)
    {
        if (!System.IO.Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"result directory '{directory}' does not exist");
        }

        var docs = new SortedDictionary<string, ResultDocument>(StringComparer.Ordinal);
        foreach (string file in System.IO.Directory.EnumerateFiles(directory, "*.json").Order(StringComparer.Ordinal))
        {
            if (Path.GetFileName(file) == "report.json")
            {
                continue;
            }

            ResultDocument doc;
            try
            {
                doc = JsonSerializer.Deserialize<ResultDocument>(File.ReadAllText(file), JsonOptions)
                    ?? throw new InvalidDataException("empty document");
            }
            catch (Exception e) when (e is JsonException or InvalidDataException)
            {
                throw new InvalidDataException($"cannot read result '{file}': {e.Message}", e);
            }

            docs[doc.CaseId] = doc;
        }

        if (docs.Count == 0)
        {
            throw new InvalidDataException($"no result files in '{directory}'");
        }

        return new ResultSet(directory, docs);
    }

    public string ScreenshotPath(ResultDocument doc) => Path.Combine(Directory, doc.Screenshot.File);

    public Engine EngineOf() => Documents.Values.First().Engine;
}
