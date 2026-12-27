using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Text;

namespace Kweb.Syntax.Html;

internal sealed class HtmlNode
{
    public HtmlNode(HtmlSyntaxKind kind) => Kind = kind;

    public HtmlSyntaxKind Kind { get; }

    public string Name = string.Empty;
    public HtmlNamespace Namespace;
    public List<HtmlAttributeToken>? Attributes;
    public HtmlNode? Parent;
    public List<HtmlNode>? Children;
    public StringBuilder? Text;
    public string? TextValue;
    public string Data = string.Empty;
    public string? PublicId;
    public string? SystemId;
    public bool ForceQuirks;
    public TextSpan StartTagSpan;
    public TextSpan NameSpan;
    public TextSpan? EndTagSpan;
    public TextSpan LeafSpan;
    public bool Implied;
    public bool SelfClosingSyntax;
    public HtmlToken? StartToken;
    public HtmlSyntaxNode? Frozen;

    public bool IsElement => Kind == HtmlSyntaxKind.Element;

    public bool IsHtml(string name) => Kind == HtmlSyntaxKind.Element && Namespace == HtmlNamespace.Html && string.Equals(Name, name, StringComparison.Ordinal);

    public void Append(HtmlNode child)
    {
        child.Parent = this;
        (Children ??= []).Add(child);
    }

    public void InsertBefore(HtmlNode child, HtmlNode? reference)
    {
        child.Parent = this;
        Children ??= [];
        if (reference is null)
        {
            Children.Add(child);
            return;
        }

        int index = Children.LastIndexOf(reference);
        if (index < 0)
        {
            Children.Add(child);
        }
        else
        {
            Children.Insert(index, child);
        }
    }

    public void Detach()
    {
        if (Parent?.Children is { } siblings)
        {
            int index = siblings.LastIndexOf(this);
            if (index >= 0)
            {
                siblings.RemoveAt(index);
            }
        }

        Parent = null;
    }

    public bool HasElementChild()
    {
        if (Children is null)
        {
            return false;
        }

        foreach (HtmlNode c in Children)
        {
            if (c.IsElement)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Converts a mutable tree to the immutable syntax tree without recursion (safe for arbitrarily deep input).</summary>
    public static HtmlDocumentSyntax Freeze(HtmlNode root, int sourceLength, HtmlQuirksMode quirks, bool isFragment)
    {
        var order = new List<HtmlNode>();
        var pending = new Stack<HtmlNode>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            HtmlNode n = pending.Pop();
            order.Add(n);
            if (n.Children is { } children)
            {
                foreach (HtmlNode c in children)
                {
                    pending.Push(c);
                }
            }
        }

        for (int i = order.Count - 1; i >= 1; i--)
        {
            order[i].FreezeOne();
        }

        ImmutableArray<HtmlSyntaxNode> top = FrozenChildren(root);
        return new HtmlDocumentSyntax(new TextSpan(0, sourceLength), top, quirks, isFragment);
    }

    private static ImmutableArray<HtmlSyntaxNode> FrozenChildren(HtmlNode node)
    {
        if (node.Children is not { Count: > 0 } children)
        {
            return ImmutableArray<HtmlSyntaxNode>.Empty;
        }

        var array = new HtmlSyntaxNode[children.Count];
        for (int i = 0; i < array.Length; i++)
        {
            array[i] = children[i].Frozen!;
        }

        return ImmutableCollectionsMarshal.AsImmutableArray(array);
    }

    private void FreezeOne()
    {
        switch (Kind)
        {
            case HtmlSyntaxKind.Text:
                Frozen = new TextSyntax(LeafSpan, Text?.ToString() ?? TextValue ?? string.Empty, Implied);
                break;
            case HtmlSyntaxKind.Comment:
                Frozen = new CommentSyntax(LeafSpan, Data);
                break;
            case HtmlSyntaxKind.ProcessingInstruction:
                Frozen = new ProcessingInstructionSyntax(LeafSpan, Name, Data);
                break;
            case HtmlSyntaxKind.Doctype:
                Frozen = new DoctypeSyntax(LeafSpan, Name, PublicId, SystemId, ForceQuirks);
                break;
            default:
                FreezeElement();
                break;
        }
    }

    private void FreezeElement()
    {
        ImmutableArray<HtmlSyntaxNode> children = FrozenChildren(this);
        int start = StartTagSpan.Start;
        int end = StartTagSpan.End;
        if (EndTagSpan is { } e)
        {
            start = Math.Min(start, e.Start);
            end = Math.Max(end, e.End);
        }

        foreach (HtmlSyntaxNode child in children)
        {
            start = Math.Min(start, child.Span.Start);
            end = Math.Max(end, child.Span.End);
        }

        ImmutableArray<AttributeSyntax> attributes = ImmutableArray<AttributeSyntax>.Empty;
        if (Attributes is { Count: > 0 } list)
        {
            var array = new AttributeSyntax[list.Count];
            for (int i = 0; i < array.Length; i++)
            {
                HtmlAttributeToken a = list[i];
                array[i] = new AttributeSyntax(a.Name, a.Prefix, a.Namespace, a.Value, a.NameSpan, a.ValueSpan, a.Span);
            }

            attributes = ImmutableCollectionsMarshal.AsImmutableArray(array);
        }

        Frozen = new ElementSyntax(
            TextSpan.FromBounds(start, end),
            Implied,
            Name,
            Namespace,
            NameSpan,
            attributes,
            StartTagSpan,
            EndTagSpan,
            SelfClosingSyntax,
            children);
    }
}
