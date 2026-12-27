using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Kweb.Syntax.Html;

namespace Kweb.Syntax.Tests.Html;

internal sealed record TreeCase(string File, int Index, string Data, string? FragmentContext, bool ScriptOn, string Expected)
{
    public string Id => $"{File}#{Index}";
}

internal static class Html5libFixtures
{
    public static string RepoRoot { get; } = FindRoot();

    public static string TestData => Path.Combine(RepoRoot, "tests", "testdata");

    public static string TokenizerDir => Path.Combine(TestData, "html5lib-tokenizer", "tokenizer");

    public static string TreeDir => Path.Combine(TestData, "html5lib-tree", "tree-construction");

    public static Dictionary<string, string> Exclusions { get; } = LoadExclusions();

    private static string FindRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "kweb.slnx")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("kweb.slnx not found above " + AppContext.BaseDirectory);
    }

    private static Dictionary<string, string> LoadExclusions()
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        string path = Path.Combine(FindRoot(), "tests", "testdata.exclusions", "html5lib.txt");
        foreach (string raw in File.ReadAllLines(path))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            int tab = line.IndexOf('\t', StringComparison.Ordinal);
            if (tab <= 0 || tab == line.Length - 1)
            {
                throw new InvalidDataException("Exclusion entries need '<id><TAB><reason>': " + line);
            }

            map.Add(line[..tab], line[(tab + 1)..].Trim());
        }

        return map;
    }

    public static IEnumerable<string> TreeFiles()
    {
        RequireData(TreeDir);
        return Directory.GetFiles(TreeDir, "*.dat").Select(Path.GetFileName).OrderBy(static f => f, StringComparer.Ordinal)!;
    }

    public static IEnumerable<string> TokenizerFiles()
    {
        RequireData(TokenizerDir);
        return Directory.GetFiles(TokenizerDir, "*.test").Select(Path.GetFileName).OrderBy(static f => f, StringComparer.Ordinal)!;
    }

    private static void RequireData(string dir)
    {
        if (!Directory.Exists(dir))
        {
            throw new DirectoryNotFoundException($"html5lib test data missing at {dir}. Run tools/fetch-testdata.sh first.");
        }
    }

    public static List<TreeCase> ParseDat(string file)
    {
        string[] lines = File.ReadAllText(Path.Combine(TreeDir, file)).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var cases = new List<TreeCase>();
        var data = new List<string>();
        var doc = new List<string>();
        string? fragment = null;
        bool scriptOn = false;
        string section = string.Empty;
        int index = 0;

        void Flush()
        {
            if (section.Length == 0)
            {
                return;
            }

            while (doc.Count > 0 && doc[^1].Length == 0)
            {
                doc.RemoveAt(doc.Count - 1);
            }

            cases.Add(new TreeCase(file, index++, string.Join('\n', data), fragment, scriptOn, string.Join('\n', doc)));
            data.Clear();
            doc.Clear();
            fragment = null;
            scriptOn = false;
        }

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (line == "#data" && (section.Length == 0 || section == "document"))
            {
                Flush();
                section = "data";
                continue;
            }

            if (section == "document" || (line.Length == 0 || line[0] != '#'))
            {
                switch (section)
                {
                    case "data": data.Add(line); break;
                    case "document": doc.Add(line); break;
                    case "fragment": fragment = line; section = "after-fragment"; break;
                    default: break;
                }

                continue;
            }

            section = line switch
            {
                "#errors" or "#new-errors" => "errors",
                "#document-fragment" => "fragment",
                "#document" => "document",
                "#script-on" => SetScript(true),
                "#script-off" => SetScript(false),
                _ => section,
            };
        }

        Flush();
        return cases;

        string SetScript(bool on)
        {
            scriptOn = on;
            return "flags";
        }
    }

    public static ParseResult ParseTree(TreeCase c, HtmlParseOptions? options = null)
    {
        var text = SourceText.From(c.Data);
        if (c.FragmentContext is null)
        {
            return HtmlParser.Parse(text, options);
        }

        string[] parts = c.FragmentContext.Split(' ');
        HtmlNamespace ns = parts.Length == 2 ? (parts[0] == "svg" ? HtmlNamespace.Svg : HtmlNamespace.MathMl) : HtmlNamespace.Html;
        return HtmlParser.ParseFragment(text, new FragmentContext(parts[^1], ns), options);
    }

    // ---- tokenizer ----

    public static string Unescape(string s) =>
        Regex.Replace(s, @"\\u([0-9A-Fa-f]{4})", static m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString(), RegexOptions.None, TimeSpan.FromSeconds(5));

    public static TokenizerState StateFor(string name) => name switch
    {
        "Data state" => TokenizerState.Data,
        "PLAINTEXT state" => TokenizerState.Plaintext,
        "RCDATA state" => TokenizerState.Rcdata,
        "RAWTEXT state" => TokenizerState.Rawtext,
        "Script data state" => TokenizerState.ScriptData,
        "CDATA section state" => TokenizerState.CdataSection,
        _ => throw new InvalidDataException("Unknown initial state " + name),
    };

    public static (List<string> Tokens, List<string> Errors) Tokenize(string input, TokenizerState state, string? lastStartTag)
    {
        var log = new HtmlErrorLog(enabled: true);
        var tokenizer = new HtmlTokenizer(input, log) { LastStartTagName = lastStartTag, State = state };
        var tokens = new List<string>();
        var characters = new StringBuilder();

        void FlushCharacters()
        {
            if (characters.Length > 0)
            {
                tokens.Add("Character|" + characters);
                characters.Clear();
            }
        }

        while (true)
        {
            HtmlToken t = tokenizer.Next();
            if (t.Kind == HtmlTokenKind.Character)
            {
                characters.Append(t.Data);
                continue;
            }

            FlushCharacters();
            switch (t.Kind)
            {
                case HtmlTokenKind.EndOfFile:
                    return (tokens, log.Items.Select(static e => HtmlParseErrors.Code(e.Error)).OrderBy(static c => c, StringComparer.Ordinal).ToList());
                case HtmlTokenKind.Doctype:
                    tokens.Add($"DOCTYPE|{(t.HasName ? t.Name : "<null>")}|{t.PublicId ?? "<null>"}|{t.SystemId ?? "<null>"}|{!t.ForceQuirks}");
                    break;
                case HtmlTokenKind.StartTag:
                    tokens.Add($"StartTag|{t.Name}|{AttributeText(t)}|{t.SelfClosing}");
                    break;
                case HtmlTokenKind.EndTag:
                    tokens.Add($"EndTag|{t.Name}");
                    break;
                case HtmlTokenKind.Comment:
                    tokens.Add("Comment|" + t.Data);
                    break;
                case HtmlTokenKind.ProcessingInstruction:
                    tokens.Add($"ProcessingInstruction|{t.Name}|{t.Data}");
                    break;
                default:
                    break;
            }
        }
    }

    private static string AttributeText(HtmlToken t) =>
        string.Join(',', (t.Attributes ?? []).Select(static a => a.Name + "=" + a.Value).OrderBy(static s => s, StringComparer.Ordinal));

    public static List<string> ExpectedTokens(JsonElement output, bool doubleEscaped)
    {
        string U(string s) => doubleEscaped ? Unescape(s) : s;
        string Nullable(JsonElement e) => e.ValueKind == JsonValueKind.Null ? "<null>" : U(e.GetString()!);
        var result = new List<string>();
        var characters = new StringBuilder();
        foreach (JsonElement token in output.EnumerateArray())
        {
            string kind = token[0].GetString()!;
            if (kind == "Character")
            {
                characters.Append(U(token[1].GetString()!));
                continue;
            }

            if (characters.Length > 0)
            {
                result.Add("Character|" + characters);
                characters.Clear();
            }

            switch (kind)
            {
                case "DOCTYPE":
                    result.Add($"DOCTYPE|{Nullable(token[1])}|{Nullable(token[2])}|{Nullable(token[3])}|{(token[4].GetBoolean() ? "True" : "False")}");
                    break;
                case "StartTag":
                {
                    string attrs = string.Join(',', token[2].EnumerateObject().Select(p => U(p.Name) + "=" + U(p.Value.GetString()!)).OrderBy(static s => s, StringComparer.Ordinal));
                    bool selfClosing = token.GetArrayLength() > 3 && token[3].GetBoolean();
                    result.Add($"StartTag|{U(token[1].GetString()!)}|{attrs}|{(selfClosing ? "True" : "False")}");
                    break;
                }

                case "EndTag":
                    result.Add("EndTag|" + U(token[1].GetString()!));
                    break;
                case "Comment":
                    result.Add("Comment|" + U(token[1].GetString()!));
                    break;
                case "ProcessingInstruction":
                    result.Add($"ProcessingInstruction|{U(token[1].GetString()!)}|{U(token[2].GetString()!)}");
                    break;
                default:
                    throw new InvalidDataException("Unknown expected token " + kind);
            }
        }

        if (characters.Length > 0)
        {
            result.Add("Character|" + characters);
        }

        return result;
    }
}
