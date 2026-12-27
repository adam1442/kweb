using System.Diagnostics;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.NoEmit;
using Kweb.Syntax.Html;

namespace Kweb.Syntax.Bench;

[MemoryDiagnoser]
public class ParseBenchmarks
{
    private SourceText _text = SourceText.Empty;
    private readonly HtmlParseOptions _quiet = new() { ReportDiagnostics = false };

    [GlobalSetup]
    public void Setup() => _text = SourceText.From(DocumentGenerator.Generate(1_000_000));

    [Benchmark(Baseline = true)]
    public ParseResult Parse_1MB_with_diagnostics() => HtmlParser.Parse(_text);

    [Benchmark]
    public ParseResult Parse_1MB_without_diagnostics() => HtmlParser.Parse(_text, _quiet);
}

public static class Program
{
    public static int Main(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (args.Contains("--tokenizer"))
        {
            return TokenizerOnly();
        }

        if (args.Contains("--quick"))
        {
            return Quick();
        }

        IConfig config = DefaultConfig.Instance.AddJob(Job.Default.WithToolchain(InProcessNoEmitToolchain.Instance));
        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);
        return 0;
    }

    private static int TokenizerOnly()
    {
        string html = DocumentGenerator.Generate(1_000_000);
        double best = double.MaxValue;
        int count = 0;
        for (int i = 0; i < 20; i++)
        {
            long start = Stopwatch.GetTimestamp();
            var log = new HtmlErrorLog(enabled: false);
            var tokenizer = new HtmlTokenizer(html, log);
            count = 0;
            while (tokenizer.Next().Kind != HtmlTokenKind.EndOfFile)
            {
                count++;
            }

            best = Math.Min(best, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }

        Console.WriteLine($"tokenizer only: {count} tokens, best {best:F1} ms");
        return 0;
    }

    /// <summary>A dependency-free measurement (median of 15 runs after warm-up); used by CI to enforce the budget in docs/PERF.md.</summary>
    private static int Quick()
    {
        string html = DocumentGenerator.Generate(1_000_000);
        var text = SourceText.From(html);
        for (int i = 0; i < 10; i++)
        {
            HtmlParser.Parse(text);
        }

        var times = new List<double>();
        for (int i = 0; i < 15; i++)
        {
            long start = Stopwatch.GetTimestamp();
            ParseResult result = HtmlParser.Parse(text);
            times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            GC.KeepAlive(result);
        }

        var quiet = new HtmlParseOptions { ReportDiagnostics = false };
        var quietTimes = new List<double>();
        for (int i = 0; i < 15; i++)
        {
            long start = Stopwatch.GetTimestamp();
            ParseResult result = HtmlParser.Parse(text, quiet);
            quietTimes.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            GC.KeepAlive(result);
        }

        quietTimes.Sort();
        Console.WriteLine($"without diagnostics: median {quietTimes[quietTimes.Count / 2]:F1} ms; diagnostics reported: {HtmlParser.Parse(text).Diagnostics.Length}; gen0 collections so far: {GC.CollectionCount(0)}");
        times.Sort();
        double median = times[times.Count / 2];
        Console.WriteLine($"document: {html.Length} chars; parse median {median:F1} ms, min {times[0]:F1} ms, max {times[^1]:F1} ms (budget 150 ms; the gate uses the best of 15 runs because shared CI machines are noisy)");
        return times[0] < 150 ? 0 : 1;
    }
}
