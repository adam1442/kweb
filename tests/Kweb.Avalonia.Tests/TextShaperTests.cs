using Kweb.Avalonia.Text;
using Kweb.Layout.Text;

namespace Kweb.Avalonia.Tests;

public sealed class TextShaperTests
{
    private static string Font(string name)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "tests", "conformance", "fonts", name);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException(name);
    }

    [Fact]
    public async Task Matches_weight_and_style_and_synthesizes_missing_ones()
    {
        await KwebViewTests.Session.Dispatch(
            () =>
            {
                var shaper = new AvaloniaTextShaper();
                shaper.AddFace("T", Font("NotoSans-Regular.ttf"));
                shaper.AddFace("T", Font("NotoSans-Bold.ttf"), 700);

                FontFace regular = shaper.Match(new FontDescription("T", 16, 500), 'a');
                FontFace bold = shaper.Match(new FontDescription("T", 16, 600), 'a');
                FontFace oblique = shaper.Match(new FontDescription("T", 16, 400, true), 'a');
                Assert.NotEqual(regular.Key, bold.Key);
                Assert.False(bold.SyntheticBold);
                Assert.True(oblique.SyntheticOblique);

                // The same file must shape again under a synthetic variant.
                Assert.Equal(2, shaper.Shape("ab", oblique, 16, []).Count);
                Assert.Single(shaper.Shape("fi", regular, 16, []));
                Assert.Equal(2, shaper.Shape("fi", regular, 16, ["liga=0"]).Count);
                Assert.True(shaper.Metrics(regular, 16).Ascent > shaper.Metrics(regular, 16).Descent);
                return true;
            },
            TestContext.Current.CancellationToken);
    }
}
