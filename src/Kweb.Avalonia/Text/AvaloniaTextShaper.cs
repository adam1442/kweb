using System.Globalization;
using Avalonia.Media;
using Avalonia.Media.Fonts;
using Avalonia.Media.TextFormatting;
using Kweb.Layout.Text;
using Kweb.Paint.Text;
using SkiaSharp;
using KwebFace = Kweb.Layout.Text.FontFace;

namespace Kweb.Avalonia.Text;

/// <summary>
/// <see cref="ITextShaper"/> over Avalonia's HarfBuzz shaper. Metrics come from Skia, which is what Chromium reads.
/// Faces registered with <see cref="AddFace"/> are used first; other families come from the system font manager.
/// </summary>
public sealed class AvaloniaTextShaper : ITextShaper
{
    private readonly Dictionary<string, List<Source>> _faces = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(FontDescription, int), KwebFace> _matches = [];
    // Typefaces are process-wide: the same file is loaded once however many documents use it.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Loaded> Typefaces = new(StringComparer.Ordinal);
    private readonly Dictionary<(string, double), FontMetricsData> _metrics = [];

    /// <summary>Registers a font file as a face of a family (an <c>@font-face</c> rule with a local source).</summary>
    /// <param name="family">Family name.</param>
    /// <param name="path">Font file.</param>
    /// <param name="weight">Weight of the face.</param>
    /// <param name="italic">Whether the face is italic.</param>
    /// <param name="stretch">Width percentage of the face.</param>
    public void AddFace(string family, string path, int weight = 400, bool italic = false, double stretch = 100)
    {
        ArgumentNullException.ThrowIfNull(family);
        ArgumentNullException.ThrowIfNull(path);
        if (!_faces.TryGetValue(family, out List<Source>? list))
        {
            _faces[family] = list = [];
        }

        list.Add(new Source(path, weight, italic, stretch));
        _matches.Clear();
        FacesChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Raised after <see cref="AddFace"/>; anything computed from font metrics is stale.</summary>
    public event EventHandler? FacesChanged;

    /// <inheritdoc/>
    public KwebFace Match(FontDescription font, int codePoint) =>
        Find(font, codePoint) ?? throw new InvalidOperationException($"No font is available for '{font.Family}'.");

    /// <summary>Like <see cref="Match"/>, but null when neither a registered nor a system font exists.</summary>
    internal KwebFace? Find(FontDescription font, int codePoint)
    {
        ArgumentNullException.ThrowIfNull(font);
        if (_matches.TryGetValue((font, codePoint), out KwebFace? cached))
        {
            return cached;
        }

        KwebFace? primary = null, found = null;
        foreach (string family in font.Family.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(f => f.Trim('"', '\'')))
        {
            if (Face(family, font) is not { } face)
            {
                continue;
            }

            primary ??= face;
            if (codePoint < 0 || Typefaces[face.Key].Skia.ContainsGlyph(codePoint))
            {
                found = face;
                break;
            }
        }

        if (found is null && codePoint >= 0)
        {
            // System fallback for characters no listed family covers.
            using SKTypeface? system = SKFontManager.Default.MatchCharacter(codePoint);
            found = system is null ? null : SystemFace(system.FamilyName, font);
        }

        found ??= primary ?? SystemFace(SKTypeface.Default.FamilyName, font);
        if (found is null)
        {
            return null;
        }

        _matches[(font, codePoint)] = found;
        return found;
    }

    /// <inheritdoc/>
    public FontMetricsData Metrics(KwebFace face, double size)
    {
        ArgumentNullException.ThrowIfNull(face);
        if (_metrics.TryGetValue((face.Key, size), out FontMetricsData cached))
        {
            return cached;
        }

        using var font = new SKFont(Typefaces[face.Key].Skia, (float)size) { Hinting = SKFontHinting.None, Subpixel = true, LinearMetrics = true };
        SKFontMetrics m = font.Metrics;
        var result = new FontMetricsData(
            -m.Ascent,
            m.Descent,
            m.Leading,
            m.XHeight,
            m.UnderlinePosition ?? (float)(size / 10),
            m.UnderlineThickness ?? (float)(size / 14),
            -(m.StrikeoutPosition ?? (float)(-size * 0.3)),
            m.CapHeight);
        (double emAscent, double emDescent) = EmBox(Typefaces[face.Key].Skia, -m.Ascent, m.Descent, size);
        result = result with { EmAscent = emAscent, EmDescent = emDescent };
        _metrics[(face.Key, size)] = result;
        return result;
    }

    /// <inheritdoc/>
    public IReadOnlyList<ShapedGlyph> Shape(string text, KwebFace face, double size, IReadOnlyList<string> features)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(face);
        ArgumentNullException.ThrowIfNull(features);
        if (text.Length == 0 || size <= 0)
        {
            return [];
        }

        FontFeature[] parsed = [.. features.Select(FontFeature.Parse)];
        var options = new TextShaperOptions(Typefaces[face.Key].Glyphs, size, 0, CultureInfo.InvariantCulture, 0, 0, parsed);
        using ShapedBuffer buffer = TextShaper.Current.ShapeText(text, options);
        var glyphs = new ShapedGlyph[buffer.Length];
        for (int i = 0; i < glyphs.Length; i++)
        {
            GlyphInfo g = buffer[i];
            glyphs[i] = new ShapedGlyph(g.GlyphIndex, g.GlyphCluster, g.GlyphAdvance, g.GlyphOffset.X, g.GlyphOffset.Y);
        }

        return glyphs;
    }

    // css-fonts-4 5.2: width first, then style, then weight.
    private static Source Select(List<Source> faces, FontDescription want)
    {
        double Stretch(Source s) => want.Stretch <= 100
            ? (s.Stretch <= want.Stretch ? want.Stretch - s.Stretch : 1000 + s.Stretch - want.Stretch)
            : (s.Stretch >= want.Stretch ? s.Stretch - want.Stretch : 1000 + want.Stretch - s.Stretch);
        int Weight(Source s)
        {
            int w = s.Weight, d = want.Weight;
            if (d is >= 400 and <= 500)
            {
                return w >= d && w <= 500 ? w - d : w < d ? 1000 + d - w : 2000 + w - d;
            }

            return d < 400 ? (w <= d ? d - w : 1000 + w - d) : (w >= d ? w - d : 1000 + d - w);
        }

        return faces.OrderBy(Stretch).ThenBy(s => s.Italic == want.Italic ? 0 : 1).ThenBy(Weight).First();
    }

    // Blink SimpleFontData::ComputeNormalizedTypoAscentAndDescent: OS/2 sTypoAscender/Descender (offset 68), else the
    // font metrics, scaled so that the two sum to the size.
    private static (double Ascent, double Descent) EmBox(SKTypeface typeface, double ascent, double descent, double size)
    {
        if (typeface.TryGetTableData(0x4F532F32, out byte[] os2) && os2.Length >= 72)
        {
            double typoAscent = System.Buffers.Binary.BinaryPrimitives.ReadInt16BigEndian(os2.AsSpan(68));
            double typoDescent = -System.Buffers.Binary.BinaryPrimitives.ReadInt16BigEndian(os2.AsSpan(70));
            if (typoAscent > 0 && typoAscent + typoDescent > 0)
            {
                (ascent, descent) = (typoAscent, typoDescent);
            }
        }

        double scale = ascent + descent > 0 ? size / (ascent + descent) : 0;
        return (ascent * scale, descent * scale);
    }

    private KwebFace? Face(string family, FontDescription font)
    {
        if (_faces.TryGetValue(family, out List<Source>? list))
        {
            Source source = Select(list, font);
            return Create(source.Path, () => File.OpenRead(source.Path), () => SKTypeface.FromFile(source.Path), font, source.Weight, source.Italic);
        }

        return SystemFace(family, font);
    }

    private static KwebFace? SystemFace(string family, FontDescription font)
    {
        string name = family switch
        {
            "serif" or "sans-serif" or "monospace" or "cursive" or "fantasy" or "system-ui" or "math" => string.Empty,
            _ => family,
        };
        using var style = new SKFontStyle(font.Weight, (int)SKFontStyleWidth.Normal, font.Italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright);
        SKTypeface? match = name.Length == 0 ? SKTypeface.FromFamilyName(null, style) : SKFontManager.Default.MatchFamily(name, style);
        if (match is null)
        {
            return null;
        }

        string key = $"system:{match.FamilyName}:{match.FontWeight}:{match.FontSlant}";
        return Create(key, () => match.OpenStream() is { } asset ? Copy(asset) : null, () => match, font, match.FontWeight, match.FontSlant != SKFontStyleSlant.Upright);
    }

    private static MemoryStream Copy(SKStreamAsset asset)
    {
        using (asset)
        {
            var data = new byte[asset.Length];
            asset.Read(data, data.Length);
            return new MemoryStream(data);
        }
    }

    private static KwebFace? Create(string identity, Func<Stream?> open, Func<SKTypeface?> skia, FontDescription font, int weight, bool italic)
    {
        // Chromium synthesizes bold for requests of 600 and above on a face lighter than that, and oblique for italic.
        bool bold = font.Weight >= 600 && weight < 600, oblique = font.Italic && !italic;
        string key = $"{identity}|{bold}|{oblique}";
        if (!Typefaces.TryGetValue(key, out Loaded? loaded) && !Typefaces.TryGetValue(identity, out loaded))
        {
            using Stream? stream = open();
            // One collection per face: a shared one refuses a second face of a family it already has (for example a
            // bundled file whose family is also installed), which silently fell back to the default font.
            if (stream is null || skia() is not { } typeface || LoadGlyphs(stream) is not { } glyphs)
            {
                return null;
            }

            Typefaces[identity] = loaded = new Loaded(typeface, glyphs);
        }

        Typefaces[key] = loaded;

        return new KwebFace(key, new SkiaTypeface(loaded.Skia), bold, oblique);
    }

    // The collections own their typefaces, which are cached for the life of the process.
    private static readonly System.Collections.Concurrent.ConcurrentBag<Loader> Loaders = [];

    private static GlyphTypeface? LoadGlyphs(Stream stream)
    {
        var loader = new Loader();
        Loaders.Add(loader);
        return loader.Load(stream);
    }

    private sealed record Source(string Path, int Weight, bool Italic, double Stretch);

    private sealed record Loaded(SKTypeface Skia, GlyphTypeface Glyphs);

    // A private collection is the public way to create a GlyphTypeface from a stream.
    private sealed class Loader : FontCollectionBase
    {
        public override Uri Key { get; } = new("fonts:kweb-shaper");

        public GlyphTypeface? Load(Stream stream) => TryAddGlyphTypeface(stream, out GlyphTypeface? typeface) ? typeface : null;
    }
}
