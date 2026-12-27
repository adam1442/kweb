using System.Text.Json;
using SkiaSharp;

namespace Kweb.Conformance.Compare.Tests;

internal static class TestData
{
    public static readonly Viewport View = new(40, 30, 1);

    public static Rect R(double x, double y, double w, double h) => new(x, y, w, h);

    public static ElementResult Element(Rect rect, string? text = null, string color = "rgb(0, 0, 0)", IReadOnlyList<Rect>? clientRects = null)
    {
        var fragments = text is null ? [] : new List<TextFragment> { new(0, text, rect) };
        return new ElementResult(
            0,
            "div",
            true,
            rect,
            clientRects ?? [rect],
            new Metrics(rect.W, rect.H, rect.X, rect.Y),
            new Metrics(rect.W, rect.H, 0, 0),
            new Metrics(rect.W, rect.H, 0, 0),
            new Dictionary<string, string> { ["color"] = color },
            fragments);
    }

    public static ResultDocument Doc(
        string id,
        ElementResult element,
        string engine = "chromium",
        ToleranceOverride? tolerance = null,
        ExpectedFailure? expectedFailure = null,
        IReadOnlyList<ElementResult>? more = null)
    {
        var meta = new CaseMeta(id, null, "layout", ["css:width"], View, tolerance, expectedFailure);
        List<ElementResult> elements = [element, .. more ?? []];
        return new ResultDocument(
            1,
            id,
            new Engine(engine, "1.0", null),
            View,
            meta,
            new DocumentSize(40, 30),
            [new ProbeResult("#a", elements)],
            new ScreenshotRef(id + ".png", 40, 30));
    }

    public static PixelBuffer Image(Func<int, int, SKColor> paint, int w = 40, int h = 30)
    {
        var px = new SKColor[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                px[(y * w) + x] = paint(x, y);
            }
        }

        return new PixelBuffer(w, h, px);
    }

    public static void WriteResult(string dir, ResultDocument doc, PixelBuffer png)
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, doc.CaseId + ".json"), JsonSerializer.Serialize(doc, ResultSet.JsonOptions));
        File.WriteAllBytes(Path.Combine(dir, doc.Screenshot.File), png.EncodePng());
    }

    public static string TempDir()
    {
        string d = Path.Combine(Path.GetTempPath(), "kweb-compare-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        return d;
    }
}
