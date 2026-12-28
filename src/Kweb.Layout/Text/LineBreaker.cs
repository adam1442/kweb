using System.Buffers.Binary;
using System.Text;

namespace Kweb.Layout.Text;

/// <summary>The <c>line-break</c> and <c>word-break</c> tailorings applied on top of UAX #14 (css-text-3 5).</summary>
/// <param name="IdeographicCj">CJ resolves to ID (<c>line-break: normal/loose</c>) instead of the UAX #14 default NS.</param>
/// <param name="BreakAll"><c>word-break: break-all</c>: letters and digits break like ideographs.</param>
/// <param name="KeepAll"><c>word-break: keep-all</c>: no breaks between letters of any script.</param>
/// <param name="Anywhere"><c>line-break: anywhere</c>: an opportunity before every typographic unit.</param>
public readonly record struct LineBreakOptions(bool IdeographicCj = false, bool BreakAll = false, bool KeepAll = false, bool Anywhere = false);

/// <summary>The Unicode line breaking algorithm, UAX #14 (Unicode 17.0).</summary>
public static class LineBreaker
{
    private enum C
    {
        AL, BK, CR, LF, NL, SP, ZW, ZWJ, CM, WJ, GL, BA, BB, B2, HY, HH, CB, CL, CP, EX, IN, NS, OP, QU, IS, NU, PO, PR, SY,
        AK, AP, AS, EB, EM, H2, H3, HL, ID, JL, JV, JT, RI, VF, VI, CJ,
        None,
    }

    private const int Pi = 64, Pf = 128, EastAsian = 256, PictUnassigned = 512;
    private static readonly (int[] Starts, ushort[] Values) Table = Load();

    private static (int[] Starts, ushort[] Values) Load()
    {
        byte[] data = Convert.FromBase64String(LineBreakData.Ranges);
        var starts = new int[data.Length / 6];
        var values = new ushort[starts.Length];
        for (int i = 0; i < starts.Length; i++)
        {
            starts[i] = (int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(i * 6));
            values[i] = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan((i * 6) + 4));
        }

        return (starts, values);
    }

    private static int Lookup(int codePoint)
    {
        int index = Array.BinarySearch(Table.Starts, codePoint);
        return Table.Values[index >= 0 ? index : ~index - 1];
    }

    // One unit after LB9/LB10: a character with the combining marks attached to it.
    private struct Unit
    {
        public C Class;
        public int Flags;
        public int CodePoint;
        public int Start;
        public bool EndsWithZwj;

        public readonly bool East => (Flags & EastAsian) != 0;
    }

    /// <summary>Finds the break opportunities of a text.</summary>
    /// <param name="text">The text.</param>
    /// <param name="options">Tailoring.</param>
    /// <returns>For each UTF-16 index i (0..length), whether a line may break before i. Index 0 is never set; the end is.</returns>
    public static bool[] Opportunities(ReadOnlySpan<char> text, LineBreakOptions? options = null)
    {
        LineBreakOptions o = options ?? new LineBreakOptions();
        var result = new bool[text.Length + 1];
        if (text.IsEmpty)
        {
            return result;
        }

        List<Unit> u = Units(text, o);
        int riRun = 0;
        for (int i = 1; i < u.Count; i++)
        {
            riRun = u[i - 1].Class == C.RI ? riRun + 1 : 0;
            bool allowed = Allowed(u, i, riRun);
            if (o.KeepAll && allowed && IsWordUnit(u[i - 1].Class) && IsWordUnit(u[i].Class))
            {
                allowed = false;
            }

            if (o.Anywhere)
            {
                allowed = u[i].Class is not (C.BK or C.CR or C.LF or C.NL);
            }

            result[u[i].Start] = allowed;
        }

        result[text.Length] = true;
        return result;
    }

    private static bool IsWordUnit(C c) => c is C.AL or C.NU or C.ID or C.HL or C.H2 or C.H3 or C.JL or C.JV or C.JT or C.AK or C.AS;

    private static List<Unit> Units(ReadOnlySpan<char> text, LineBreakOptions o)
    {
        var units = new List<Unit>(text.Length);
        int index = 0;
        while (index < text.Length)
        {
            Rune.DecodeFromUtf16(text[index..], out Rune rune, out int length);
            int value = Lookup(rune.Value);
            var c = (C)(value & 63);
            if (c == C.CJ)
            {
                c = o.IdeographicCj ? C.ID : C.NS;
            }

            if (o.BreakAll && c is C.AL or C.NU)
            {
                c = C.ID;
            }

            if (c is C.CM or C.ZWJ)
            {
                if (units.Count > 0 && units[^1].Class is not (C.BK or C.CR or C.LF or C.NL or C.SP or C.ZW))
                {
                    Unit previous = units[^1];
                    previous.EndsWithZwj = c == C.ZWJ;
                    units[^1] = previous;
                    index += length;
                    continue;
                }

                units.Add(new Unit { Class = C.AL, CodePoint = rune.Value, Start = index, EndsWithZwj = c == C.ZWJ });
            }
            else
            {
                units.Add(new Unit { Class = c, Flags = value, CodePoint = rune.Value, Start = index });
            }

            index += length;
        }

        return units;
    }

    private static bool Allowed(List<Unit> u, int i, int riRun)
    {
        Unit p = u[i - 1], n = u[i];
        C a = p.Class, b = n.Class;
        C b2 = i + 1 < u.Count ? u[i + 1].Class : C.None;
        C z = i >= 2 ? u[i - 2].Class : C.None;

        // The last character before a run of spaces ending at i-1.
        int s = i - 1;
        while (s >= 0 && u[s].Class == C.SP)
        {
            s--;
        }

        C ls = s >= 0 ? u[s].Class : C.None;

        if (a == C.BK) return true;                                            // LB4
        if (a == C.CR && b == C.LF) return false;                              // LB5
        if (a is C.CR or C.LF or C.NL) return true;
        if (b is C.BK or C.CR or C.LF or C.NL or C.SP or C.ZW) return false;   // LB6, LB7
        if (ls == C.ZW) return true;                                           // LB8
        if (p.EndsWithZwj) return false;                                       // LB8a
        if (a == C.WJ || b == C.WJ) return false;                              // LB11
        if (a == C.GL) return false;                                           // LB12
        if (b == C.GL && a is not (C.SP or C.BA or C.HY or C.HH)) return false; // LB12a
        if (b is C.CL or C.CP or C.EX or C.SY) return false;                   // LB13
        if (ls == C.OP) return false;                                          // LB14
        if (ls == C.QU && (u[s].Flags & Pi) != 0                               // LB15a
            && (s == 0 || u[s - 1].Class is C.BK or C.CR or C.LF or C.NL or C.OP or C.QU or C.GL or C.SP or C.ZW)) return false;
        if (b == C.QU && (n.Flags & Pf) != 0                                   // LB15b
            && b2 is C.None or C.SP or C.GL or C.WJ or C.CL or C.QU or C.CP or C.EX or C.IS or C.SY or C.BK or C.CR or C.LF or C.NL or C.ZW) return false;
        if (a == C.SP && b == C.IS && b2 == C.NU) return true;                 // LB15c
        if (b == C.IS) return false;                                           // LB15d
        if (ls is C.CL or C.CP && b == C.NS) return false;                     // LB16
        if (ls == C.B2 && b == C.B2) return false;                             // LB17
        if (a == C.SP) return true;                                            // LB18
        if (b == C.QU && (n.Flags & Pi) == 0) return false;                    // LB19
        if (a == C.QU && (p.Flags & Pf) == 0) return false;
        if (b == C.QU && (!p.East || i + 1 >= u.Count || !u[i + 1].East)) return false; // LB19a
        if (a == C.QU && (!n.East || i < 2 || !u[i - 2].East)) return false;
        if (a == C.CB || b == C.CB) return true;                               // LB20
        if (a is C.HY or C.HH && b is C.AL or C.HL                             // LB20a
            && z is C.None or C.BK or C.CR or C.LF or C.NL or C.SP or C.ZW or C.CB or C.GL) return false;
        if (b is C.BA or C.HH or C.HY or C.NS || a == C.BB) return false;      // LB21
        if (z == C.HL && a is C.HY or C.HH && b != C.HL) return false;         // LB21a
        if (a == C.SY && b == C.HL) return false;                              // LB21b
        if (b == C.IN) return false;                                           // LB22
        bool aAl = a is C.AL or C.HL, bAl = b is C.AL or C.HL;
        if ((aAl && b == C.NU) || (a == C.NU && bAl)) return false;            // LB23
        if (a == C.PR && b is C.ID or C.EB or C.EM) return false;              // LB23a
        if (a is C.ID or C.EB or C.EM && b == C.PO) return false;
        if ((a is C.PR or C.PO && bAl) || (aAl && b is C.PR or C.PO)) return false; // LB24

        // LB25
        if (b is C.PO or C.PR or C.NU)
        {
            int k = i - 1;
            if (b != C.NU && u[k].Class is C.CL or C.CP)
            {
                k--;
            }

            while (k >= 0 && u[k].Class is C.SY or C.IS)
            {
                k--;
            }

            if (k >= 0 && u[k].Class == C.NU) return false;
        }

        if (a is C.PO or C.PR && b == C.OP && (b2 == C.NU || (b2 == C.IS && i + 2 < u.Count && u[i + 2].Class == C.NU))) return false;
        if (a is C.PO or C.PR or C.HY or C.IS && b == C.NU) return false;

        if (a == C.JL && b is C.JL or C.JV or C.H2 or C.H3) return false;      // LB26
        if (a is C.JV or C.H2 && b is C.JV or C.JT) return false;
        if (a is C.JT or C.H3 && b == C.JT) return false;
        if (a is C.JL or C.JV or C.JT or C.H2 or C.H3 && b == C.PO) return false; // LB27
        if (a == C.PR && b is C.JL or C.JV or C.JT or C.H2 or C.H3) return false;
        if (aAl && bAl) return false;                                          // LB28

        bool aAk = a is C.AK or C.AS || p.CodePoint == 0x25CC;                 // LB28a
        bool bAk = b is C.AK or C.AS || n.CodePoint == 0x25CC;
        if (a == C.AP && bAk) return false;
        if (aAk && b is C.VF or C.VI) return false;
        if (a == C.VI && i >= 2 && (z is C.AK or C.AS || u[i - 2].CodePoint == 0x25CC) && (b == C.AK || n.CodePoint == 0x25CC)) return false;
        if (aAk && bAk && b2 == C.VF) return false;

        if (a == C.IS && bAl) return false;                                    // LB29
        if (aAl || a == C.NU)                                                  // LB30
        {
            if (b == C.OP && !n.East) return false;
        }

        if (a == C.CP && !p.East && (bAl || b == C.NU)) return false;
        if (a == C.RI && b == C.RI && riRun % 2 == 1) return false;            // LB30a
        if (b == C.EM && (a == C.EB || (p.Flags & PictUnassigned) != 0)) return false; // LB30b
        return true;                                                           // LB31
    }
}
