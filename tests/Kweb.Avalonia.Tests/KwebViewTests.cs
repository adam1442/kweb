using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Themes.Fluent;
using Kweb.Dom;
using SkiaSharp;

namespace Kweb.Avalonia.Tests;

public sealed class TestApp : Application
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<TestApp>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    public override void Initialize() => Styles.Add(new FluentTheme());
}

/// <summary>
/// Renders through the real control. The goldens are kweb's own reviewed output (a regression guard, not parity). Set
/// KWEB_UPDATE_GOLDENS to the goldens source directory to rewrite them.
/// </summary>
public sealed class KwebViewTests
{
    // Not disposed: see ADR-0027.
    internal static readonly HeadlessUnitTestSession Session = HeadlessUnitTestSession.StartNew(typeof(TestApp));

    private static readonly Dictionary<string, string> Primitives = new(StringComparer.Ordinal)
    {
        ["fill"] = "background:#3366cc",
        ["border-solid-mixed"] = "border-style:solid;border-width:6px 10px 14px 4px;border-color:red green blue orange",
        ["border-dashed"] = "border:6px dashed #222",
        ["border-dotted"] = "border:6px dotted #222",
        ["border-3d"] = "border:12px groove #69c",
        ["radius"] = "background:#4a8;border:5px solid #222;border-radius:30px / 18px",
        ["shadow"] = "background:#eee;box-shadow:6px 6px 10px #000, inset 0 0 8px #c00",
        ["linear-gradient"] = "background:linear-gradient(45deg, red, yellow 40%, blue)",
        ["radial-conic"] = "background:radial-gradient(circle, rgba(255,255,255,1), rgba(255,255,255,0)), conic-gradient(red, lime, blue, red)",
        ["opacity-outline"] = "background:#c00;opacity:.5;outline:4px double #000;outline-offset:3px",
    };

    public static TheoryData<string> Names() => [.. Primitives.Keys];

    private static (byte[] Pixels, int Width, int Height) Capture(KwebDocument document, double scale = 1)
    {
        var window = new Window { Width = 100, Height = 80, Content = new KwebView { Document = document } };
        window.SetRenderScaling(scale);
        window.Show();
        try
        {
            using WriteableBitmap frame = window.CaptureRenderedFrame()!;
            using var png = new MemoryStream();
            frame.Save(png, PngBitmapEncoderOptions.Default);
            using SKBitmap bitmap = SKBitmap.Decode(png.ToArray());
            return (bitmap.Bytes, bitmap.Width, bitmap.Height);
        }
        finally
        {
            window.Close();
        }
    }

    private static KwebDocument Box(string style) => KwebDocument.Parse(
        $"<!doctype html><style>html,body{{margin:0}}</style><div id='box' style='width:60px;height:40px;margin:12px 0 0 14px;{style}'></div>");

    [Theory]
    [MemberData(nameof(Names))]
    public async Task Primitive_matches_golden(string name)
    {
        var (pixels, width, height) = await Session.Dispatch(() => Capture(Box(Primitives[name])), TestContext.Current.CancellationToken);
        if (Environment.GetEnvironmentVariable("KWEB_UPDATE_GOLDENS") is { Length: > 0 } directory)
        {
            using var image = SKImage.FromPixelCopy(new SKImageInfo(width, height, SKColorType.Bgra8888), pixels);
            using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
            await File.WriteAllBytesAsync(Path.Combine(directory, name + ".png"), encoded.ToArray(), TestContext.Current.CancellationToken);
        }

        using SKBitmap golden = SKBitmap.Decode(Path.Combine(AppContext.BaseDirectory, "goldens", name + ".png"));
        Assert.Equal((golden.Width, golden.Height), (width, height));
        byte[] expected = golden.Bytes;
        int differing = 0;
        for (int i = 0; i < expected.Length; i += 4)
        {
            if (Enumerable.Range(i, 4).Any(k => Math.Abs(expected[k] - pixels[k]) > 24))
            {
                differing++;
            }
        }

        Assert.True(differing <= width * height / 500, $"{name}: {differing} pixels differ from the golden");
    }

    [Fact]
    public async Task Two_frames_of_the_same_document_are_identical()
    {
        var (first, second) = await Session.Dispatch(
            () => (Capture(Box(Primitives["shadow"])), Capture(Box(Primitives["shadow"]))), TestContext.Current.CancellationToken);

        Assert.Equal(first.Pixels, second.Pixels);
    }

    [Fact]
    public async Task Frame_size_follows_the_render_scaling()
    {
        var frame = await Session.Dispatch(() => Capture(Box("background:red"), 2), TestContext.Current.CancellationToken);

        Assert.Equal((200, 160), (frame.Width, frame.Height));
    }

    [Fact]
    public async Task State_changes_repaint_and_hit_testing_finds_the_box() => await Session.Dispatch(
        () =>
        {
            var document = KwebDocument.Parse("<style>body{margin:0}#a{width:50px;height:50px}#a:hover{background:red}</style><div id=a></div>");
            var view = new KwebView { Document = document };
            var window = new Window { Width = 100, Height = 80, Content = view };
            window.Show();
            window.CaptureRenderedFrame()?.Dispose();
            var box = view.HitTest(new Point(10, 10))!;
            Assert.Equal("a", box.GetAttribute("id"));
            int before = view.DisplayList!.Items.Length;

            document.SetHover(box, true);
            window.CaptureRenderedFrame()?.Dispose();

            Assert.Equal(before + 1, view.DisplayList!.Items.Length);
            window.Close();
        },
        TestContext.Current.CancellationToken);

    [Fact]
    public async Task Bundled_fonts_load_into_an_Avalonia_collection() => await Session.Dispatch(
        () =>
        {
            var fonts = BundledFontCollection.Register();
            string[] files = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "fonts"), "*.ttf");
            Assert.NotEmpty(files);
            Assert.All(files, f => Assert.False(string.IsNullOrEmpty(fonts.AddFile(f))));
        },
        TestContext.Current.CancellationToken);

    [Fact]
    public async Task Linked_style_sheets_are_loaded_from_files() => await Session.Dispatch(
        () =>
        {
            string directory = Directory.CreateTempSubdirectory("kweb").FullName;
            File.WriteAllText(Path.Combine(directory, "a.kcss"), "div { width: 7px }");
            File.WriteAllText(Path.Combine(directory, "page.khtml"), "<link rel=stylesheet href=a.kcss><div id=a></div>");

            var document = KwebDocument.Load(Path.Combine(directory, "page.khtml"));

            Assert.Equal("7px", document.Styles.GetResolvedValue(document.Document.QuerySelectorAll("#a")[0], "width"));
            Directory.Delete(directory, recursive: true);
        },
        TestContext.Current.CancellationToken);
}
