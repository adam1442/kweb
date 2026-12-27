using System.Text;

namespace Kweb.Syntax.Css;

/// <summary>Determining the encoding of a style sheet byte stream (CSS Syntax §3, "The input byte stream") and decoding it.</summary>
public static class CssEncoding
{
    private static readonly Dictionary<string, string> Labels = BuildLabels();

    /// <summary>Decodes <paramref name="bytes"/>; returns the text and the WHATWG name of the encoding that was used.</summary>
    public static (string Text, string EncodingName) Decode(ReadOnlySpan<byte> bytes, string? protocolEncoding = null, string? environmentEncoding = null)
    {
        string? name = null;
        int skip = 0;
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            name = "utf-8";
            skip = 3;
        }
        else if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            name = "utf-16le";
            skip = 2;
        }
        else if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            name = "utf-16be";
            skip = 2;
        }

        name ??= Lookup(protocolEncoding) ?? CharsetRuleEncoding(bytes) ?? Lookup(environmentEncoding) ?? "utf-8";
        return (GetEncoding(name).GetString(bytes[skip..]), name);
    }

    private static string? CharsetRuleEncoding(ReadOnlySpan<byte> bytes)
    {
        ReadOnlySpan<byte> prefix = "@charset \""u8;
        if (!bytes.StartsWith(prefix))
        {
            return null;
        }

        int i = prefix.Length;
        int end = bytes[i..].IndexOf((byte)'"');
        if (end < 0 || i + end + 1 >= bytes.Length || bytes[i + end + 1] != (byte)';')
        {
            return null;
        }

        string? name = Lookup(Encoding.Latin1.GetString(bytes.Slice(i, end)));
        return name is "utf-16le" or "utf-16be" ? "utf-8" : name;
    }

    private static string? Lookup(string? label)
    {
        if (label is null)
        {
            return null;
        }

        return Labels.GetValueOrDefault(CssAscii.Lower(label.Trim(' ', '\t', '\n', '\f', '\r')));
    }

    private static Encoding GetEncoding(string name)
    {
        switch (name)
        {
            case "utf-8":
                return new UTF8Encoding(false, false);
            case "utf-16le":
                return new UnicodeEncoding(false, false, false);
            case "utf-16be":
                return new UnicodeEncoding(true, false, false);
            default:
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                return Encoding.GetEncoding(name, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
        }
    }

    private static Dictionary<string, string> BuildLabels()
    {
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        void Add(string name, params string[] labels)
        {
            d[name] = name;
            foreach (string l in labels)
            {
                d[l] = name;
            }
        }

        Add("utf-8", "utf8", "unicode-1-1-utf-8", "unicode11utf8", "unicode20utf8", "x-unicode20utf8");
        Add("utf-16le", "utf-16", "ucs-2", "unicode", "csunicode", "iso-10646-ucs-2", "unicodefeff");
        Add("utf-16be", "unicodefffe");
        Add("windows-1252", "ascii", "us-ascii", "latin1", "iso-8859-1", "iso8859-1", "iso_8859-1", "l1", "cp1252", "x-cp1252", "ansi_x3.4-1968");
        Add("iso-8859-2", "iso8859-2", "iso_8859-2", "latin2", "l2", "csisolatin2");
        Add("iso-8859-3", "iso8859-3", "iso_8859-3", "latin3", "l3");
        Add("iso-8859-4", "iso8859-4", "iso_8859-4", "latin4", "l4");
        Add("iso-8859-5", "iso8859-5", "iso_8859-5", "cyrillic", "csisolatincyrillic");
        Add("iso-8859-6", "iso8859-6", "iso_8859-6", "arabic", "asmo-708");
        Add("iso-8859-7", "iso8859-7", "iso_8859-7", "greek", "greek8");
        Add("iso-8859-8", "iso8859-8", "iso_8859-8", "hebrew", "visual");
        Add("iso-8859-9", "windows-1254", "iso8859-9", "latin5", "l5");
        Add("iso-8859-15", "iso8859-15", "latin9", "l9");
        Add("koi8-r", "koi8", "koi", "cskoi8r");
        Add("koi8-u");
        Add("ibm866", "cp866", "866", "csibm866");
        foreach (int cp in new[] { 1250, 1251, 1253, 1255, 1256, 1257, 1258 })
        {
            Add("windows-" + cp, "cp" + cp, "x-cp" + cp);
        }

        d["windows-1254"] = "windows-1254";
        d["iso-8859-9"] = "windows-1254";
        d["latin5"] = "windows-1254";
        d["l5"] = "windows-1254";
        d["iso8859-9"] = "windows-1254";
        return d;
    }
}
