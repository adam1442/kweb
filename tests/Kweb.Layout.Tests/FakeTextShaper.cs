using Kweb.Layout.Text;

namespace Kweb.Layout.Tests;

/// <summary>Every UTF-16 unit is half the font size wide; ascent 0.8 and descent 0.2 of the size.</summary>
internal sealed class FakeTextShaper : ITextShaper
{
    private static readonly FontFace Face = new("fake", new object());

    public FontFace Match(FontDescription font, int codePoint) => Face;

    public FontMetricsData Metrics(FontFace face, double size) => new(size * 0.8, size * 0.2, 0, size * 0.5, size * 0.1, 1, size * 0.3) { EmAscent = size * 0.8, EmDescent = size * 0.2 };

    public IReadOnlyList<ShapedGlyph> Shape(string text, FontFace face, double size, IReadOnlyList<string> features) =>
        [.. text.Select((c, i) => new ShapedGlyph(c, i, size / 2))];
}
