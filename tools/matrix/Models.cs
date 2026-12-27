using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kweb.Matrix;

internal static class FeatureKinds
{
    public const string HtmlElement = "html-element";
    public const string CssProperty = "css-property";
    public const string PseudoClass = "css-pseudo-class";
    public const string PseudoElement = "css-pseudo-element";
    public const string Combinator = "css-combinator";
    public const string AtRule = "css-at-rule";

    /// <summary>Feature id prefix per kind; the prefix is what conformance cases write (for example <c>css:display</c>).</summary>
    public static string Prefix(string kind) => kind switch
    {
        HtmlElement => "html",
        CssProperty => "css",
        PseudoClass => "css-pseudo-class",
        PseudoElement => "css-pseudo-element",
        Combinator => "css-combinator",
        AtRule => "css-at-rule",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "unknown feature kind"),
    };

    public static IReadOnlyList<string> All { get; } = [HtmlElement, CssProperty, PseudoClass, PseudoElement, Combinator, AtRule];
}

internal static class Statuses
{
    public const string Supported = "supported";
    public const string Partial = "partial";
    public const string NotSupported = "not-supported";
}

internal sealed record FeatureRow(
    string Id,
    string Kind,
    string Name,
    string? Spec,
    string Tier,
    string TierBasis,
    IReadOnlyList<string> Flags,
    string Status,
    IReadOnlyList<string> Tests,
    string Notes,
    string? LastVerified);

internal sealed record SourceInfo(string Retrieved, string Licence, IReadOnlyDictionary<string, string> Packages);

internal sealed record FeaturesFile(int Schema, SourceInfo Source, IReadOnlyDictionary<string, int> Counts, IReadOnlyList<FeatureRow> Features)
{
    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        NewLine = "\n",
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public string Serialize() => JsonSerializer.Serialize(this, Json) + "\n";

    public static FeaturesFile Parse(string json) =>
        JsonSerializer.Deserialize<FeaturesFile>(json, Json) ?? throw new InvalidDataException("features.json is empty");

    public static Dictionary<string, int> CountByKind(IEnumerable<FeatureRow> rows) =>
        FeatureKinds.All.ToDictionary(k => k, k => rows.Count(r => r.Kind == k), StringComparer.Ordinal);
}
