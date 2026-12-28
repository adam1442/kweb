namespace Kweb.Style;

/// <summary>Colour spaces of CSS Color 4.</summary>
public enum CssColorSpace
{
    /// <summary>sRGB written with legacy syntax; serializes as <c>rgb()</c>.</summary>
    Legacy,

    /// <summary><c>color(srgb)</c>.</summary>
    Srgb,

    /// <summary><c>color(srgb-linear)</c>.</summary>
    SrgbLinear,

    /// <summary><c>color(display-p3)</c>.</summary>
    DisplayP3,

    /// <summary><c>color(a98-rgb)</c>.</summary>
    A98Rgb,

    /// <summary><c>color(prophoto-rgb)</c>.</summary>
    ProPhotoRgb,

    /// <summary><c>color(rec2020)</c>.</summary>
    Rec2020,

    /// <summary><c>color(xyz-d50)</c>.</summary>
    XyzD50,

    /// <summary><c>color(xyz-d65)</c>.</summary>
    XyzD65,

    /// <summary>CIE Lab.</summary>
    Lab,

    /// <summary>CIE LCH.</summary>
    Lch,

    /// <summary>Oklab.</summary>
    Oklab,

    /// <summary>Oklch.</summary>
    Oklch,

    /// <summary>HSL (interpolation only).</summary>
    Hsl,

    /// <summary>HWB (interpolation only).</summary>
    Hwb,
}

/// <summary>An absolute colour. RGB components are 0..1 (Legacy too); NaN is a missing (<c>none</c>) component.</summary>
public readonly record struct CssColor(CssColorSpace Space, double C1, double C2, double C3, double Alpha = 1)
{
    /// <summary>Transparent black.</summary>
    public static CssColor Transparent => new(CssColorSpace.Legacy, 0, 0, 0, 0);

    /// <summary>A legacy colour from 0..255 channels.</summary>
    public static CssColor FromRgb(double r, double g, double b, double a = 1) => new(CssColorSpace.Legacy, r / 255, g / 255, b / 255, a);

    private static double Z(double v) => double.IsNaN(v) ? 0 : v;

    /// <summary>sRGB channels 0..255 and alpha, clipped to the gamut.</summary>
    public (byte R, byte G, byte B, byte A) ToRgba32()
    {
        CssColor c = ConvertTo(CssColorSpace.Srgb);
        static byte B(double v) => (byte)Math.Clamp(Math.Round((Z(v) * 255) + 1e-7, MidpointRounding.AwayFromZero), 0, 255);
        return (B(c.C1), B(c.C2), B(c.C3), B(c.Alpha));
    }

    /// <summary>The CSSOM serialization Chromium uses for computed colours.</summary>
    public override string ToString()
    {
        if (Space is CssColorSpace.Legacy or CssColorSpace.Hsl or CssColorSpace.Hwb)
        {
            (byte r, byte g, byte b, _) = ToRgba32();
            double a = Math.Clamp(Z(Alpha), 0, 1);
            return a >= 1 ? $"rgb({r}, {g}, {b})" : $"rgba({r}, {g}, {b}, {LegacyAlpha(a)})";
        }

        static string N(double v) => double.IsNaN(v) ? "none" : CssFormat.Number(v);
        string alpha = !double.IsNaN(Alpha) && Alpha >= 1 ? string.Empty : " / " + N(Math.Max(Alpha, 0));
        string body = $"{N(C1)} {N(C2)} {N(C3)}{alpha}";
        return Space switch
        {
            CssColorSpace.Lab => $"lab({body})",
            CssColorSpace.Lch => $"lch({body})",
            CssColorSpace.Oklab => $"oklab({body})",
            CssColorSpace.Oklch => $"oklch({body})",
            _ => $"color({SpaceName(Space)} {body})",
        };
    }

    // CSSOM: two decimals if they round-trip through 8 bits, otherwise three.
    private static string LegacyAlpha(double a)
    {
        double byteValue = Math.Round(a * 255, MidpointRounding.AwayFromZero);
        double two = Math.Round(byteValue / 255 * 100, MidpointRounding.AwayFromZero) / 100;
        double v = Math.Round(two * 255, MidpointRounding.AwayFromZero) == byteValue ? two : Math.Round(byteValue / 255 * 1000, MidpointRounding.AwayFromZero) / 1000;
        return CssFormat.Number(v);
    }

    internal static string SpaceName(CssColorSpace s) => s switch
    {
        CssColorSpace.Srgb => "srgb",
        CssColorSpace.SrgbLinear => "srgb-linear",
        CssColorSpace.DisplayP3 => "display-p3",
        CssColorSpace.A98Rgb => "a98-rgb",
        CssColorSpace.ProPhotoRgb => "prophoto-rgb",
        CssColorSpace.Rec2020 => "rec2020",
        CssColorSpace.XyzD50 => "xyz-d50",
        CssColorSpace.XyzD65 => "xyz-d65",
        _ => s.ToString().ToLowerInvariant(),
    };

    /// <summary>Converts between spaces (css-color-4 §10 sample code); missing components count as zero.</summary>
    /// <param name="target">The space.</param>
    /// <returns>The converted colour.</returns>
    public CssColor ConvertTo(CssColorSpace target)
    {
        CssColorSpace source = Space == CssColorSpace.Legacy ? CssColorSpace.Srgb : Space;
        CssColorSpace wanted = target == CssColorSpace.Legacy ? CssColorSpace.Srgb : target;
        (double, double, double) v = (Z(C1), Z(C2), Z(C3));
        if (wanted == CssColorSpace.Srgb && source is CssColorSpace.Hsl or CssColorSpace.Hwb)
        {
            // Direct, so exact halves survive 8-bit rounding.
            v = source == CssColorSpace.Hsl ? HslToRgb(v.Item1, v.Item2 / 100, v.Item3 / 100) : HwbToRgb(v.Item1, v.Item2 / 100, v.Item3 / 100);
        }
        else if (source != wanted)
        {
            v = FromXyz65(wanted, ToXyz65(source, v));
        }

        return new CssColor(target, v.Item1, v.Item2, v.Item3, Alpha);
    }

    private static (double, double, double) Mul(double[] m, (double X, double Y, double Z) v) =>
        ((m[0] * v.X) + (m[1] * v.Y) + (m[2] * v.Z), (m[3] * v.X) + (m[4] * v.Y) + (m[5] * v.Z), (m[6] * v.X) + (m[7] * v.Y) + (m[8] * v.Z));

    private static (double, double, double) Map((double X, double Y, double Z) v, Func<double, double> f) => (f(v.X), f(v.Y), f(v.Z));

    private static double SrgbToLinear(double c) => Math.Abs(c) <= 0.04045 ? c / 12.92 : Math.Sign(c) * Math.Pow((Math.Abs(c) + 0.055) / 1.055, 2.4);

    private static double LinearToSrgb(double c) => Math.Abs(c) > 0.0031308 ? Math.Sign(c) * ((1.055 * Math.Pow(Math.Abs(c), 1 / 2.4)) - 0.055) : 12.92 * c;

    private static double Pow(double c, double e) => Math.Sign(c) * Math.Pow(Math.Abs(c), e);

    private const double RecAlpha = 1.09929682680944;
    private const double RecBeta = 0.018053968510807;

    private static readonly double[] SrgbXyz = [506752.0 / 1228815, 87881.0 / 245763, 12673.0 / 70218, 87098.0 / 409605, 175762.0 / 245763, 12673.0 / 175545, 7918.0 / 409605, 87881.0 / 737289, 1001167.0 / 1053270];
    private static readonly double[] XyzSrgb = [12831.0 / 3959, -329.0 / 214, -1974.0 / 3959, -851781.0 / 878810, 1648619.0 / 878810, 36519.0 / 878810, 705.0 / 12673, -2585.0 / 12673, 705.0 / 667];
    private static readonly double[] P3Xyz = [608311.0 / 1250200, 189793.0 / 714400, 198249.0 / 1000160, 35783.0 / 156275, 247089.0 / 357200, 198249.0 / 2500400, 0, 32229.0 / 714400, 5220557.0 / 5000800];
    private static readonly double[] XyzP3 = [446124.0 / 178915, -333277.0 / 357830, -72051.0 / 178915, -14852.0 / 17905, 63121.0 / 35810, 423.0 / 17905, 11844.0 / 330415, -50337.0 / 660830, 316169.0 / 330415];
    private static readonly double[] A98Xyz = [573536.0 / 994567, 263643.0 / 1420810, 187206.0 / 994567, 591459.0 / 1989134, 6239551.0 / 9945670, 374412.0 / 4972835, 53769.0 / 1989134, 351524.0 / 4972835, 4929758.0 / 4972835];
    private static readonly double[] XyzA98 = [1829569.0 / 896150, -506331.0 / 896150, -308931.0 / 896150, -851781.0 / 878810, 1648619.0 / 878810, 36519.0 / 878810, 16779.0 / 1248040, -147721.0 / 1248040, 1266979.0 / 1248040];
    private static readonly double[] RecXyz = [63426534.0 / 99577255, 20160776.0 / 139408157, 47086771.0 / 278816314, 26158966.0 / 99577255, 472592308.0 / 697040785, 8267143.0 / 139408157, 0, 19567812.0 / 697040785, 295819943.0 / 278816314];
    private static readonly double[] XyzRec = [30757411.0 / 17917100, -6372589.0 / 17917100, -4539589.0 / 17917100, -19765991.0 / 29648200, 47925759.0 / 29648200, 467509.0 / 29648200, 792561.0 / 44930125, -1921689.0 / 44930125, 42328811.0 / 44930125];
    private static readonly double[] ProXyz50 = [0.79776664490064230, 0.13518129740053308, 0.03134773412839220, 0.28807482881940130, 0.71183523424187300, 0.00008993693872564, 0, 0, 0.82510460251046020];
    private static readonly double[] Xyz50Pro = [1.34578688164715830, -0.25557208737979464, -0.05110186497554526, -0.54463070512490190, 1.50824774284514680, 0.02052744743642139, 0, 0, 1.21196754563894520];
    private static readonly double[] D65To50 = [1.0479297925449969, 0.022946870601609652, -0.05019226628920524, 0.02962780877005599, 0.9904344267538799, -0.017073799063418826, -0.009243040646204504, 0.015055191490298152, 0.7518742814281371];
    private static readonly double[] D50To65 = [0.955473421488075, -0.02309845494876471, 0.06325924320057072, -0.0283697093338637, 1.0099953980813041, 0.021041441191917323, 0.012314014864481998, -0.020507649298898964, 1.330365926242124];
    private static readonly double[] XyzLms = [0.8190224379967030, 0.3619062600528904, -0.1288737815209879, 0.0329836539323885, 0.9292868615863434, 0.0361446663506424, 0.0481771893596242, 0.2642395317527308, 0.6335478284694309];
    private static readonly double[] LmsXyz = [1.2268798758459243, -0.5578149944602171, 0.2813910456659647, -0.0405757452148008, 1.1122868032803170, -0.0717110580655164, -0.0763729366746601, -0.4214933324022432, 1.5869240198367816];
    private static readonly double[] LmsOklab = [0.2104542683093140, 0.7936177747023054, -0.0040720430116193, 1.9779985324311684, -2.4285922420485799, 0.4505937096174110, 0.0259040424655478, 0.7827717124575296, -0.8086757549230774];
    private static readonly double[] OklabLms = [1, 0.3963377773761749, 0.2158037573099136, 1, -0.1055613458156586, -0.0638541728258133, 1, -0.0894841775298119, -1.2914855480194092];
    private static readonly (double X, double Y, double Z) White50 = (0.3457 / 0.3585, 1.0, (1.0 - 0.3457 - 0.3585) / 0.3585);

    private static (double, double, double) Polar((double L, double A, double B) v)
    {
        double chroma = Math.Sqrt((v.A * v.A) + (v.B * v.B));
        double hue = Math.Atan2(v.B, v.A) * 180 / Math.PI;
        return (v.L, chroma, hue < 0 ? hue + 360 : hue);
    }

    private static (double, double, double) Rect((double L, double C, double H) v) =>
        (v.L, v.C * Math.Cos(v.H * Math.PI / 180), v.C * Math.Sin(v.H * Math.PI / 180));

    private static (double, double, double) HslToRgb(double h, double s, double l)
    {
        h = ((h % 360) + 360) % 360;
        double F(double n)
        {
            double k = (n + (h / 30)) % 12;
            return l - (s * Math.Min(l, 1 - l) * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1)));
        }

        return (F(0), F(8), F(4));
    }

    internal static (double, double, double) HwbToRgb(double h, double w, double b)
    {
        if (w + b >= 1)
        {
            double g = w / (w + b);
            return (g, g, g);
        }

        (double r, double gr, double bl) = HslToRgb(h, 1, 0.5);
        double s = 1 - w - b;
        return ((r * s) + w, (gr * s) + w, (bl * s) + w);
    }

    private static (double H, double S, double L) RgbToHsl(double r, double g, double b)
    {
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
        double h = double.NaN, s = 0, l = (min + max) / 2;
        if (d > 1e-9)
        {
            s = l is 0 or 1 ? 0 : (max - l) / Math.Min(l, 1 - l);
            h = max == r ? ((g - b) / d) + (g < b ? 6 : 0) : max == g ? ((b - r) / d) + 2 : ((r - g) / d) + 4;
            h *= 60;
        }

        return (h, s, l);
    }

    private static (double, double, double) ToXyz65(CssColorSpace space, (double, double, double) v)
    {
        switch (space)
        {
            case CssColorSpace.Srgb:
                return Mul(SrgbXyz, Map(v, SrgbToLinear));
            case CssColorSpace.SrgbLinear:
                return Mul(SrgbXyz, v);
            case CssColorSpace.DisplayP3:
                return Mul(P3Xyz, Map(v, SrgbToLinear));
            case CssColorSpace.A98Rgb:
                return Mul(A98Xyz, Map(v, c => Pow(c, 563.0 / 256)));
            case CssColorSpace.Rec2020:
                return Mul(RecXyz, Map(v, c => Math.Abs(c) < RecBeta * 4.5 ? c / 4.5 : Math.Sign(c) * Math.Pow((Math.Abs(c) + RecAlpha - 1) / RecAlpha, 1 / 0.45)));
            case CssColorSpace.ProPhotoRgb:
                return Mul(D50To65, Mul(ProXyz50, Map(v, c => Math.Abs(c) <= 16.0 / 512 ? c / 16 : Pow(c, 1.8))));
            case CssColorSpace.XyzD50:
                return Mul(D50To65, v);
            case CssColorSpace.Lab:
                const double K = 24389.0 / 27, E = 216.0 / 24389;
                double fy = (v.Item1 + 16) / 116, fx = (v.Item2 / 500) + fy, fz = fy - (v.Item3 / 200);
                double x = Math.Pow(fx, 3) > E ? Math.Pow(fx, 3) : ((116 * fx) - 16) / K;
                double y = v.Item1 > K * E ? Math.Pow(fy, 3) : v.Item1 / K;
                double z = Math.Pow(fz, 3) > E ? Math.Pow(fz, 3) : ((116 * fz) - 16) / K;
                return Mul(D50To65, (x * White50.X, y * White50.Y, z * White50.Z));
            case CssColorSpace.Lch:
                return ToXyz65(CssColorSpace.Lab, Rect(v));
            case CssColorSpace.Oklab:
                return Mul(LmsXyz, Map(Mul(OklabLms, v), c => c * c * c));
            case CssColorSpace.Oklch:
                return ToXyz65(CssColorSpace.Oklab, Rect(v));
            case CssColorSpace.Hsl:
                return ToXyz65(CssColorSpace.Srgb, HslToRgb(v.Item1, v.Item2 / 100, v.Item3 / 100));
            case CssColorSpace.Hwb:
                return ToXyz65(CssColorSpace.Srgb, HwbToRgb(v.Item1, v.Item2 / 100, v.Item3 / 100));
            default:
                return v;
        }
    }

    private static (double, double, double) FromXyz65(CssColorSpace space, (double, double, double) v)
    {
        switch (space)
        {
            case CssColorSpace.Srgb:
                return Map(Mul(XyzSrgb, v), LinearToSrgb);
            case CssColorSpace.SrgbLinear:
                return Mul(XyzSrgb, v);
            case CssColorSpace.DisplayP3:
                return Map(Mul(XyzP3, v), LinearToSrgb);
            case CssColorSpace.A98Rgb:
                return Map(Mul(XyzA98, v), c => Pow(c, 256.0 / 563));
            case CssColorSpace.Rec2020:
                return Map(Mul(XyzRec, v), c => Math.Abs(c) > RecBeta ? Math.Sign(c) * ((RecAlpha * Math.Pow(Math.Abs(c), 0.45)) - (RecAlpha - 1)) : 4.5 * c);
            case CssColorSpace.ProPhotoRgb:
                return Map(Mul(Xyz50Pro, Mul(D65To50, v)), c => Math.Abs(c) >= 1.0 / 512 ? Pow(c, 1 / 1.8) : 16 * c);
            case CssColorSpace.XyzD50:
                return Mul(D65To50, v);
            case CssColorSpace.Lab:
                const double K = 24389.0 / 27, E = 216.0 / 24389;
                (double x, double y, double z) = Mul(D65To50, v);
                static double F(double t) => t > E ? Math.Cbrt(t) : ((K * t) + 16) / 116;
                double fx = F(x / White50.X), fy = F(y / White50.Y), fz = F(z / White50.Z);
                return ((116 * fy) - 16, 500 * (fx - fy), 200 * (fy - fz));
            case CssColorSpace.Lch:
                return Polar(FromXyz65(CssColorSpace.Lab, v));
            case CssColorSpace.Oklab:
                return Mul(LmsOklab, Map(Mul(XyzLms, v), Math.Cbrt));
            case CssColorSpace.Oklch:
                return Polar(FromXyz65(CssColorSpace.Oklab, v));
            case CssColorSpace.Hsl:
            case CssColorSpace.Hwb:
                (double r, double g, double b) = FromXyz65(CssColorSpace.Srgb, v);
                (double h, double s, double l) = RgbToHsl(r, g, b);
                return space == CssColorSpace.Hsl ? (h, s * 100, l * 100) : (h, Math.Min(r, Math.Min(g, b)) * 100, (1 - Math.Max(r, Math.Max(g, b))) * 100);
            default:
                return v;
        }
    }
}

/// <summary>A colour value.</summary>
public sealed class CssColorValue(CssColor color) : CssValue
{
    /// <summary>The colour.</summary>
    public CssColor Color { get; } = color;

    private protected override string Serialize() => Color.ToString();
}
