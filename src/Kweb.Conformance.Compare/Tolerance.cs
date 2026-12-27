using System.Globalization;

namespace Kweb.Conformance.Compare;

/// <summary>
/// Effective tolerances for one case. Defaults are SPEC section 4; a case may only tighten them unless it names an ADR.
/// </summary>
internal sealed record Tolerance(double BoxPx, double PixelFraction, int ChannelDelta, bool IgnoreAntiAliasing)
{
    public const double TextFreeBoxPx = 0.5;
    public const double TextBoxPx = 1.0;
    public const double TextFreePixelFraction = 0.002;
    public const double TextPixelFraction = 0.02;
    public const int DefaultChannelDelta = 24;

    /// <summary>Zero tolerance, used for run-versus-run determinism checks.</summary>
    public static Tolerance Strict { get; } = new(0, 0, 0, false);

    public static Tolerance DefaultFor(bool hasText) => hasText
        ? new Tolerance(TextBoxPx, TextPixelFraction, DefaultChannelDelta, true)
        : new Tolerance(TextFreeBoxPx, TextFreePixelFraction, DefaultChannelDelta, false);

    /// <summary>
    /// Applies case overrides to the defaults. A looser value without an ADR reference is a problem, not an override.
    /// </summary>
    public static (Tolerance Effective, IReadOnlyList<string> Problems) Resolve(ToleranceOverride? overrides, bool hasText)
    {
        Tolerance d = DefaultFor(hasText);
        if (overrides is null)
        {
            return (d, []);
        }

        var problems = new List<string>();
        bool hasAdr = !string.IsNullOrWhiteSpace(overrides.Adr);
        double box = d.BoxPx;
        double fraction = d.PixelFraction;
        int channel = d.ChannelDelta;

        if (overrides.BoxPx is { } b)
        {
            Apply(b > d.BoxPx, nameof(overrides.BoxPx), b.ToString(CultureInfo.InvariantCulture), ref box, b);
        }

        if (overrides.PixelFraction is { } f)
        {
            Apply(f > d.PixelFraction, nameof(overrides.PixelFraction), f.ToString(CultureInfo.InvariantCulture), ref fraction, f);
        }

        if (overrides.ChannelDelta is { } c)
        {
            double cd = channel;
            Apply(c > d.ChannelDelta, nameof(overrides.ChannelDelta), c.ToString(CultureInfo.InvariantCulture), ref cd, c);
            channel = (int)cd;
        }

        return (new Tolerance(box, fraction, channel, d.IgnoreAntiAliasing), problems);

        void Apply(bool loosens, string name, string shown, ref double target, double value)
        {
            if (loosens && !hasAdr)
            {
                problems.Add($"tolerance override {name}={shown} is looser than the SPEC default and has no \"adr\" reference");
                return;
            }

            target = value;
        }
    }
}
