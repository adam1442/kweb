namespace Kweb.Style.Media;

/// <summary>Values of <c>prefers-color-scheme</c>.</summary>
public enum ColorScheme
{
    /// <summary>Light theme.</summary>
    Light,

    /// <summary>Dark theme.</summary>
    Dark,
}

/// <summary>Values of <c>prefers-contrast</c>.</summary>
public enum ContrastPreference
{
    /// <summary>No preference.</summary>
    NoPreference,

    /// <summary>More contrast.</summary>
    More,

    /// <summary>Less contrast.</summary>
    Less,

    /// <summary>Custom palette.</summary>
    Custom,
}

/// <summary>Values of <c>color-gamut</c>: the widest gamut the output can display.</summary>
public enum ColorGamut
{
    /// <summary>sRGB.</summary>
    Srgb,

    /// <summary>Display P3.</summary>
    P3,

    /// <summary>Rec. 2020.</summary>
    Rec2020,
}

/// <summary>Values of <c>hover</c> and <c>any-hover</c>.</summary>
public enum HoverCapability
{
    /// <summary>Cannot hover.</summary>
    None,

    /// <summary>Can hover conveniently.</summary>
    Hover,
}

/// <summary>Values of <c>pointer</c> and <c>any-pointer</c>.</summary>
public enum PointerCapability
{
    /// <summary>No pointing device.</summary>
    None,

    /// <summary>Limited accuracy (touch).</summary>
    Coarse,

    /// <summary>Accurate (mouse, pen).</summary>
    Fine,
}

/// <summary>Values of <c>update</c>.</summary>
public enum UpdateFrequency
{
    /// <summary>Static output.</summary>
    None,

    /// <summary>Slow updates.</summary>
    Slow,

    /// <summary>Fast updates.</summary>
    Fast,
}

/// <summary>Values of <c>scripting</c>.</summary>
public enum ScriptingSupport
{
    /// <summary>No scripting.</summary>
    None,

    /// <summary>Scripting only during the initial page load.</summary>
    InitialOnly,

    /// <summary>Scripting enabled.</summary>
    Enabled,
}

/// <summary>Values of <c>display-mode</c>.</summary>
public enum DisplayMode
{
    /// <summary>A normal browser tab or window.</summary>
    Browser,

    /// <summary>minimal-ui.</summary>
    MinimalUi,

    /// <summary>standalone.</summary>
    Standalone,

    /// <summary>fullscreen.</summary>
    Fullscreen,
}

/// <summary>
/// The host supplied facts that media queries are evaluated against. The host (for example the Avalonia control) builds one
/// from window size, DPI, theme variant and accessibility settings and hands a new instance to the style engine on change.
/// </summary>
public sealed record MediaEnvironment
{
    /// <summary>Media type: <c>screen</c> or <c>print</c>.</summary>
    public string MediaType { get; init; } = "screen";

    /// <summary>Viewport width in CSS pixels.</summary>
    public double Width { get; init; } = 800;

    /// <summary>Viewport height in CSS pixels.</summary>
    public double Height { get; init; } = 600;

    /// <summary>Width of the output device in CSS pixels (<c>device-width</c>); the viewport width when zero.</summary>
    public double DeviceWidth { get; init; }

    /// <summary>Height of the output device in CSS pixels (<c>device-height</c>); the viewport height when zero.</summary>
    public double DeviceHeight { get; init; }

    /// <summary>Device pixels per CSS pixel (<c>resolution</c> in <c>dppx</c>).</summary>
    public double Resolution { get; init; } = 1;

    /// <summary>Bits per colour component, 0 for a monochrome device.</summary>
    public int ColorBits { get; init; } = 8;

    /// <summary>Entries of the colour lookup table, 0 when the device does not use one.</summary>
    public int ColorIndex { get; init; }

    /// <summary>Bits per pixel in the monochrome frame buffer, 0 for a colour device.</summary>
    public int MonochromeBits { get; init; }

    /// <summary>Widest displayable gamut.</summary>
    public ColorGamut Gamut { get; init; } = ColorGamut.Srgb;

    /// <summary>Theme variant.</summary>
    public ColorScheme Scheme { get; init; } = ColorScheme.Light;

    /// <summary>The user asks for reduced motion.</summary>
    public bool ReducedMotion { get; init; }

    /// <summary>Contrast preference.</summary>
    public ContrastPreference Contrast { get; init; } = ContrastPreference.NoPreference;

    /// <summary>A forced colour mode (Windows high contrast) is active.</summary>
    public bool ForcedColors { get; init; }

    /// <summary>Hover capability of the primary pointing device.</summary>
    public HoverCapability Hover { get; init; } = HoverCapability.Hover;

    /// <summary>Accuracy of the primary pointing device.</summary>
    public PointerCapability Pointer { get; init; } = PointerCapability.Fine;

    /// <summary>Hover capability of any pointing device.</summary>
    public HoverCapability AnyHover { get; init; } = HoverCapability.Hover;

    /// <summary>Accuracy of the most capable pointing device.</summary>
    public PointerCapability AnyPointer { get; init; } = PointerCapability.Fine;

    /// <summary>How the output device updates after layout.</summary>
    public UpdateFrequency Update { get; init; } = UpdateFrequency.Fast;

    /// <summary>The display mode of the application.</summary>
    public DisplayMode Display { get; init; } = DisplayMode.Browser;

    /// <summary>Whether scripting is available (kweb v1 has no script engine).</summary>
    public ScriptingSupport Scripting { get; init; } = ScriptingSupport.None;

    /// <summary>The effective device width.</summary>
    public double EffectiveDeviceWidth => DeviceWidth > 0 ? DeviceWidth : Width;

    /// <summary>The effective device height.</summary>
    public double EffectiveDeviceHeight => DeviceHeight > 0 ? DeviceHeight : Height;

    /// <summary>
    /// The names of the media features whose value differs between two environments. Only rules that mention one of
    /// these features need re-evaluation.
    /// </summary>
    /// <param name="other">The new environment.</param>
    /// <returns>Lower-case feature names; <c>type</c> stands for the media type.</returns>
    public IReadOnlySet<string> ChangedFeatures(MediaEnvironment other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var changed = new HashSet<string>(StringComparer.Ordinal);
        void Check<T>(string name, T a, T b)
        {
            if (!EqualityComparer<T>.Default.Equals(a, b))
            {
                changed.Add(name);
            }
        }

        Check("type", MediaType, other.MediaType);
        Check("width", Width, other.Width);
        Check("height", Height, other.Height);
        Check("aspect-ratio", Width / Height, other.Width / other.Height);
        Check("orientation", Height >= Width, other.Height >= other.Width);
        Check("device-width", EffectiveDeviceWidth, other.EffectiveDeviceWidth);
        Check("device-height", EffectiveDeviceHeight, other.EffectiveDeviceHeight);
        Check("device-aspect-ratio", EffectiveDeviceWidth / EffectiveDeviceHeight, other.EffectiveDeviceWidth / other.EffectiveDeviceHeight);
        Check("resolution", Resolution, other.Resolution);
        Check("color", ColorBits, other.ColorBits);
        Check("color-index", ColorIndex, other.ColorIndex);
        Check("monochrome", MonochromeBits, other.MonochromeBits);
        Check("color-gamut", Gamut, other.Gamut);
        Check("prefers-color-scheme", Scheme, other.Scheme);
        Check("prefers-reduced-motion", ReducedMotion, other.ReducedMotion);
        Check("prefers-contrast", Contrast, other.Contrast);
        Check("forced-colors", ForcedColors, other.ForcedColors);
        Check("hover", Hover, other.Hover);
        Check("pointer", Pointer, other.Pointer);
        Check("any-hover", AnyHover, other.AnyHover);
        Check("any-pointer", AnyPointer, other.AnyPointer);
        Check("update", Update, other.Update);
        Check("display-mode", Display, other.Display);
        Check("scripting", Scripting, other.Scripting);
        return changed;
    }
}
