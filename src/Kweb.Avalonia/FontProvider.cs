using Avalonia.Media;
using Avalonia.Media.Fonts;

namespace Kweb.Avalonia;

/// <summary>Makes font files that ship with an application available to Avalonia's font manager.</summary>
public interface IFontProvider
{
    /// <summary>The URI prefix of the registered family names, for <c>new FontFamily($"{Key}#Name")</c>.</summary>
    Uri Key { get; }

    /// <summary>Adds a font file.</summary>
    /// <param name="path">TrueType or OpenType file.</param>
    /// <returns>The family name, or null when the file is not a usable font.</returns>
    string? AddFile(string path);
}

/// <summary>A custom Avalonia font collection loaded from files. Text drawing uses it from prompt 10.</summary>
public sealed class BundledFontCollection : FontCollectionBase, IFontProvider
{
    /// <summary>The collection URI.</summary>
    public override Uri Key { get; } = new("fonts:kweb");

    /// <summary>Creates a collection and registers it with <see cref="FontManager.Current"/>.</summary>
    /// <returns>The collection.</returns>
    public static BundledFontCollection Register()
    {
        var collection = new BundledFontCollection();
        FontManager.Current.AddFontCollection(collection);
        return collection;
    }

    /// <inheritdoc/>
    public string? AddFile(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return TryAddGlyphTypeface(stream, out GlyphTypeface? typeface) ? typeface.FamilyName : null;
    }
}
