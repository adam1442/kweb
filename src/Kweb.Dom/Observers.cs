namespace Kweb.Dom;

/// <summary>Kinds of mutation records.</summary>
public enum DomMutationKind
{
    /// <summary>A child was added or removed.</summary>
    ChildList,

    /// <summary>An attribute changed.</summary>
    Attributes,

    /// <summary>Text, comment or processing-instruction data changed.</summary>
    CharacterData,

    /// <summary>Element state flags changed.</summary>
    State,
}

/// <summary>One mutation.</summary>
/// <param name="Kind">The kind.</param>
/// <param name="Target">The parent (child list) or the changed node.</param>
public sealed record DomMutation(DomMutationKind Kind, Node Target)
{
    /// <summary>The inserted node.</summary>
    public Node? AddedNode { get; init; }

    /// <summary>The removed node.</summary>
    public Node? RemovedNode { get; init; }

    /// <summary>Sibling before the added or removed node.</summary>
    public Node? PreviousSibling { get; init; }

    /// <summary>Sibling after the added or removed node.</summary>
    public Node? NextSibling { get; init; }

    /// <summary>The attribute name.</summary>
    public string? AttributeName { get; init; }

    /// <summary>The previous attribute value or character data.</summary>
    public string? OldValue { get; init; }

    /// <summary>The previous state flags.</summary>
    public ElementState OldState { get; init; }
}

/// <summary>Engine-internal mutation observer with batched delivery.</summary>
public interface IDomObserver
{
    /// <summary>Receives the mutations queued since the last flush, in order.</summary>
    /// <param name="mutations">The batch.</param>
    void OnMutations(IReadOnlyList<DomMutation> mutations);
}
