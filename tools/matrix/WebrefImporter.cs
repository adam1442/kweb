using System.Text.Json;
using System.Text.RegularExpressions;

namespace Kweb.Matrix;

/// <summary>
/// Builds the feature inventory from the committed w3c/webref snapshot (ADR-0019) and assigns tiers from docs/support-matrix/priority.json.
/// Every row starts as <c>not-supported</c>; only <see cref="StatusComputer"/> may promote it.
/// </summary>
internal static partial class WebrefImporter
{
    private static readonly string[] TierOrder = ["P0", "P1", "P2", "P3"];

    public static FeaturesFile Import(string snapshotDir, string priorityFile)
    {
        using JsonDocument versions = JsonDocument.Parse(File.ReadAllText(Path.Combine(snapshotDir, "VERSIONS.json")));
        using JsonDocument css = JsonDocument.Parse(File.ReadAllText(Path.Combine(snapshotDir, "css.json")));
        using JsonDocument priority = JsonDocument.Parse(File.ReadAllText(priorityFile));
        var tiers = new PriorityTiers(priority.RootElement);

        var rows = new List<FeatureRow>();

        // HTML elements: html.json plus the ruby extensions (duplicates by name are merged, the first spec wins).
        var seenElements = new HashSet<string>(StringComparer.Ordinal);
        foreach (string file in new[] { "html.json", "html-ruby-extensions.json" })
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(snapshotDir, "elements", file)));
            foreach (JsonElement e in doc.RootElement.GetProperty("elements").EnumerateArray())
            {
                string name = e.GetProperty("name").GetString()!;
                if (!seenElements.Add(name))
                {
                    continue;
                }

                bool obsolete = e.TryGetProperty("obsolete", out JsonElement o) && o.GetBoolean();
                (string tier, string basis) = tiers.ForElement(name);
                rows.Add(Row("html:" + name, FeatureKinds.HtmlElement, name, Href(e), tier, basis, obsolete ? ["obsolete"] : []));
            }
        }

        foreach (JsonElement p in css.RootElement.GetProperty("properties").EnumerateArray())
        {
            string name = p.GetProperty("name").GetString()!;
            string? alias = p.TryGetProperty("legacyAliasOf", out JsonElement a) ? a.GetString() : null;
            (string tier, string basis) = tiers.ForProperty(name, alias);
            rows.Add(Row("css:" + name, FeatureKinds.CssProperty, name, Href(p), tier, basis, alias is null ? [] : ["legacy-alias-of:" + alias]));
        }

        foreach (JsonElement s in css.RootElement.GetProperty("selectors").EnumerateArray())
        {
            string name = s.GetProperty("name").GetString()!;
            string kind;
            string bare;
            if (name.StartsWith("::", StringComparison.Ordinal))
            {
                kind = FeatureKinds.PseudoElement;
                bare = name[2..];
            }
            else if (name[0] == ':')
            {
                kind = FeatureKinds.PseudoClass;
                bare = name[1..];
            }
            else
            {
                kind = FeatureKinds.Combinator;
                bare = name;
            }

            (string tier, string basis) = kind == FeatureKinds.Combinator ? tiers.ForCombinator() : tiers.ForSelector(name);
            rows.Add(Row(FeatureKinds.Prefix(kind) + ":" + bare, kind, name, Href(s), tier, basis, []));
        }

        foreach (JsonElement r in css.RootElement.GetProperty("atrules").EnumerateArray())
        {
            string name = r.GetProperty("name").GetString()!;
            (string tier, string basis) = tiers.ForAtRule(name);
            rows.Add(Row("css-at-rule:" + name[1..], FeatureKinds.AtRule, name, Href(r), tier, basis, []));
        }

        rows.Sort((x, y) => string.CompareOrdinal(x.Id, y.Id));
        var dupes = rows.GroupBy(r => r.Id, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (dupes.Count > 0)
        {
            throw new InvalidDataException("duplicate feature ids: " + string.Join(", ", dupes));
        }

        var packages = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (JsonProperty pkg in versions.RootElement.GetProperty("packages").EnumerateObject())
        {
            packages[pkg.Name] = pkg.Value.GetProperty("version").GetString()!;
        }

        var source = new SourceInfo(versions.RootElement.GetProperty("retrieved").GetString()!, versions.RootElement.GetProperty("licence").GetString()!, packages);
        return new FeaturesFile(1, source, FeaturesFile.CountByKind(rows), rows);
    }

    private static string? Href(JsonElement e) => e.TryGetProperty("href", out JsonElement h) ? h.GetString() : null;

    private static FeatureRow Row(string id, string kind, string name, string? spec, string tier, string basis, IReadOnlyList<string> flags) =>
        new(id, kind, name, spec, tier, basis, flags, Statuses.NotSupported, [], "no conformance case is linked to this feature", null);

    /// <summary>Tier lookup over priority.json; anything not listed there is P3 and says so in <c>tierBasis</c>.</summary>
    private sealed class PriorityTiers
    {
        private const string Unlisted = "not listed in priority.json (default P3)";
        private readonly Dictionary<string, (string Tier, int Rank)> _properties = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _elements = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _selectors = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _atRules = new(StringComparer.Ordinal);
        private string? _combinatorTier;

        public PriorityTiers(JsonElement root)
        {
            foreach (JsonElement p in root.GetProperty("css_properties").EnumerateArray())
            {
                _properties[p.GetProperty("name").GetString()!] = (p.GetProperty("tier").GetString()!, p.GetProperty("rank").GetInt32());
            }

            foreach ((string tier, string entry) in Lists(root.GetProperty("html_elements").GetProperty("tiers")))
            {
                Keep(_elements, entry, tier);
            }

            foreach ((string tier, string entry) in Lists(root.GetProperty("selectors").GetProperty("tiers")))
            {
                if (entry.StartsWith("combinators", StringComparison.Ordinal))
                {
                    _combinatorTier = BestOf(_combinatorTier, tier);
                }
                else
                {
                    Keep(_selectors, entry, tier);
                }
            }

            foreach ((string tier, string entry) in Lists(root.GetProperty("at_rules_and_queries").GetProperty("tiers")))
            {
                Match m = AtRuleName().Match(entry);
                if (m.Success)
                {
                    Keep(_atRules, m.Value, tier);
                }
            }
        }

        public (string, string) ForElement(string name) =>
            _elements.TryGetValue(name, out string? t) ? (t, $"priority.json html_elements.tiers.{t}") : ("P3", Unlisted);

        public (string, string) ForProperty(string name, string? alias)
        {
            foreach (string candidate in new[] { name, name.TrimStart('-'), alias ?? string.Empty, (alias ?? string.Empty).TrimStart('-') })
            {
                if (candidate.Length > 0 && _properties.TryGetValue(candidate, out (string Tier, int Rank) v))
                {
                    return (v.Tier, $"priority.json css_properties rank {v.Rank} ({candidate})");
                }
            }

            return ("P3", Unlisted);
        }

        public (string, string) ForSelector(string name) =>
            _selectors.TryGetValue(name, out string? t) ? (t, $"priority.json selectors.tiers.{t}") : ("P3", Unlisted);

        public (string, string) ForCombinator() =>
            _combinatorTier is { } t ? (t, $"priority.json selectors.tiers.{t} (combinators)") : ("P3", Unlisted);

        public (string, string) ForAtRule(string name) =>
            _atRules.TryGetValue(name, out string? t) ? (t, $"priority.json at_rules_and_queries.tiers.{t}") : ("P3", Unlisted);

        private static IEnumerable<(string Tier, string Entry)> Lists(JsonElement tiers)
        {
            foreach (JsonProperty t in tiers.EnumerateObject())
            {
                if (t.Value.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (JsonElement e in t.Value.EnumerateArray())
                {
                    if (e.ValueKind == JsonValueKind.String)
                    {
                        yield return (t.Name, e.GetString()!);
                    }
                }
            }
        }

        private static void Keep(Dictionary<string, string> map, string key, string tier) =>
            map[key] = map.TryGetValue(key, out string? existing) ? BestOf(existing, tier)! : tier;

        private static string? BestOf(string? a, string b) =>
            a is null || Array.IndexOf(TierOrder, b) < Array.IndexOf(TierOrder, a) ? b : a;
    }

    [GeneratedRegex("^@[a-z-]+")]
    private static partial Regex AtRuleName();
}
