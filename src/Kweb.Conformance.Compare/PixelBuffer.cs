using SkiaSharp;

namespace Kweb.Conformance.Compare;

/// <summary>Decoded image: row-major, non-premultiplied RGBA colours.</summary>
internal sealed class PixelBuffer(int width, int height, SKColor[] pixels)
{
    public int Width { get; } = width;

    public int Height { get; } = height;

    public SKColor[] Pixels { get; } = pixels.Length == checked(width * height)
        ? pixels
        : throw new ArgumentException("pixel count does not match the dimensions", nameof(pixels));

    public SKColor At(int x, int y) => Pixels[(y * Width) + x];

    public static PixelBuffer Solid(int width, int height, SKColor colour)
    {
        var px = new SKColor[checked(width * height)];
        Array.Fill(px, colour);
        return new PixelBuffer(width, height, px);
    }

    public static PixelBuffer Decode(string path)
    {
        using SKBitmap? bmp = SKBitmap.Decode(path) ?? throw new InvalidDataException($"cannot decode PNG '{path}'");
        return new PixelBuffer(bmp.Width, bmp.Height, bmp.Pixels);
    }

    public byte[] EncodePng()
    {
        using var bmp = new SKBitmap(new SKImageInfo(Width, Height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        bmp.Pixels = Pixels;
        using SKImage image = SKImage.FromBitmap(bmp);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}
