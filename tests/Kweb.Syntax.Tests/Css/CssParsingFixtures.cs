using System.Globalization;
using System.Text;
using System.Text.Json;
using Kweb.Syntax.Css;

namespace Kweb.Syntax.Tests.Css;

internal static class CssParsingFixtures
{
    public static string RepoRoot { get; } = FindRoot();

    public static string DataDir => Path.Combine(RepoRoot, "tests", "testdata", "css-parsing-tests");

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
        foreach (string raw in File.ReadAllLines(Path.Combine(RepoRoot, "tests", "testdata.exclusions", "css-parsing.txt")))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            int tab = line.IndexOf('\t', StringComparison.Ordinal);
            if (tab <= 0 || tab == line.Length - 1)
            {
                throw new InvalidOperationException("Exclusion without reason: " + line);
            }

            map[line[..tab]] = line[(tab + 1)..].Trim();
        }

        return map;
    }

    public static JsonElement Load(string file)
    {
        string path = Path.Combine(DataDir, file);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("css-parsing-tests data missing; run tools/fetch-testdata.sh", path);
        }

        return JsonElement.Parse(File.ReadAllText(path, Encoding.UTF8));
    }

    /// <summary>All (index, input, expected) pairs of a file.</summary>
    public static IEnumerable<(int Index, JsonElement Input, JsonElement Expected)> Pairs(string file)
    {
        JsonElement root = Load(file);
        int n = root.GetArrayLength();
        for (int i = 0; i + 1 < n; i += 2)
        {
            yield return (i / 2, root[i], root[i + 1]);
        }
    }

    public static TheoryData<string, int> Cases(params string[] files)
    {
        var data = new TheoryData<string, int>();
        foreach (string f in files)
        {
            foreach (var (index, _, _) in Pairs(f))
            {
                data.Add(f, index);
            }
        }

        return data;
    }

    public static string Canon(JsonElement e)
    {
        var sb = new StringBuilder();
        WriteCanon(e, sb);
        return sb.ToString();
    }

    private static void WriteCanon(JsonElement e, StringBuilder sb)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.Array:
                sb.Append('[');
                bool first = true;
                foreach (JsonElement c in e.EnumerateArray())
                {
                    if (!first)
                    {
                        sb.Append(',');
                    }

                    first = false;
                    WriteCanon(c, sb);
                }

                sb.Append(']');
                break;
            case JsonValueKind.String:
                sb.Append(JsonSerializer.Serialize(e.GetString()));
                break;
            case JsonValueKind.Number:
                sb.Append(e.GetDouble().ToString("R", CultureInfo.InvariantCulture));
                break;
            case JsonValueKind.True:
                sb.Append("true");
                break;
            case JsonValueKind.False:
                sb.Append("false");
                break;
            default:
                sb.Append("null");
                break;
        }
    }

    // ---- actual -> canonical

    public static string Dump(CssComponentValue v, string text)
    {
        var sb = new StringBuilder();
        WriteValue(v, text, sb);
        return sb.ToString();
    }

    public static string DumpList(IEnumerable<CssComponentValue> values, string text)
    {
        var sb = new StringBuilder();
        WriteList(values, text, sb);
        return sb.ToString();
    }

    public static string DumpItem(CssRawItem item, string text)
    {
        var sb = new StringBuilder();
        WriteItem(item, text, sb);
        return sb.ToString();
    }

    public static string DumpItems(IEnumerable<CssRawItem> items, string text)
    {
        var sb = new StringBuilder("[");
        bool first = true;
        foreach (CssRawItem i in items)
        {
            if (!first)
            {
                sb.Append(',');
            }

            first = false;
            WriteItem(i, text, sb);
        }

        return sb.Append(']').ToString();
    }

    public static string Str(string s) => JsonSerializer.Serialize(s);

    public static string Num(double d) => d.ToString("R", CultureInfo.InvariantCulture);

    private static void WriteList(IEnumerable<CssComponentValue> values, string text, StringBuilder sb)
    {
        sb.Append('[');
        bool first = true;
        foreach (CssComponentValue v in values)
        {
            if (!first)
            {
                sb.Append(',');
            }

            first = false;
            WriteValue(v, text, sb);
        }

        sb.Append(']');
    }

    private static void WriteItem(CssRawItem item, string text, StringBuilder sb)
    {
        switch (item)
        {
            case CssRawDeclaration d:
                sb.Append("[\"declaration\",").Append(Str(d.Name)).Append(',');
                WriteList(d.Value, text, sb);
                sb.Append(',').Append(d.Important ? "true" : "false").Append(']');
                break;
            case CssRawQualifiedRule q:
                sb.Append("[\"qualified rule\",");
                WriteList(q.Prelude, text, sb);
                sb.Append(',');
                WriteList(q.Block.Value, text, sb);
                sb.Append(']');
                break;
            case CssRawAtRule a:
                sb.Append("[\"at-rule\",").Append(Str(a.Name)).Append(',');
                WriteList(a.Prelude, text, sb);
                sb.Append(',');
                if (a.Block is null)
                {
                    sb.Append("null");
                }
                else
                {
                    WriteList(a.Block.Value, text, sb);
                }

                sb.Append(']');
                break;
            default:
                sb.Append("[\"error\",\"invalid\"]");
                break;
        }
    }

    private static void WriteValue(CssComponentValue v, string text, StringBuilder sb)
    {
        switch (v)
        {
            case CssSimpleBlock b:
                sb.Append('[').Append(Str(b.Opener switch { CssTokenKind.LeftBrace => "{}", CssTokenKind.LeftBracket => "[]", _ => "()" }));
                foreach (CssComponentValue c in b.Value)
                {
                    sb.Append(',');
                    WriteValue(c, text, sb);
                }

                sb.Append(']');
                break;
            case CssFunction f:
                sb.Append("[\"function\",").Append(Str(f.Name));
                foreach (CssComponentValue c in f.Value)
                {
                    sb.Append(',');
                    WriteValue(c, text, sb);
                }

                sb.Append(']');
                break;
            case CssToken t:
                WriteToken(t, text, sb);
                if (t.IsUnterminated)
                {
                    // The corpus records the end-of-input parse error as an extra entry after the token.
                    sb.Append(t.Kind == CssTokenKind.Url ? ",[\"error\",\"eof-in-url\"]" : ",[\"error\",\"eof-in-string\"]");
                }

                break;
            default:
                throw new InvalidOperationException();
        }
    }

    private static void WriteToken(CssToken t, string text, StringBuilder sb)
    {
        string type = t.IsInteger ? "\"integer\"" : "\"number\"";
        switch (t.Kind)
        {
            case CssTokenKind.Ident:
                sb.Append("[\"ident\",").Append(Str(t.Value)).Append(']');
                break;
            case CssTokenKind.AtKeyword:
                sb.Append("[\"at-keyword\",").Append(Str(t.Value)).Append(']');
                break;
            case CssTokenKind.Hash:
                sb.Append("[\"hash\",").Append(Str(t.Value)).Append(',').Append(t.IsIdHash ? "\"id\"" : "\"unrestricted\"").Append(']');
                break;
            case CssTokenKind.QuotedString:
                sb.Append("[\"string\",").Append(Str(t.Value)).Append(']');
                break;
            case CssTokenKind.BadString:
                sb.Append("[\"error\",\"bad-string\"]");
                break;
            case CssTokenKind.Url:
                sb.Append("[\"url\",").Append(Str(t.Value)).Append(']');
                break;
            case CssTokenKind.BadUrl:
                sb.Append("[\"error\",\"bad-url\"]");
                break;
            case CssTokenKind.Number:
                sb.Append("[\"number\",").Append(Str(t.Representation(text))).Append(',').Append(Num(t.Number)).Append(',').Append(type).Append(']');
                break;
            case CssTokenKind.Percentage:
                sb.Append("[\"percentage\",").Append(Str(t.Representation(text))).Append(',').Append(Num(t.Number)).Append(',').Append(type).Append(']');
                break;
            case CssTokenKind.Dimension:
                sb.Append("[\"dimension\",").Append(Str(t.Representation(text))).Append(',').Append(Num(t.Number)).Append(',').Append(type).Append(',').Append(Str(t.Value)).Append(']');
                break;
            case CssTokenKind.UnicodeRange:
                sb.Append("[\"unicode-range\",").Append(t.RangeStart).Append(',').Append(t.RangeEnd).Append(']');
                break;
            case CssTokenKind.Delim:
                sb.Append(Str(t.Value));
                break;
            case CssTokenKind.RightBrace:
            case CssTokenKind.RightBracket:
            case CssTokenKind.RightParen:
                sb.Append("[\"error\",").Append(Str(t.Kind == CssTokenKind.RightBrace ? "}" : t.Kind == CssTokenKind.RightBracket ? "]" : ")")).Append(']');
                break;
            default:
                sb.Append(Str(t.Kind switch
                {
                    CssTokenKind.Whitespace => " ",
                    CssTokenKind.Cdo => "<!--",
                    CssTokenKind.Cdc => "-->",
                    CssTokenKind.Colon => ":",
                    CssTokenKind.Semicolon => ";",
                    CssTokenKind.Comma => ",",
                    CssTokenKind.IncludeMatch => "~=",
                    CssTokenKind.DashMatch => "|=",
                    CssTokenKind.PrefixMatch => "^=",
                    CssTokenKind.SuffixMatch => "$=",
                    CssTokenKind.SubstringMatch => "*=",
                    CssTokenKind.Column => "||",
                    _ => t.Kind.ToString(),
                }));
                break;
        }
    }
}
