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
            json.WriteString(name, geometry.ResolvedValue(element, name));
        }

        json.WriteEndObject();
        json.WriteStartArray("textFragments");
        WriteText(json, geometry, element);
        json.WriteEndArray();
        json.WriteEndObject();
    }

    // Mirrors the capture script: per DOM text node, one entry per line; white space does not widen the rectangle.
    private static void WriteText(Utf8JsonWriter json, ElementGeometry geometry, Element element)
    {
        int index = 0;
        var pending = new Stack<Node>();
        pending.Push(element);
        while (pending.Count > 0)
        {
            Node node = pending.Pop();
            for (Node? child = node.LastChild; child is not null; child = child.PreviousSibling)
            {
                pending.Push(child);
            }

            if (node is not Kweb.Dom.Text text)
            {
                continue;
            }

            var lines = new List<(double Top, double Height, int[] Source, double[] Edges)>();
            foreach ((Fragment fragment, LayoutUnit x, LayoutUnit y) in geometry.TextFragments(text))
            {
                double top = y.ToDouble(), height = fragment.Rect.Height.ToDouble();
                if (lines.Count == 0 || Math.Abs(top - lines[^1].Top) > height / 2)
                {
                    lines.Add((top, height, [int.MaxValue, -1], [double.MaxValue, double.MinValue, top, top + height]));
                }

                (_, _, int[] source, double[] edges) = lines[^1];
                List<Text.PlacedCharacter> characters = [.. fragment.Content!.Characters.Where(c => c.SourceOffset >= 0)];

                // Chromium's range of the character after a visible soft hyphen starts with the hyphen's rectangle.
                if (source[1] < 0 && lines.Count > 1 && lines[^2].Source[1] >= 0 && text.Data[lines[^2].Source[1]] == '\u00AD'
                    && characters.Count > 0)
                {
                    lines[^2].Source[1] = characters[0].SourceOffset;
                    characters.RemoveAt(0);
                }
                // Collapsed characters inside a line stay in the range's text, so take the whole source span.
                foreach (Text.PlacedCharacter c in characters)
                {
                    source[0] = Math.Min(source[0], c.SourceOffset);
                    source[1] = Math.Max(source[1], c.SourceOffset);
                    if (!char.IsWhiteSpace(text.Data[c.SourceOffset]) && c.Width > 0)
                    {
                        double left = x.ToDouble() + c.X;
                        edges[0] = Math.Min(edges[0], left);
                        edges[1] = Math.Max(edges[1], left + c.Width);
                        edges[2] = Math.Min(edges[2], top);
                        edges[3] = Math.Max(edges[3], top + height);
                    }
                }
            }

            foreach ((_, _, int[] span, double[] e) in lines.Where(l => l.Edges[0] <= l.Edges[1] && l.Source[1] >= 0))
            {
                // Combining marks removed by text-transform still belong to the range of their base.
                int last = span[1];
                while (last + 1 < text.Data.Length && System.Globalization.CharUnicodeInfo.GetUnicodeCategory(text.Data[last + 1]) == System.Globalization.UnicodeCategory.NonSpacingMark)
                {
                    last++;
                }

                json.WriteStartObject();
                json.WriteNumber("node", index);
                json.WriteString("text", text.Data[span[0]..(last + 1)].Trim());
                json.WritePropertyName("rect");
                json.WriteStartObject();
                json.WriteNumber("x", Math.Round(e[0], 4));
                json.WriteNumber("y", Math.Round(e[2], 4));
                json.WriteNumber("w", Math.Round(e[1] - e[0], 4));
                json.WriteNumber("h", Math.Round(e[3] - e[2], 4));
                json.WriteEndObject();
                json.WriteEndObject();
            }

            index++;
        }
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
}
