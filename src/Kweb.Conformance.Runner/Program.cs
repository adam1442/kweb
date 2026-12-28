using Avalonia.Headless;

namespace Kweb.Conformance.Runner;

/// <summary>Usage: <c>--cases &lt;dir&gt; --out &lt;dir&gt; [--only id,id]</c>.</summary>
internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        string? Option(string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        if (Option("--cases") is not { } cases || Option("--out") is not { } output)
        {
            await Console.Error.WriteLineAsync("usage: --cases <dir> --out <dir> [--only <id>,<id>]").ConfigureAwait(false);
            return 2;
        }

        HashSet<string>? only = Option("--only")?.Split(',').ToHashSet(StringComparer.Ordinal);
        Directory.CreateDirectory(output);
        string[] files = [.. Directory.GetFiles(cases, "*.html", SearchOption.AllDirectories)
            .Where(f => File.ReadAllText(f).Contains("id=\"kweb-case\"", StringComparison.Ordinal))
            .Where(f => only is null || only.Any(id => File.ReadAllText(f).Contains($"\"{id}\"", StringComparison.Ordinal)))
            .Order(StringComparer.Ordinal)];

        int failures = 0;
        // Not disposed: HeadlessUnitTestSession.Dispose did not return after all frames were written (observed with
        // Avalonia 12.2.2, ADR-0027), so the process ends with Environment.Exit below.
        var session = HeadlessUnitTestSession.StartNew(typeof(RunnerApp));
        foreach (string file in files)
        {
#pragma warning disable CA1031 // One broken case must not hide the results of the others; the exit code reports it.
            try
            {
                (string id, IReadOnlyList<string> diagnostics) = await session.Dispatch(() => CaseRenderer.Render(file, output), CancellationToken.None).ConfigureAwait(false);
                await Console.Out.WriteLineAsync(diagnostics.Count == 0 ? id : $"{id}  [{string.Join(", ", diagnostics.Distinct(StringComparer.Ordinal))}]").ConfigureAwait(false);
            }
            catch (Exception e)
            {
                failures++;
                await Console.Error.WriteLineAsync($"FAILED {file}: {e}").ConfigureAwait(false);
            }
#pragma warning restore CA1031
        }

        if (files.Length > 0)
        {
            await session.Dispatch(() => CaseRenderer.WriteFontMetrics(files[0], output), CancellationToken.None).ConfigureAwait(false);
        }

        await Console.Out.WriteLineAsync($"{files.Length} case(s), {failures} failure(s)").ConfigureAwait(false);
        await Console.Out.FlushAsync().ConfigureAwait(false);
        Environment.Exit(failures == 0 && files.Length > 0 ? 0 : 1);
        return 0;
    }
}
