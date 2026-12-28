#pragma warning disable CA1308 // CSS keywords are ASCII; lower-casing is the normalisation the specifications prescribe.
using System.Collections.Immutable;
using Kweb.Syntax.Css;

namespace Kweb.Style.Media;

/// <summary>Three valued logic of media conditions (Media Queries 4, "unknown").</summary>
public enum MediaResult
{
    /// <summary>The condition is false.</summary>
    False,

    /// <summary>The condition is true.</summary>
    True,

    /// <summary>The condition is unknown (unsupported feature or invalid value); it never matches by itself.</summary>
    Unknown,
}

/// <summary>Evaluates parsed media queries against a <see cref="MediaEnvironment"/>.</summary>
public static class MediaQueryEvaluator
{
    private static readonly HashSet<string> RangeFeatures = new(StringComparer.Ordinal)
    {
        "width", "height", "aspect-ratio", "resolution", "color", "color-index", "monochrome", "device-width", "device-height", "device-aspect-ratio",
    };

    private static readonly HashSet<string> DiscreteFeatures = new(StringComparer.Ordinal)
    {
        "orientation", "color-gamut", "prefers-color-scheme", "prefers-reduced-motion", "prefers-contrast", "forced-colors", "hover", "pointer",
        "any-hover", "any-pointer", "update", "display-mode", "scripting",
    };

    /// <summary>Names of every media feature kweb evaluates.</summary>
    public static IReadOnlySet<string> SupportedFeatures { get; } = new HashSet<string>(RangeFeatures.Concat(DiscreteFeatures), StringComparer.Ordinal);

    /// <summary>A delegate for <see cref="StyleEngineOptions.MediaEvaluator"/>.</summary>
    /// <param name="environment">The environment.</param>
    /// <returns>A function deciding <c>@media</c> rules.</returns>
    public static Func<CssMediaRuleSyntax, bool> ForEnvironment(MediaEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return rule => Matches(rule.Queries, environment);
    }

    /// <summary>Parses and evaluates a media query list (<c>matchMedia</c>).</summary>
    /// <param name="queryText">E.g. <c>(min-width: 600px), print</c>.</param>
    /// <param name="environment">The environment.</param>
    /// <returns>True when any query matches.</returns>
    public static bool Matches(string queryText, MediaEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(queryText);
        return Matches(CssConditions.ParseMediaQueryList(queryText, null), environment);
    }

    /// <summary>Evaluates a media query list: true when it is empty or any query matches.</summary>
    /// <param name="queries">The queries.</param>
    /// <param name="environment">The environment.</param>
    /// <returns>Whether the list matches.</returns>
    public static bool Matches(ImmutableArray<CssMediaQuery> queries, MediaEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        if (queries.IsDefaultOrEmpty)
        {
            return true;
        }

        foreach (CssMediaQuery q in queries)
        {
            if (Evaluate(q, environment) == MediaResult.True)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Evaluates one media query.</summary>
    /// <param name="query">The query.</param>
    /// <param name="environment">The environment.</param>
    /// <returns>The result.</returns>
    public static MediaResult Evaluate(CssMediaQuery query, MediaEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(environment);
        if (query.IsNotAll)
        {
            return MediaResult.False;
        }

        MediaResult type = MediaResult.True;
        if (query.MediaType is { } t)
        {
            type = t.ToLowerInvariant() switch
            {
                "all" => MediaResult.True,
                "screen" or "print" => t.Equals(environment.MediaType, StringComparison.OrdinalIgnoreCase) ? MediaResult.True : MediaResult.False,
                _ => MediaResult.False,
            };
        }

        MediaResult cond = query.Condition is null ? MediaResult.True : Evaluate(query.Condition, environment);
        MediaResult result = And(type, cond);
        return query.Qualifier == CssMediaQualifier.Not ? Not(result) : result;
    }

    /// <summary>Evaluates a condition tree.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="environment">The environment.</param>
    /// <returns>The result.</returns>
    public static MediaResult Evaluate(CssCondition condition, MediaEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(environment);
        return Evaluate(condition, environment, container: false, vertical: false);
    }

    /// <summary>
    /// Evaluates the size conditions of a <c>@container</c> query for a query container of the given content box
    /// (<c>width</c>, <c>height</c>, <c>inline-size</c>, <c>block-size</c>, <c>aspect-ratio</c>, <c>orientation</c>).
    /// <c>style()</c> and <c>scroll-state()</c> queries are parsed but evaluate to <see cref="MediaResult.Unknown"/> (not supported yet).
    /// </summary>
    /// <param name="condition">The condition of the container query.</param>
    /// <param name="width">Content-box width of the container in CSS pixels.</param>
    /// <param name="height">Content-box height of the container in CSS pixels.</param>
    /// <param name="verticalWritingMode">Whether the container's writing mode is vertical (inline-size is then the height).</param>
    /// <returns>The result.</returns>
    public static MediaResult EvaluateContainer(CssCondition condition, double width, double height, bool verticalWritingMode)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return Evaluate(condition, new MediaEnvironment { Width = width, Height = height }, container: true, vertical: verticalWritingMode);
    }

    private static MediaResult Evaluate(CssCondition condition, MediaEnvironment environment, bool container, bool vertical)
    {
        switch (condition.Kind)
        {
            case CssConditionKind.Not:
                return Not(Evaluate(condition.Children[0], environment, container, vertical));
            case CssConditionKind.And:
                return condition.Children.Aggregate(MediaResult.True, (acc, c) => And(acc, Evaluate(c, environment, container, vertical)));
            case CssConditionKind.Or:
                return condition.Children.Aggregate(MediaResult.False, (acc, c) => Or(acc, Evaluate(c, environment, container, vertical)));
            case CssConditionKind.Feature:
                return EvaluateFeature(condition, environment, container, vertical);
            default:
                return MediaResult.Unknown;
        }
    }

    private static readonly HashSet<string> ContainerFeatures = new(StringComparer.Ordinal) { "width", "height", "inline-size", "block-size", "aspect-ratio", "orientation" };

    // In a container query inline-size and block-size name the container's logical axes.
    private static string? Normalize(string written, bool container, bool vertical)
    {
        if (!container)
        {
            return written;
        }

        string prefix = written.StartsWith("min-", StringComparison.Ordinal) ? "min-" : written.StartsWith("max-", StringComparison.Ordinal) ? "max-" : string.Empty;
        string bare = written[prefix.Length..];
        if (!ContainerFeatures.Contains(bare))
        {
            return null;
        }

        return prefix + (bare switch
        {
            "inline-size" => vertical ? "height" : "width",
            "block-size" => vertical ? "width" : "height",
            _ => bare,
        });
    }

    /// <summary>Collects the names of the features a query list mentions (and <c>type</c> for media types).</summary>
    /// <param name="queries">The queries.</param>
    /// <returns>The names.</returns>
    public static IReadOnlySet<string> FeaturesOf(ImmutableArray<CssMediaQuery> queries)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        if (queries.IsDefault)
        {
            return names;
        }

        foreach (CssMediaQuery q in queries)
        {
            if (q.MediaType is not null)
            {
                names.Add("type");
            }

            if (q.Condition is { } c)
            {
                Collect(c, names);
            }
        }

        return names;
    }

    private static void Collect(CssCondition c, HashSet<string> into)
    {
        if (c.Kind == CssConditionKind.Feature)
        {
            into.Add(Canonical(c.Name));
        }

        foreach (CssCondition child in c.Children)
        {
            Collect(child, into);
        }
    }

    private static string Canonical(string name) =>
        name.StartsWith("min-", StringComparison.Ordinal) || name.StartsWith("max-", StringComparison.Ordinal) ? name[4..] : name;

    private static MediaResult Not(MediaResult r) => r switch
    {
        MediaResult.True => MediaResult.False,
        MediaResult.False => MediaResult.True,
        _ => MediaResult.Unknown,
    };

    private static MediaResult And(MediaResult a, MediaResult b) =>
        a == MediaResult.False || b == MediaResult.False ? MediaResult.False : a == MediaResult.Unknown || b == MediaResult.Unknown ? MediaResult.Unknown : MediaResult.True;

    private static MediaResult Or(MediaResult a, MediaResult b) =>
        a == MediaResult.True || b == MediaResult.True ? MediaResult.True : a == MediaResult.Unknown || b == MediaResult.Unknown ? MediaResult.Unknown : MediaResult.False;

    private static MediaResult Of(bool b) => b ? MediaResult.True : MediaResult.False;

    private static MediaResult EvaluateFeature(CssCondition c, MediaEnvironment env, bool container, bool vertical)
    {
        if (Normalize(c.Name, container, vertical) is not { } name)
        {
            return MediaResult.Unknown;
        }

        switch (c.Form)
        {
            case CssFeatureForm.Boolean:
                return Boolean(name, env);
            case CssFeatureForm.Plain:
                return Plain(c, name, env);
            case CssFeatureForm.Range:
                return Range(c, name, env);
            default:
                return MediaResult.Unknown;
        }
    }

    private static MediaResult Boolean(string name, MediaEnvironment env)
    {
        double? v = Numeric(name, env);
        if (v is { } n)
        {
            return Of(n != 0);
        }

        return name switch
        {
            "orientation" => MediaResult.True,
            "color-gamut" => MediaResult.True,
            "prefers-color-scheme" => MediaResult.True,
            "prefers-reduced-motion" => Of(env.ReducedMotion),
            "prefers-contrast" => Of(env.Contrast != ContrastPreference.NoPreference),
            "forced-colors" => Of(env.ForcedColors),
            "hover" => Of(env.Hover != HoverCapability.None),
            "any-hover" => Of(env.AnyHover != HoverCapability.None),
            "pointer" => Of(env.Pointer != PointerCapability.None),
            "any-pointer" => Of(env.AnyPointer != PointerCapability.None),
            "update" => Of(env.Update != UpdateFrequency.None),
            "display-mode" => MediaResult.True,
            "scripting" => Of(env.Scripting != ScriptingSupport.None),
            _ => MediaResult.Unknown,
        };
    }

    // The numeric value of a range feature; ratios are width/height, resolution in dppx.
    private static double? Numeric(string name, MediaEnvironment env) => name switch
    {
        "width" => env.Width,
        "height" => env.Height,
        "device-width" => env.EffectiveDeviceWidth,
        "device-height" => env.EffectiveDeviceHeight,
        "aspect-ratio" => env.Width / env.Height,
        "device-aspect-ratio" => env.EffectiveDeviceWidth / env.EffectiveDeviceHeight,
        "resolution" => env.Resolution,
        "color" => env.ColorBits,
        "color-index" => env.ColorIndex,
        "monochrome" => env.MonochromeBits,
        _ => null,
    };

    private enum Kind
    {
        Length,
        Ratio,
        Resolution,
        Integer,
    }

    private static Kind KindOf(string feature) => feature switch
    {
        "width" or "height" or "device-width" or "device-height" => Kind.Length,
        "aspect-ratio" or "device-aspect-ratio" => Kind.Ratio,
        "resolution" => Kind.Resolution,
        _ => Kind.Integer,
    };

    private static MediaResult Plain(CssCondition c, string written, MediaEnvironment env)
    {
        string name = written;
        string op = "=";
        if (name.StartsWith("min-", StringComparison.Ordinal))
        {
            op = ">=";
            name = name[4..];
        }
        else if (name.StartsWith("max-", StringComparison.Ordinal))
        {
            op = "<=";
            name = name[4..];
        }

        if (op != "=" && !RangeFeatures.Contains(name))
        {
            return MediaResult.Unknown;
        }

        if (RangeFeatures.Contains(name))
        {
            double? current = Numeric(name, env);
            if (current is null || !TryParseValue(KindOf(name), Significant(c.Values), out double wanted))
            {
                return MediaResult.Unknown;
            }

            return Of(Compare(current.Value, op, wanted));
        }

        return Discrete(name, Significant(c.Values), env);
    }

    private static MediaResult Discrete(string name, List<CssComponentValue> value, MediaEnvironment env)
    {
        if (value is not [CssToken { Kind: CssTokenKind.Ident } token])
        {
            return MediaResult.Unknown;
        }

        string v = token.Value.ToLowerInvariant();
        switch (name)
        {
            case "orientation":
                return v switch
                {
                    "portrait" => Of(env.Height >= env.Width),
                    "landscape" => Of(env.Height < env.Width),
                    _ => MediaResult.Unknown,
                };
            case "color-gamut":
                return v switch
                {
                    "srgb" => Of(env.Gamut >= ColorGamut.Srgb),
                    "p3" => Of(env.Gamut >= ColorGamut.P3),
                    "rec2020" => Of(env.Gamut >= ColorGamut.Rec2020),
                    _ => MediaResult.Unknown,
                };
            case "prefers-color-scheme":
                return v switch
                {
                    "light" => Of(env.Scheme == ColorScheme.Light),
                    "dark" => Of(env.Scheme == ColorScheme.Dark),
                    _ => MediaResult.Unknown,
                };
            case "prefers-reduced-motion":
                return v switch
                {
                    "no-preference" => Of(!env.ReducedMotion),
                    "reduce" => Of(env.ReducedMotion),
                    _ => MediaResult.Unknown,
                };
            case "prefers-contrast":
                return v switch
                {
                    "no-preference" => Of(env.Contrast == ContrastPreference.NoPreference),
                    "more" => Of(env.Contrast == ContrastPreference.More),
                    "less" => Of(env.Contrast == ContrastPreference.Less),
                    "custom" => Of(env.Contrast == ContrastPreference.Custom),
                    _ => MediaResult.Unknown,
                };
            case "forced-colors":
                return v switch
                {
                    "none" => Of(!env.ForcedColors),
                    "active" => Of(env.ForcedColors),
                    _ => MediaResult.Unknown,
                };
            case "hover":
            case "any-hover":
                HoverCapability h = name == "hover" ? env.Hover : env.AnyHover;
                return v switch
                {
                    "none" => Of(h == HoverCapability.None),
                    "hover" => Of(h == HoverCapability.Hover),
                    _ => MediaResult.Unknown,
                };
            case "pointer":
            case "any-pointer":
                PointerCapability p = name == "pointer" ? env.Pointer : env.AnyPointer;
                return v switch
                {
                    "none" => Of(p == PointerCapability.None),
                    "coarse" => Of(p == PointerCapability.Coarse),
                    "fine" => Of(p == PointerCapability.Fine),
                    _ => MediaResult.Unknown,
                };
            case "update":
                return v switch
                {
                    "none" => Of(env.Update == UpdateFrequency.None),
                    "slow" => Of(env.Update == UpdateFrequency.Slow),
                    "fast" => Of(env.Update == UpdateFrequency.Fast),
                    _ => MediaResult.Unknown,
                };
            case "display-mode":
                return v switch
                {
                    "browser" => Of(env.Display == DisplayMode.Browser),
                    "minimal-ui" => Of(env.Display == DisplayMode.MinimalUi),
                    "standalone" => Of(env.Display == DisplayMode.Standalone),
                    "fullscreen" => Of(env.Display == DisplayMode.Fullscreen),
                    "window-controls-overlay" or "picture-in-picture" => MediaResult.False,
                    _ => MediaResult.Unknown,
                };
            case "scripting":
                return v switch
                {
                    "none" => Of(env.Scripting == ScriptingSupport.None),
                    "initial-only" => Of(env.Scripting == ScriptingSupport.InitialOnly),
                    "enabled" => Of(env.Scripting == ScriptingSupport.Enabled),
                    _ => MediaResult.Unknown,
                };
            default:
                return MediaResult.Unknown;
        }
    }

    private static List<CssComponentValue> Significant(ImmutableArray<CssComponentValue> values) =>
        [.. values.Where(v => v is not CssToken { Kind: CssTokenKind.Whitespace })];

    private static bool Compare(double a, string op, double b) => op switch
    {
        "<" => a < b,
        "<=" => a <= b,
        ">" => a > b,
        ">=" => a >= b,
        _ => Math.Abs(a - b) <= 1e-9 * Math.Max(1, Math.Abs(b)) || a == b,
    };

    private static string Flip(string op) => op switch
    {
        "<" => ">",
        "<=" => ">=",
        ">" => "<",
        ">=" => "<=",
        _ => op,
    };

    // Range syntax: "w >= 400px", "400px <= w", "400px <= w <= 800px", "400px < w < 800px", "w = 400px".
    private static MediaResult Range(CssCondition c, string name, MediaEnvironment env)
    {
        var operands = new List<List<CssComponentValue>>();
        var ops = new List<string>();
        var cur = new List<CssComponentValue>();
        ImmutableArray<CssComponentValue> v = c.Values;
        for (int i = 0; i < v.Length; i++)
        {
            if (v[i] is CssToken { Kind: CssTokenKind.Delim } t && t.DelimChar is '<' or '>' or '=')
            {
                string op = t.Value;
                if (t.DelimChar != '=' && i + 1 < v.Length && v[i + 1] is CssToken eq && eq.IsDelim('=') && eq.Span.Start == t.Span.End)
                {
                    op += "=";
                    i++;
                }

                operands.Add(cur);
                cur = [];
                ops.Add(op);
            }
            else if (v[i] is not CssToken { Kind: CssTokenKind.Whitespace })
            {
                cur.Add(v[i]);
            }
        }

        operands.Add(cur);
        string written = c.Name;
        if (!RangeFeatures.Contains(name))
        {
            return MediaResult.Unknown;
        }

        double? current = Numeric(name, env);
        if (current is null)
        {
            return MediaResult.Unknown;
        }

        Kind kind = KindOf(name);
        MediaResult result = MediaResult.True;
        for (int i = 0; i < ops.Count; i++)
        {
            List<CssComponentValue> left = operands[i];
            List<CssComponentValue> right = operands[i + 1];
            bool leftIsName = left is [CssToken { Kind: CssTokenKind.Ident } ln] && ln.Value.Equals(written, StringComparison.OrdinalIgnoreCase);
            bool rightIsName = right is [CssToken { Kind: CssTokenKind.Ident } rn] && rn.Value.Equals(written, StringComparison.OrdinalIgnoreCase);
            MediaResult part;
            if (leftIsName && !rightIsName && TryParseValue(kind, right, out double rv))
            {
                part = Of(Compare(current.Value, ops[i], rv));
            }
            else if (rightIsName && !leftIsName && TryParseValue(kind, left, out double lv))
            {
                part = Of(Compare(current.Value, Flip(ops[i]), lv));
            }
            else
            {
                part = MediaResult.Unknown;
            }

            result = And(result, part);
        }

        return result;
    }

    private static bool TryParseValue(Kind kind, List<CssComponentValue> value, out double result)
    {
        result = 0;
        switch (kind)
        {
            case Kind.Length:
                if (value is [CssToken { Kind: CssTokenKind.Number } zero] && zero.Number == 0)
                {
                    return true;
                }

                // em and rem resolve against the initial font size, not the document's (Media Queries 4, "Evaluating Media Features").
                return value is [CssToken { Kind: CssTokenKind.Dimension } d] && new LengthContext().TryToPixels(d.Number, d.Value.ToLowerInvariant(), out result);
            case Kind.Integer:
                if (value is [CssToken { Kind: CssTokenKind.Number, IsInteger: true } n] && n.Number >= 0)
                {
                    result = n.Number;
                    return true;
                }

                return false;
            case Kind.Resolution:
                if (value is [CssToken { Kind: CssTokenKind.Ident } inf] && inf.Value.Equals("infinite", StringComparison.OrdinalIgnoreCase))
                {
                    result = double.PositiveInfinity;
                    return true;
                }

                if (value is [CssToken { Kind: CssTokenKind.Dimension } r] && r.Number >= 0)
                {
                    double? factor = r.Value.ToLowerInvariant() switch
                    {
                        "dppx" or "x" => 1,
                        "dpi" => 1 / 96.0,
                        "dpcm" => 2.54 / 96.0,
                        _ => null,
                    };
                    if (factor is { } f)
                    {
                        result = r.Number * f;
                        return true;
                    }
                }

                return false;
            default:
                // <ratio> = <number [0,∞]> [ / <number [0,∞]> ]?
                if (value is [CssToken { Kind: CssTokenKind.Number } single] && single.Number >= 0)
                {
                    result = single.Number;
                    return true;
                }

                if (value is [CssToken { Kind: CssTokenKind.Number } a, CssToken slash, CssToken { Kind: CssTokenKind.Number } b] && slash.IsDelim('/') && a.Number >= 0 && b.Number >= 0)
                {
                    result = a.Number / b.Number;
                    return !double.IsNaN(result);
                }

                return false;
        }
    }
}
