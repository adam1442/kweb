using System.Text;

namespace Kweb.Dom.Tests;

internal sealed class RandomDom(int seed, bool allowHas = true)
{
    private static readonly string[] Tags = ["div", "span", "p", "a", "li", "input", "fieldset", "legend"];
    private static readonly string[] Classes = ["a", "b", "c"];
    private static readonly string[] Ids = ["x", "y", "z"];
    private static readonly string[] Values = ["v", "V", "v-w", "w v", ""];
    private readonly Random _random = new(seed);

    public int Next(int n) => _random.Next(n);

    public T Pick<T>(IReadOnlyList<T> items) => items[_random.Next(items.Count)];

    public Document Tree(int size)
    {
        var document = new Document();
        var elements = new List<Element> { document.AppendChild(document.CreateElement("div")) };
        while (elements.Count < size)
        {
            Element parent = Pick(elements);
            Element child = parent.AppendChild(document.CreateElement(Pick(Tags)));
            for (int i = Next(4); i > 0; i--)
            {
                Decorate(child);
            }

            if (Next(6) == 0)
            {
                parent.AppendChild(document.CreateTextNode(Next(2) == 0 ? " " : "t"));
            }

            elements.Add(child);
        }

        return document;
    }

    public void Decorate(Element e)
    {
        switch (Next(8))
        {
            case 0:
                e.ClassList.Toggle(Pick(Classes));
                break;
            case 1:
                e.Id = Pick(Ids);
                break;
            case 2:
                e.SetAttribute("data-k", Pick(Values));
                break;
            case 3:
                e.ToggleAttribute("disabled");
                break;
            case 4:
                e.ToggleAttribute("href");
                break;
            case 5:
                e.SetAttribute("lang", Pick<string>(["en", "en-GB", "fa"]));
                break;
            case 6:
                e.SetAttribute("type", Pick<string>(["text", "checkbox"]));
                break;
            default:
                e.ToggleAttribute("checked");
                break;
        }
    }

    public string Selector() => Complex(2, allowHas);

    private string Complex(int depth, bool has)
    {
        var sb = new StringBuilder(Compound(depth, has));
        for (int i = Next(3); i > 0; i--)
        {
            sb.Append(Pick<string>([" ", " > ", " + ", " ~ "])).Append(Compound(depth, has));
        }

        return sb.ToString();
    }

    private string Compound(int depth, bool has)
    {
        var sb = new StringBuilder();
        if (Next(2) == 0)
        {
            sb.Append(Next(8) == 0 ? "*" : Pick(Tags));
        }

        for (int i = Next(2) + (sb.Length == 0 ? 1 : 0); i > 0; i--)
        {
            sb.Append(Simple(depth, has));
        }

        return sb.ToString();
    }

    private string List(int depth, bool has) => Next(3) == 0 ? Complex(depth, has) + ", " + Complex(depth, has) : Complex(depth, has);

    private string AnPlusB() => Pick<string>(["odd", "even", "1", "2", "n+2", "-n+3", "3n", "2n-1", "0n+0", "-2n-1"]);

    private string Simple(int depth, bool has)
    {
        int kind = Next(depth > 0 ? 14 : 9);
        return kind switch
        {
            0 or 1 => "." + Pick(Classes),
            2 => "#" + Pick(Ids),
            3 => Pick<string>(["[data-k]", "[data-k=v]", "[data-k='V' i]", "[data-k^=v]", "[data-k$=w]", "[data-k*='-']", "[data-k|=v]", "[data-k~=w]", "[type=CHECKBOX]"]),
            4 => Pick<string>([":first-child", ":last-child", ":only-child"]),
            5 => Pick<string>([":first-of-type", ":last-of-type", ":only-of-type"]),
            6 => Pick<string>([":empty", ":root", ":link", ":checked", ":disabled", ":enabled", ":lang(en)", ":hover", ":focus", ":focus-within"]),
            7 => Pick<string>([":nth-child(", ":nth-last-child(", ":nth-of-type(", ":nth-last-of-type("]) + AnPlusB() + ")",
            8 => "." + Pick(Classes),
            9 => Pick<string>([":is(", ":where("]) + List(depth - 1, has) + ")",
            10 => ":not(" + List(depth - 1, has) + ")",
            11 => Pick<string>([":nth-child(", ":nth-last-child("]) + AnPlusB() + " of " + List(depth - 1, has) + ")",
            _ => has ? ":has(" + Pick<string>(["", "> ", "+ ", "~ "]) + Complex(depth - 1, false) + ")" : "." + Pick(Classes),
        };
    }
}
