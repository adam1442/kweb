using Kweb.Layout.Text;

namespace Kweb.Layout.Tests;

/// <summary>
/// The metrics of the Ahem test font (web-platform-tests fonts/Ahem.ttf, read from its tables: 1000 units per em,
/// hhea and OS/2 ascent 800 and descent 200, no line gap, x-height and cap height 800, advance 1000 for the printable
/// glyphs). Every glyph is one em wide, so layouts of tests that use Ahem are exact without a font file.
/// </summary>
public sealed class AhemTextShaper : ITextShaper
{
    private static readonly FontFace Face = new("Ahem", new object());

    public FontFace Match(FontDescription font, int codePoint) => Face;

    public FontMetricsData Metrics(FontFace face, double size) =>
        new(size * 0.8, size * 0.2, 0, size * 0.8, size * 0.1, size / 20, size * 0.3, size * 0.8) { EmAscent = size * 0.8, EmDescent = size * 0.2 };

    public IReadOnlyList<ShapedGlyph> Shape(string text, FontFace face, double size, IReadOnlyList<string> features) =>
        [.. text.Select((c, i) => new ShapedGlyph(c, i, size))];
}
