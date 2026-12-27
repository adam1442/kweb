namespace Kweb.Conformance.Compare;

/// <summary>Axis-aligned rectangle in CSS pixels (schema: result.schema.json, $defs/rect).</summary>
internal sealed record Rect(double X, double Y, double W, double H);

/// <summary>Four numbers describing offset/client/scroll geometry of an element.</summary>
internal sealed record Metrics(double Width, double Height, double Left, double Top);

/// <summary>One line-box fragment of a text node.</summary>
internal sealed record TextFragment(int Node, string Text, Rect Rect);

internal sealed record ElementResult(
    int Index,
    string Tag,
    bool HasBox,
    Rect Rect,
    IReadOnlyList<Rect> ClientRects,
    Metrics? Offset,
    Metrics Client,
    Metrics Scroll,
    IReadOnlyDictionary<string, string> Styles,
    IReadOnlyList<TextFragment> TextFragments);

internal sealed record ProbeResult(string Selector, IReadOnlyList<ElementResult> Elements);

internal sealed record Engine(string Name, string Version, string? Driver);

internal sealed record Viewport(int W, int H, double Dpr);

internal sealed record DocumentSize(double ScrollWidth, double ScrollHeight);

internal sealed record ScreenshotRef(string File, int Width, int Height);

internal sealed record ToleranceOverride(double? BoxPx, double? PixelFraction, int? ChannelDelta, string Reason, string? Adr);

internal sealed record ExpectedFailure(string Reason, string Issue);

internal sealed record CaseMeta(
    string Id,
    string? Title,
    string Kind,
    IReadOnlyList<string> Features,
    Viewport Viewport,
    ToleranceOverride? Tolerance,
    ExpectedFailure? ExpectedFailure);

/// <summary>One result JSON file as written by the Chromium capture or by the kweb runner.</summary>
internal sealed record ResultDocument(
    int Schema,
    string CaseId,
    Engine Engine,
    Viewport Viewport,
    CaseMeta Case,
    DocumentSize Document,
    IReadOnlyList<ProbeResult> Probes,
    ScreenshotRef Screenshot);
