namespace Kweb.Dom.Selectors;

/// <summary>A counting Bloom filter of the ids, classes and tag names of the ancestors during a tree walk.</summary>
public sealed class AncestorFilter
{
    private const int Size = 4096;
    private readonly ushort[] _counts = new ushort[Size];
    private readonly Stack<uint[]> _stack = new();

    /// <summary>Adds an element before visiting its children.</summary>
    /// <param name="element">The element.</param>
    public void Push(Element element)
    {
        ArgumentNullException.ThrowIfNull(element);
        var hashes = new uint[1 + element.Classes.Length + (element.IdValue is null ? 0 : 1)];
        int i = 0;
        hashes[i++] = Hash('<', element.LocalName);
        foreach (string c in element.Classes)
        {
            hashes[i++] = Hash('.', c);
        }

        if (element.IdValue is { } id)
        {
            hashes[i] = Hash('#', id);
        }

        foreach (uint h in hashes)
        {
            Update(h, 1);
        }

        _stack.Push(hashes);
    }

    /// <summary>Removes the element pushed last.</summary>
    public void Pop()
    {
        foreach (uint h in _stack.Pop())
        {
            Update(h, -1);
        }
    }

    // Case is folded so that quirks-mode and HTML type matching never produce false negatives.
    internal static uint Hash(char kind, string value)
    {
        uint hash = (2166136261u ^ kind) * 16777619u;
        foreach (char c in value)
        {
            hash = (hash ^ char.ToLowerInvariant(c)) * 16777619u;
        }

        return hash;
    }

    internal bool MayContainAll(uint[] hashes)
    {
        foreach (uint h in hashes)
        {
            if (_counts[h % Size] == 0 || _counts[(h >> 16) % Size] == 0)
            {
                return false;
            }
        }

        return true;
    }

    private void Update(uint h, int delta)
    {
        _counts[h % Size] = (ushort)(_counts[h % Size] + delta);
        _counts[(h >> 16) % Size] = (ushort)(_counts[(h >> 16) % Size] + delta);
    }
}
