using System.Globalization;
using System.Text;
using Kweb.Layout.Text;

namespace Kweb.Layout.Tests;

public sealed class LineBreakerTests
{
    private static string Data()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "tests", "testdata", "ucd", "LineBreakTest-17.0.0.txt");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException("Run tools/fetch-testdata.sh first.");
    }

    [Fact]
    public void Passes_the_Unicode_line_break_test_file()
    {
        var failures = new List<string>();
        int count = 0;
        foreach (string line in File.ReadLines(Data()))
        {
            string body = line.Split('#')[0].Trim();
            if (body.Length == 0)
            {
                continue;
            }

            count++;
            var text = new StringBuilder();
            var expected = new List<(int Index, bool Break)>();
            foreach (string token in body.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (token is "×" or "÷")
                {
                    expected.Add((text.Length, token == "÷"));
                }
                else
                {
                    int cp = int.Parse(token, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    text.Append(cp > 0xFFFF ? char.ConvertFromUtf32(cp) : ((char)cp).ToString());
                }
            }

            bool[] actual = LineBreaker.Opportunities(text.ToString());
            if (expected.Any(e => actual[e.Index] != e.Break))
            {
                failures.Add(line);
            }
        }

        Assert.True(count > 10000, $"only {count} test lines");
        Assert.True(failures.Count == 0, $"{failures.Count} of {count} fail:\n{string.Join('\n', failures.Take(25))}");
    }

    [Theory]
    [InlineData("abc def", "4")]
    [InlineData("a-b", "2")]
    [InlineData("中文", "1")]
    public void Opportunities(string text, string indexes)
    {
        bool[] result = LineBreaker.Opportunities(text);
        Assert.Equal(indexes, string.Join(',', Enumerable.Range(1, text.Length - 1).Where(i => result[i])));
    }
}
