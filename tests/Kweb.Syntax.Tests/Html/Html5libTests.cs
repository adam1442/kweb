using System.Globalization;
using System.Text;
using System.Text.Json;

using Kweb.Syntax.Html;

namespace Kweb.Syntax.Tests.Html;

/// <summary>Data-driven html5lib conformance: tokenizer (.test, current corpus) and tree construction (.dat, last upstream commit that has them).</summary>
public class Html5libTests
{
    public static TheoryData<string> TokenizerFileData() => [.. Html5libFixtures.TokenizerFiles()];

    public static TheoryData<string> TreeFileData() => [.. Html5libFixtures.TreeFiles()];

    [Theory]
    [MemberData(nameof(TokenizerFileData))]
    public void Tokenizer_file_matches_html5lib(string file)
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Html5libFixtures.TokenizerDir, file)));
        var failures = new StringBuilder();
        int run = 0;
        int excluded = 0;
        int failed = 0;
        if (!doc.RootElement.TryGetProperty("tests", out JsonElement tests))
        {
            // xmlViolation.test uses a different root key ("xmlViolationTests"): kweb does not implement XML coercion (ADR-0020).
            Assert.True(Html5libFixtures.Exclusions.ContainsKey($"tokenizer:{file}#*"), $"{file} has no 'tests' key and is not excluded");
            return;
        }

        int index = 0;
        foreach (JsonElement test in tests.EnumerateArray())
        {
            string id = $"tokenizer:{file}#{index++}";
            bool expectFailure = Html5libFixtures.Exclusions.ContainsKey(id);
            bool doubleEscaped = test.TryGetProperty("doubleEscaped", out JsonElement de) && de.GetBoolean();
            string input = test.GetProperty("input").GetString()!;
            if (doubleEscaped)
            {
                input = Html5libFixtures.Unescape(input);
            }

            string? lastStart = test.TryGetProperty("lastStartTag", out JsonElement ls) ? ls.GetString() : null;
            string[] states = test.TryGetProperty("initialStates", out JsonElement st) ? [.. st.EnumerateArray().Select(static e => e.GetString()!)] : ["Data state"];
            List<string> expectedTokens = Html5libFixtures.ExpectedTokens(test.GetProperty("output"), doubleEscaped);
            List<string>? expectedErrors = test.TryGetProperty("errors", out JsonElement errs)
                ? [.. errs.EnumerateArray().Select(static e => e.GetProperty("code").GetString()!).OrderBy(static c => c, StringComparer.Ordinal)]
                : null;
            foreach (string state in states)
            {
                run++;
                (List<string> tokens, List<string> errors) = Html5libFixtures.Tokenize(input, Html5libFixtures.StateFor(state), lastStart);
                bool ok = tokens.SequenceEqual(expectedTokens, StringComparer.Ordinal) && (expectedErrors is null || errors.SequenceEqual(expectedErrors, StringComparer.Ordinal));
                if (expectFailure)
                {
                    excluded++;
                    if (ok)
                    {
                        failures.AppendLine(CultureInfo.InvariantCulture, $"STALE EXCLUSION {id} [{state}] now passes; remove it from html5lib.txt");
                    }

                    continue;
                }

                if (!ok)
                {
                    failed++;
                    failures.AppendLine(CultureInfo.InvariantCulture, $"{id} [{state}] {test.GetProperty("description").GetString()}\n  input:    {Show(input)}\n  expected: {string.Join(" ", expectedTokens)} errors={Join(expectedErrors)}\n  actual:   {string.Join(" ", tokens)} errors={Join(errors)}");
                }
            }
        }

        TestContext.Current.SendDiagnosticMessage($"tokenizer {file}: {run} runs, {excluded} excluded, {failed} failed");
        Assert.True(failed == 0 && !failures.ToString().Contains("STALE", StringComparison.Ordinal), failures.ToString());
    }

    [Theory]
    [MemberData(nameof(TreeFileData))]
    public void Tree_construction_file_matches_html5lib(string file)
    {
        var failures = new StringBuilder();
        int run = 0;
        int excluded = 0;
        int failed = 0;
        foreach (TreeCase c in Html5libFixtures.ParseDat(file))
        {
            string id = $"tree:{c.Id}";
            bool expectFailure = Html5libFixtures.Exclusions.ContainsKey(id);
            if (c.ScriptOn)
            {
                // Scripting is always off in kweb (ADR-0020): '#script-on' cases are excluded by construction and listed in html5lib.txt.
                Assert.True(expectFailure, $"{id} is script-on and must be listed in html5lib.txt");
                excluded++;
                continue;
            }

            run++;
            string actual = HtmlTreeDump.Dump(Html5libFixtures.ParseTree(c).Root);
            bool ok = actual == c.Expected;
            if (expectFailure)
            {
                excluded++;
                if (ok)
                {
                    failures.AppendLine(CultureInfo.InvariantCulture, $"STALE EXCLUSION {id} now passes; remove it from html5lib.txt");
                }

                continue;
            }

            if (!ok)
            {
                failed++;
                failures.AppendLine(CultureInfo.InvariantCulture, $"{id} fragment={c.FragmentContext ?? "-"}\n  input: {Show(c.Data)}\n  expected:\n{c.Expected}\n  actual:\n{actual}");
            }
        }

        TestContext.Current.SendDiagnosticMessage($"tree {file}: {run} run, {excluded} excluded, {failed} failed");
        Assert.True(failures.Length == 0, failures.ToString());
    }

    private static string Show(string s) => s.Replace("\n", "\\n", StringComparison.Ordinal).Replace("\0", "\\0", StringComparison.Ordinal);

    private static string Join(List<string>? list) => list is null ? "(not checked)" : "[" + string.Join(",", list) + "]";
}
