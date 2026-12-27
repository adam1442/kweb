using System.Text.Json;

namespace Kweb.Matrix.Tests;

public class ImportTests
{
    private static readonly MatrixPaths Paths = MatrixPaths.ForRoot(Repo.Root);
    private static readonly string[] Tiers = ["P0", "P1", "P2", "P3", "not-supported-v1"];

    private static int Count(string file, string array, Func<JsonElement, bool>? where = null)
    {
        using JsonDocument d = JsonDocument.Parse(File.ReadAllText(Path.Combine(Paths.Snapshot, file)));
        return d.RootElement.GetProperty(array).EnumerateArray().Count(e => where?.Invoke(e) ?? true);
    }

    private static string Name(JsonElement e) => e.GetProperty("name").GetString()!;

    [Fact]
    public void Row_counts_match_the_webref_snapshot_independently_counted()
    {
        FeaturesFile f = WebrefImporter.Import(Paths.Snapshot, Paths.Priority);

        using JsonDocument ruby = JsonDocument.Parse(File.ReadAllText(Path.Combine(Paths.Snapshot, "elements", "html-ruby-extensions.json")));
        using JsonDocument html = JsonDocument.Parse(File.ReadAllText(Path.Combine(Paths.Snapshot, "elements", "html.json")));
        var names = html.RootElement.GetProperty("elements").EnumerateArray().Select(Name).ToHashSet(StringComparer.Ordinal);
        names.UnionWith(ruby.RootElement.GetProperty("elements").EnumerateArray().Select(Name));

        Assert.Equal(names.Count, f.Counts[FeatureKinds.HtmlElement]);
        Assert.Equal(Count("css.json", "properties"), f.Counts[FeatureKinds.CssProperty]);
        Assert.Equal(Count("css.json", "selectors", e => Name(e).StartsWith("::", StringComparison.Ordinal)), f.Counts[FeatureKinds.PseudoElement]);
        Assert.Equal(Count("css.json", "selectors", e => Name(e)[0] == ':' && !Name(e).StartsWith("::", StringComparison.Ordinal)), f.Counts[FeatureKinds.PseudoClass]);
        Assert.Equal(Count("css.json", "selectors", e => Name(e)[0] != ':'), f.Counts[FeatureKinds.Combinator]);
        Assert.Equal(Count("css.json", "atrules"), f.Counts[FeatureKinds.AtRule]);
        Assert.Equal(f.Features.Count, f.Counts.Values.Sum());
    }

    [Fact]
    public void The_committed_features_file_has_the_snapshot_counts()
    {
        FeaturesFile disk = FeaturesFile.Parse(File.ReadAllText(Paths.Features));
        FeaturesFile fresh = WebrefImporter.Import(Paths.Snapshot, Paths.Priority);
        Assert.Equal(fresh.Counts.OrderBy(c => c.Key), disk.Counts.OrderBy(c => c.Key));
        Assert.Equal(fresh.Features.Select(r => r.Id), disk.Features.Select(r => r.Id));
        Assert.True(disk.Counts[FeatureKinds.CssProperty] >= 800, "all CSS properties of webref are listed");
        Assert.True(disk.Counts[FeatureKinds.HtmlElement] >= 100, "all HTML elements of webref are listed");
    }

    [Fact]
    public void Every_row_has_a_tier_a_basis_and_starts_not_supported()
    {
        FeaturesFile f = WebrefImporter.Import(Paths.Snapshot, Paths.Priority);
        Assert.All(f.Features, r =>
        {
            Assert.Contains(r.Tier, Tiers);
            Assert.False(string.IsNullOrWhiteSpace(r.TierBasis));
            Assert.Equal(Statuses.NotSupported, r.Status);
            Assert.Empty(r.Tests);
        });
        Assert.Equal(f.Features.Count, f.Features.Select(r => r.Id).Distinct(StringComparer.Ordinal).Count());
    }

    [Theory]
    [InlineData("css:display", "P0")]
    [InlineData("css:width", "P0")]
    [InlineData("html:div", "P0")]
    [InlineData("html:canvas", "not-supported-v1")]
    [InlineData("html:marquee", "P3")]
    [InlineData("css-pseudo-class:hover", "P0")]
    [InlineData("css-pseudo-element:before", "P1")]
    [InlineData("css-combinator:>", "P0")]
    [InlineData("css-at-rule:media", "P0")]
    public void Tiers_come_from_priority_json(string id, string tier)
    {
        FeaturesFile f = WebrefImporter.Import(Paths.Snapshot, Paths.Priority);
        Assert.Equal(tier, f.Features.Single(r => r.Id == id).Tier);
    }
}
