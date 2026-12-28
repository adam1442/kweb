using System.Collections.Frozen;

namespace Kweb.Style;

/// <summary>One CSS property as listed by w3c/webref, with the Chromium overrides of ADR-0024.</summary>
public sealed class PropertyDefinition
{
    internal PropertyDefinition(string name, string? syntax, string? initial, bool inherited, bool supported, string[]? longhands, string? appliesTo, string? percentages, string? computedValue, string? animationType, string? logicalGroup, string? legacyAliasOf)
    {
        Name = name;
        Syntax = syntax;
        Initial = initial;
        Inherited = inherited;
        Supported = supported;
        Longhands = longhands ?? [];
        AppliesTo = appliesTo;
        Percentages = percentages;
        ComputedValueRule = computedValue;
        AnimationType = animationType;
        LogicalGroup = logicalGroup;
        LegacyAliasOf = legacyAliasOf;
    }

    /// <summary>Property name.</summary>
    public string Name { get; }

    /// <summary>Value definition syntax (css-values-4 notation).</summary>
    public string? Syntax { get; }

    /// <summary>Initial value text.</summary>
    public string? Initial { get; }

    /// <summary>Whether the property is inherited.</summary>
    public bool Inherited { get; }

    /// <summary>False: the property is registered but ignored with a diagnostic.</summary>
    public bool Supported { get; }

    /// <summary>Longhands of a shorthand; empty for longhands.</summary>
    public IReadOnlyList<string> Longhands { get; }

    /// <summary>"Applies to" prose.</summary>
    public string? AppliesTo { get; }

    /// <summary>"Percentages" prose.</summary>
    public string? Percentages { get; }

    /// <summary>"Computed value" prose.</summary>
    public string? ComputedValueRule { get; }

    /// <summary>"Animation type" prose.</summary>
    public string? AnimationType { get; }

    /// <summary>Logical property group (css-logical).</summary>
    public string? LogicalGroup { get; }

    /// <summary>Target of a legacy alias.</summary>
    public string? LegacyAliasOf { get; }

    /// <summary>True for shorthands.</summary>
    public bool IsShorthand => Longhands.Count > 0 || Name == "all";

    /// <summary>Position among supported longhands of the same inheritance group, or -1.</summary>
    internal int Slot { get; set; } = -1;
}

/// <summary>All CSS properties kweb knows.</summary>
public static class PropertyRegistry
{
    private static readonly PropertyDefinition[] Definitions = GeneratedProperties.Create();
    private static readonly FrozenDictionary<string, PropertyDefinition> ByName = Definitions.ToFrozenDictionary(d => d.Name, StringComparer.Ordinal);

    /// <summary>Supported longhands that are inherited, in slot order.</summary>
    internal static readonly PropertyDefinition[] InheritedSlots = Slots(true);

    /// <summary>Supported longhands that are not inherited, in slot order.</summary>
    internal static readonly PropertyDefinition[] ResetSlots = Slots(false);

    /// <summary>Version of the webref data the registry was generated from.</summary>
    public static string DataVersion => GeneratedProperties.WebrefVersion;

    /// <summary>Every property, sorted by name.</summary>
    public static IReadOnlyList<PropertyDefinition> All => Definitions;

    /// <summary>Looks up a property by lower-case name, following legacy aliases.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The definition or null.</returns>
    public static PropertyDefinition? Find(string name)
    {
        if (!ByName.TryGetValue(name, out PropertyDefinition? d))
        {
            return null;
        }

        return d.LegacyAliasOf is { } alias && ByName.TryGetValue(alias, out PropertyDefinition? target) ? target : d;
    }

    private static PropertyDefinition[] Slots(bool inherited)
    {
        PropertyDefinition[] slots = [.. Definitions.Where(d => d.Supported && !d.IsShorthand && d.LegacyAliasOf is null && d.Inherited == inherited)];
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i].Slot = i;
        }

        return slots;
    }
}
