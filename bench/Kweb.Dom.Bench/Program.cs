using System.Diagnostics;
using BenchmarkDotNet.Running;
using Kweb.Dom.Bench;

// `--quick` prints a few timings without BenchmarkDotNet's process isolation.
if (args.Contains("--quick"))
{
    var bench = new MatchingBenchmarks();
    bench.Setup();
    foreach ((string name, Func<int> run) in new (string, Func<int>)[] { ("rule index + bloom", bench.IndexWithFilter), ("rule index", bench.IndexWithoutFilter) })
    {
        run();
        var times = new List<double>();
        int matches = 0;
        for (int i = 0; i < 15; i++)
        {
            long start = Stopwatch.GetTimestamp();
            matches = run();
            times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }

        times.Sort();
        Console.WriteLine($"{name}: {MatchingBenchmarks.Size} rules x {MatchingBenchmarks.Size} elements, {matches} matches, median {times[7]:F1} ms, min {times[0]:F1} ms, max {times[^1]:F1} ms");
    }
}
else
{
    BenchmarkSwitcher.FromAssembly(typeof(MatchingBenchmarks).Assembly).Run(args);
}
