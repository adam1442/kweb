using System.Text.Json;
using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Kweb.Avalonia;
using Kweb.Dom;
using Kweb.Layout.Dump;

namespace Kweb.Conformance.Runner;

/// <summary>Renders one case to the result JSON and screenshot that the comparer reads.</summary>
internal static partial class CaseRenderer
{
    private const string Version = "0.1.0";

    /// <summary>Renders a case on the Avalonia UI thread.</summary>
    /// <param name="file">Case file.</param>
    /// <param name="outDirectory">Output directory.</param>
    /// <returns>The case id and the layout and paint diagnostics.</returns>
    public static (string Id, IReadOnlyList<string> Diagnostics) Render(string file, string outDirectory)
    {
        Match match = Metadata().Match(File.ReadAllText(file));
        if (!match.Success)
        {
            throw new InvalidDataException($"{file}: no kweb-case block");
        }

        using var meta = JsonDocument.Parse(match.Groups[1].Value);
        JsonElement root = meta.RootElement;
        string id = root.GetProperty("id").GetString()!;
        JsonElement viewport = root.GetProperty("viewport");
        int width = viewport.GetProperty("w").GetInt32(), height = viewport.GetProperty("h").GetInt32();
        double dpr = viewport.GetProperty("dpr").GetDouble();

        var document = KwebDocument.Load(file);
        var diagnostics = new List<string>();
        MapDefaultFonts(file, document);
        var view = new KwebView { Document = document };
        var window = new Window { Width = width, Height = height, Content = view };
        window.SetRenderScaling(dpr);
        window.Show();
        try
        {
            ApplyActions(root, document, diagnostics);
            using WriteableBitmap frame = window.CaptureRenderedFrame()
                ?? throw new InvalidOperationException($"{id}: no frame was rendered");
            frame.Save(Path.Combine(outDirectory, id + ".png"), PngBitmapEncoderOptions.Default);
            var tree = view.LayoutTree ?? throw new InvalidOperationException($"{id}: no layout");
            diagnostics.AddRange(tree.Diagnostics);
            diagnostics.AddRange(view.DisplayList!.Diagnostics);
            string json = FragmentDump.Write(document.Document, tree, new DumpRequest(id, root, Version, id + ".png"));
            File.WriteAllText(Path.Combine(outDirectory, id + ".json"), json);
        }
        finally
        {
            window.Close();
        }

        return (id, diagnostics);
    }

    // There are no system fonts on the headless reference setup, so default and generic families use the bundled ones.
    private static void MapDefaultFonts(string file, KwebDocument document)
    {
        for (var dir = new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(file))!); dir is not null; dir = dir.Parent)
        {
            string fonts = Path.Combine(dir.FullName, "fonts");
            if (!File.Exists(Path.Combine(fonts, "NotoSans-Regular.ttf")))
            {
                continue;
            }

            /// <summary>Diagnostic: the unrounded metrics kweb reads for every bundled font, for tracing 1px differences.</summary>
    /// <param name="file">A case file below the conformance directory.</param>
    /// <param name="outDirectory">Output directory.</param>
    /// <returns>True when the bundled fonts were found.</returns>
    public static bool WriteFontMetrics(string file, string outDirectory)
    {
        for (var dir = new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(file))!); dir is not null; dir = dir.Parent)
        {
            string fonts = Path.Combine(dir.FullName, "fonts");
            if (!Directory.Exists(fonts))
            {
                continue;
            }

            var shaper = new Kweb.Avalonia.Text.AvaloniaTextShaper();
            var lines = new List<string> { "font size ascent descent lineGap xHeight" };
            foreach (string font in Directory.GetFiles(fonts, "*.ttf").Order(StringComparer.Ordinal))
            {
                string name = Path.GetFileNameWithoutExtension(font);
                shaper.AddFace(name, font);
                var m = shaper.Metrics(shaper.Match(new Kweb.Layout.Text.FontDescription(name, 16), -1), 16);
                lines.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{name} 16 {m.Ascent:F3} {m.Descent:F3} {m.LineGap:F3} {m.XHeight:F3}"));
            }

            File.WriteAllLines(Path.Combine(outDirectory, "font-metrics.txt"), lines);
            return true;
        }

        return false;
    }

    // Chromium on the reference runner resolves its default serif font to Liberation Serif.
            foreach (string family in new[] { "Times New Roman", "serif" })
            {
                document.TextShaper.AddFace(family, Path.Combine(fonts, "LiberationSerif-Regular.ttf"));
                document.TextShaper.AddFace(family, Path.Combine(fonts, "LiberationSerif-Bold.ttf"), 700);
                document.TextShaper.AddFace(family, Path.Combine(fonts, "LiberationSerif-Italic.ttf"), italic: true);
                document.TextShaper.AddFace(family, Path.Combine(fonts, "LiberationSerif-BoldItalic.ttf"), 700, italic: true);
            }

            foreach (string family in new[] { "sans-serif", "system-ui" })
            {
                document.TextShaper.AddFace(family, Path.Combine(fonts, "NotoSans-Regular.ttf"));
                document.TextShaper.AddFace(family, Path.Combine(fonts, "NotoSans-Bold.ttf"), 700);
                document.TextShaper.AddFace(family, Path.Combine(fonts, "NotoSans-Italic.ttf"), italic: true);
            }

            document.TextShaper.AddFace("monospace", Path.Combine(fonts, "LiberationMono-Regular.ttf"));
            return;
        }
    }

    // Hover, focus and click are applied as element state; real input arrives with prompt 16.
    private static void ApplyActions(JsonElement root, KwebDocument document, List<string> diagnostics)
    {
        if (!root.TryGetProperty("actions", out JsonElement actions) || actions.GetArrayLength() == 0)
        {
            return;
        }

        foreach (JsonElement action in actions.EnumerateArray())
        {
            string type = action.GetProperty("type").GetString()!;
            var matches = action.TryGetProperty("selector", out JsonElement selector)
                ? document.Document.QuerySelectorAll(selector.GetString()!)
                : [];
            Element? target = matches.Count > 0 ? matches[0] : null;
            if (target is null || type is not ("hover" or "focus" or "click"))
            {
                diagnostics.Add("action-not-supported:" + type);
                continue;
            }

            if (type is "hover" or "click")
            {
                document.SetHover(target, true);
            }

            if (type is "focus" or "click")
            {
                document.SetFocus(target, true);
            }
        }

        document.Document.DocumentElement?.SetAttribute("data-kweb-state", actions.GetArrayLength().ToString(System.Globalization.CultureInfo.InvariantCulture));
        document.Invalidate();
    }

    [GeneratedRegex("<script type=\"application/json\" id=\"kweb-case\">(.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex Metadata();
}
