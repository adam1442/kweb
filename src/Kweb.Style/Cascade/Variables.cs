using System.Collections.Immutable;
using System.Text;
using Kweb.Syntax.Css;

namespace Kweb.Style;

/// <summary>A registered custom property (<c>@property</c>).</summary>
/// <param name="Name">The <c>--name</c>.</param>
/// <param name="Syntax">Syntax string, <c>*</c> for any.</param>
/// <param name="Inherits">Inheritance flag.</param>
/// <param name="InitialValue">Initial value; required unless the syntax is <c>*</c>.</param>
public sealed record CustomPropertyRegistration(string Name, string Syntax, bool Inherits, string? InitialValue)
{
    internal CssValue? Parse(ImmutableArray<CssComponentValue> tokens) => ValueParser.ParseSyntax(Syntax.Trim(), tokens);

    internal bool IsUniversal => Syntax.Trim() == "*";

    /// <summary>The rules of css-properties-values-api-1 §2.</summary>
    internal bool IsValid()
    {
        if (!Name.StartsWith("--", StringComparison.Ordinal))
        {
            return false;
        }

        if (IsUniversal)
        {
            return true;
        }

        try
        {
            if (InitialValue is null)
            {
                return false;
            }

            ImmutableArray<CssComponentValue> tokens = Shorthands.Tokens(InitialValue);

            // The initial value must be computationally independent: no font-relative units.
            return !Declarations.HasSubstitution(tokens) && Parse(tokens) is { } v && !FontRelative(tokens) && v.Text.Length > 0;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static bool FontRelative(ImmutableArray<CssComponentValue> tokens) => tokens.Any(x => x switch
    {
        CssToken { Kind: CssTokenKind.Dimension } d => d.Value.ToLowerInvariant() is "em" or "rem" or "ex" or "rex" or "ch" or "rch" or "cap" or "rcap" or "ic" or "ric" or "lh" or "rlh",
        CssFunction f => FontRelative(f.Value),
        _ => false,
    });
}

/// <summary><c>var()</c> and <c>env()</c> substitution (css-variables-1 §3, css-env-1).</summary>
internal static class Variables
{
    // Guards against exponential expansion ("billion laughs").
    public const int MaxLength = 65536;

    /// <summary>Substitutes; null means guaranteed-invalid.</summary>
    public static string? Substitute(ImmutableArray<CssComponentValue> tokens, Func<string, string?> lookup, IReadOnlyDictionary<string, string> environment)
    {
        var b = new StringBuilder();
        return Write(b, tokens, lookup, environment, 0) ? b.ToString() : null;
    }

    private static bool Write(StringBuilder b, ImmutableArray<CssComponentValue> tokens, Func<string, string?> lookup, IReadOnlyDictionary<string, string> env, int depth)
    {
        if (depth > 64)
        {
            return false;
        }

        foreach (CssComponentValue x in tokens)
        {
            if (x is CssFunction f && (f.Name.Equals("var", StringComparison.OrdinalIgnoreCase) || f.Name.Equals("env", StringComparison.OrdinalIgnoreCase)))
            {
                int comma = -1;
                for (int i = 0; i < f.Value.Length && comma < 0; i++)
                {
                    comma = f.Value[i] is CssToken { Kind: CssTokenKind.Comma } ? i : -1;
                }

                ImmutableArray<CssComponentValue> head = GrammarMatcher.Significant(comma < 0 ? f.Value : f.Value[..comma]);
                bool isVar = f.Name.Equals("var", StringComparison.OrdinalIgnoreCase);
                if (head.IsEmpty || head[0] is not CssToken { Kind: CssTokenKind.Ident } name || (isVar && (head.Length != 1 || !name.Value.StartsWith("--", StringComparison.Ordinal))))
                {
                    return false;
                }

                string? value = isVar ? lookup(name.Value) : env.GetValueOrDefault(name.Value);
                b.Append("/**/");
                if (value is not null)
                {
                    b.Append(value);
                }
                else if (comma < 0 || !Write(b, f.Value[(comma + 1)..], lookup, env, depth + 1))
                {
                    return false;
                }

                b.Append("/**/");
            }
            else if (x is CssFunction fn && Declarations.HasSubstitution(fn.Value))
            {
                b.Append(CssFormat.Ident(fn.Name)).Append('(');
                if (!Write(b, fn.Value, lookup, env, depth + 1))
                {
                    return false;
                }

                b.Append(')');
            }
            else if (x is CssSimpleBlock block && Declarations.HasSubstitution(block.Value))
            {
                (char open, char close) = block.Opener switch { CssTokenKind.LeftBrace => ('{', '}'), CssTokenKind.LeftBracket => ('[', ']'), _ => ('(', ')') };
                b.Append(open);
                if (!Write(b, block.Value, lookup, env, depth + 1))
                {
                    return false;
                }

                b.Append(close);
            }
            else
            {
                b.Append(CssSerializer.SerializeValues([x]));
            }

            if (b.Length > MaxLength)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>All custom properties referenced, including inside fallbacks.</summary>
    public static IEnumerable<string> References(ImmutableArray<CssComponentValue> tokens)
    {
        foreach (CssComponentValue x in tokens)
        {
            if (x is CssFunction f)
            {
                if (f.Name.Equals("var", StringComparison.OrdinalIgnoreCase)
                    && f.Value.FirstOrDefault(t => t is not CssToken { Kind: CssTokenKind.Whitespace }) is CssToken { Kind: CssTokenKind.Ident } name)
                {
                    yield return name.Value;
                }

                foreach (string r in References(f.Value))
                {
                    yield return r;
                }
            }
            else if (x is CssSimpleBlock b)
            {
                foreach (string r in References(b.Value))
                {
                    yield return r;
                }
            }
        }
    }

    /// <summary>Names that take part in a dependency cycle (Tarjan).</summary>
    public static HashSet<string> Cyclic(IReadOnlyDictionary<string, ImmutableArray<CssComponentValue>> declared)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        var low = new Dictionary<string, int>(StringComparer.Ordinal);
        var stack = new List<string>();
        var onStack = new HashSet<string>(StringComparer.Ordinal);
        var work = new Stack<(string Name, IEnumerator<string> Next)>();

        void Enter(string n)
        {
            index[n] = low[n] = index.Count;
            stack.Add(n);
            onStack.Add(n);
            work.Push((n, References(declared[n]).Where(declared.ContainsKey).ToList().GetEnumerator()));
        }

        foreach (string root in declared.Keys)
        {
            if (index.ContainsKey(root))
            {
                continue;
            }

            Enter(root);
            while (work.Count > 0)
            {
                (string name, IEnumerator<string> next) = work.Peek();
                if (next.MoveNext())
                {
                    string m = next.Current;
                    if (m == name)
                    {
                        result.Add(name);
                    }

                    if (!index.TryGetValue(m, out int i))
                    {
                        Enter(m);
                    }
                    else if (onStack.Contains(m))
                    {
                        low[name] = Math.Min(low[name], i);
                    }

                    continue;
                }

                work.Pop();
                if (work.Count > 0)
                {
                    low[work.Peek().Name] = Math.Min(low[work.Peek().Name], low[name]);
                }

                if (low[name] == index[name])
                {
                    int at = stack.LastIndexOf(name);
                    for (int k = at; k < stack.Count; k++)
                    {
                        onStack.Remove(stack[k]);
                        if (stack.Count - at > 1)
                        {
                            result.Add(stack[k]);
                        }
                    }

                    stack.RemoveRange(at, stack.Count - at);
                }
            }
        }

        return result;
    }
}
