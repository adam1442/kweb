using System.Globalization;
using System.Text;
using System.Text.Json;
using Kweb.Dom;
using Kweb.Style;

namespace Kweb.Layout.Dump;

/// <summary>What to dump, mirroring a conformance case.</summary>
/// <param name="CaseId">Case id.</param>
/// <param name="Case">The case metadata object; its <c>probes</c>, <c>styles</c> and <c>viewport</c> are used.</param>
/// <param name="EngineVersion">Version recorded in the result.</param>
/// <param name="ScreenshotFile">File name of the screenshot the caller renders (painting is not part of layout).</param>
public sealed record DumpRequest(string CaseId, JsonElement Case, string EngineVersion, string ScreenshotFile);

/// <summary>Serializes a layout tree to the conformance result format (<c>result.schema.json</c>), CSSOM View semantics.</summary>
public static class FragmentDump
{
    /// <summary>Writes one result document.</summary>
    /// <param name="document">The laid out document.</param>
    /// <param name="tree">Its layout.</param>
    /// <param name="request">Case data.</param>
    /// <returns>JSON text.</returns>
    public static string Write(Document document, LayoutTree tree, DumpRequest request)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(request);
        var geometry = new ElementGeometry(tree);
        string[] styleNames = [.. request.Case.GetProperty("styles").EnumerateArray().Select(e => e.GetString()!)];
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            json.WriteStartObject();
            json.WriteNumber("schema", 1);
            json.WriteString("caseId", request.CaseId);
            json.WriteStartObject("engine");
            json.WriteString("name", "kweb");
            json.WriteString("version", request.EngineVersion);
            json.WriteEndObject();
            json.WritePropertyName("viewport");
            request.Case.GetProperty("viewport").WriteTo(json);
            json.WritePropertyName("case");
            request.Case.WriteTo(json);
            json.WriteStartObject("document");
            json.WriteNumber("scrollWidth", tree.DocumentSize.Width.Round());
            json.WriteNumber("scrollHeight", tree.DocumentSize.Height.Round());
            json.WriteEndObject();
            json.WriteStartArray("probes");
            foreach (JsonElement probe in request.Case.GetProperty("probes").EnumerateArray())
            {
                json.WriteStartObject();
                json.WriteString("selector", probe.GetString());
                json.WriteStartArray("elements");
                int index = 0;
                foreach (Element element in document.QuerySelectorAll(probe.GetString()!))
                {
                    WriteElement(json, geometry, tree, element, index++, styleNames);
                }

                json.WriteEndArray();
                json.WriteEndObject();
            }

            json.WriteEndArray();
            JsonElement viewport = request.Case.GetProperty("viewport");
            double dpr = viewport.GetProperty("dpr").GetDouble();
            json.WriteStartObject("screenshot");
            json.WriteString("file", request.ScreenshotFile);
            json.WriteNumber("width", (int)Math.Round(viewport.GetProperty("w").GetInt32() * dpr));
            json.WriteNumber("height", (int)Math.Round(viewport.GetProperty("h").GetInt32() * dpr));
            json.WriteEndObject();
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static void WriteElement(Utf8JsonWriter json, ElementGeometry geometry, LayoutTree tree, Element element, int index, string[] styleNames)
    {
        json.WriteStartObject();
        json.WriteNumber("index", index);
        json.WriteString("tag", element.LocalName);
        IReadOnlyList<LayoutRect> rects = geometry.ClientRects(element);
        json.WriteBoolean("hasBox", rects.Count > 0);
        json.WritePropertyName("rect");
        WriteRect(json, geometry.BoundingRect(element));
        json.WriteStartArray("clientRects");
        foreach (LayoutRect r in rects)
        {
            WriteRect(json, r);
        }

        json.WriteEndArray();
        if (element.Namespace == Kweb.Syntax.Html.HtmlNamespace.Html)
        {
            WriteBox(json, "offset", geometry.Offset(element));
        }
        else
        {
            json.WriteNull("offset");
        }

        WriteBox(json, "client", geometry.Client(element));
        LayoutSize scroll = geometry.ScrollSizeRaw(element);
        WriteBox(json, "scroll", new BoxMetrics(scroll.Width.Round(), scroll.Height.Round(), 0, 0));
        json.WriteStartObject("styles");
        foreach (string name in styleNames)
        {
            json.WriteString(name, ResolvedValue(geometry, tree, element, name));
        }

        json.WriteEndObject();
        json.WriteStartArray("textFragments");
        json.WriteEndArray();
        json.WriteEndObject();
    }

    private static void WriteBox(Utf8JsonWriter json, string name, BoxMetrics m)
    {
        json.WriteStartObject(name);
        json.WriteNumber("width", m.Width);
        json.WriteNumber("height", m.Height);
        json.WriteNumber("left", m.Left);
        json.WriteNumber("top", m.Top);
        json.WriteEndObject();
    }

    private static void WriteRect(Utf8JsonWriter json, LayoutRect r)
    {
        json.WriteStartObject();
        json.WriteNumber("x", Math.Round(r.X.ToDouble(), 4));
        json.WriteNumber("y", Math.Round(r.Y.ToDouble(), 4));
        json.WriteNumber("w", Math.Round(r.Width.ToDouble(), 4));
        json.WriteNumber("h", Math.Round(r.Height.ToDouble(), 4));
        json.WriteEndObject();
    }

    /// <summary>CSSOM resolved values: used lengths for sizes, margins and paddings of elements with a box.</summary>
    private static string ResolvedValue(ElementGeometry geometry, LayoutTree tree, Element element, string name)
    {
        if (geometry.Fragment(element) is { } f && f.Kind != BoxKind.Inline)
        {
            bool borderBox = tree.Styles.GetComputedStyle(element)?.GetPropertyValue("box-sizing") == "border-box";
            LayoutUnit? used = name switch
            {
                "width" => borderBox ? f.Rect.Width : f.Rect.Width - f.Border.Horizontal - f.Padding.Horizontal - f.VerticalScrollbarWidth,
                "height" => borderBox ? f.Rect.Height : f.Rect.Height - f.Border.Vertical - f.Padding.Vertical - f.HorizontalScrollbarHeight,
                "margin-top" => f.Margin.Top,
                "margin-right" => f.Margin.Right,
                "margin-bottom" => f.Margin.Bottom,
                "margin-left" => f.Margin.Left,
                "padding-top" => f.Padding.Top,
                "padding-right" => f.Padding.Right,
                "padding-bottom" => f.Padding.Bottom,
                "padding-left" => f.Padding.Left,
                _ => null,
            };
            if (used is { } u)
            {
                return u.ToDouble().ToString("G6", CultureInfo.InvariantCulture) + "px";
            }
        }

        return tree.Styles.GetResolvedValue(element, name);
    }
}
