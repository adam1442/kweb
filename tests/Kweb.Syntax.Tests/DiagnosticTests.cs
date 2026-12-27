using System.Collections.Immutable;
using System.Globalization;
using Kweb.Syntax;

namespace Kweb.Syntax.Tests;

public class DiagnosticTests
{
    private static readonly DiagnosticDescriptor Unknown = new("KWEB2001", "unknown-property", "Unknown property '{0}' (value {1}).", DiagnosticSeverity.Warning);

    [Theory]
    [InlineData("KWEB0000", true)]
    [InlineData("KWEB1001", true)]
    [InlineData("KWEB9999", true)]
    [InlineData("KWEB123", false)]
    [InlineData("KWEB12345", false)]
    [InlineData("kweb1234", false)]
    [InlineData("XWEB1234", false)]
    [InlineData("KWEB12a4", false)]
    [InlineData("KWEB١٢٣٤", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsValidId_AcceptsOnlyKwebPlusFourAsciiDigits(string? id, bool expected)
    {
        Assert.Equal(expected, DiagnosticDescriptor.IsValidId(id));
    }

    [Fact]
    public void Descriptor_RejectsBadIdEmptyTextsAndBrokenFormat()
    {
        Assert.Throws<ArgumentException>(() => new DiagnosticDescriptor("BAD1", "t", "m", DiagnosticSeverity.Error));
        Assert.Throws<ArgumentException>(() => new DiagnosticDescriptor("KWEB1000", " ", "m", DiagnosticSeverity.Error));
        Assert.Throws<ArgumentException>(() => new DiagnosticDescriptor("KWEB1000", "t", "", DiagnosticSeverity.Error));
        Assert.Throws<ArgumentException>(() => new DiagnosticDescriptor("KWEB1000", "t", "unclosed {0", DiagnosticSeverity.Error));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DiagnosticDescriptor("KWEB1000", "t", "m", (DiagnosticSeverity)99));
    }

    [Fact]
    public void Create_FormatsMessageWithInvariantCultureEvenUnderAnotherCulture()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            Diagnostic d = Diagnostic.Create(Unknown, new TextSpan(4, 3), "colr", 1.5);
            Assert.Equal("Unknown property 'colr' (value 1.5).", d.Message);
            Assert.Equal("KWEB2001", d.Id);
            Assert.Equal(DiagnosticSeverity.Warning, d.Severity);
            Assert.Equal(new TextSpan(4, 3), d.Span);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void Create_ThrowsWhenArgumentsAreMissingAndAllowsSeverityOverride()
    {
        Assert.Throws<ArgumentException>(() => Diagnostic.Create(Unknown, default, "only-one"));
        Diagnostic d = Diagnostic.Create(Unknown, DiagnosticSeverity.Error, default, "a", "b");
        Assert.Equal(DiagnosticSeverity.Error, d.Severity);
        Assert.Throws<ArgumentOutOfRangeException>(() => Diagnostic.Create(Unknown, (DiagnosticSeverity)0, default, "a", "b"));
    }

    [Fact]
    public void ScriptNotSupported_MatchesTheSpecification()
    {
        DiagnosticDescriptor d = WellKnownDiagnostics.ScriptNotSupported;
        Assert.Equal("KWEB1001", d.Id);
        Assert.Equal("script-not-supported", d.Title);
        Assert.Equal(DiagnosticSeverity.Warning, d.DefaultSeverity);
    }

    [Fact]
    public void Bag_OrdersBySpanThenIdAndKeepsReportOrderForTies()
    {
        var bag = new DiagnosticBag();
        var info = new DiagnosticDescriptor("KWEB3000", "info", "i{0}", DiagnosticSeverity.Information);
        bag.Report(info, new TextSpan(10, 1), 1);
        bag.Report(Unknown, new TextSpan(2, 4), "a", "b");
        bag.Report(info, new TextSpan(2, 4), 2);
        bag.Report(info, new TextSpan(2, 4), 3);
        bag.Report(info, new TextSpan(2, 1), 4);

        ImmutableArray<Diagnostic> result = bag.ToImmutable();

        Assert.Equal(5, bag.Count);
        Assert.Equal(["i4", "Unknown property 'a' (value b).", "i2", "i3", "i1"], result.Select(d => d.Message));
    }

    [Fact]
    public void Bag_TracksErrorsAndSupportsClearAndAddRange()
    {
        var bag = new DiagnosticBag();
        Assert.False(bag.HasErrors);
        bag.Report(Unknown, default, "a", "b");
        Assert.False(bag.HasErrors);
        bag.AddRange([Diagnostic.Create(Unknown, DiagnosticSeverity.Error, default, "a", "b")]);
        Assert.True(bag.HasErrors);
        Assert.Equal(2, bag.Count);
        bag.Clear();
        Assert.Equal(0, bag.Count);
        Assert.Empty(bag.ToImmutable());
        Assert.Throws<ArgumentNullException>(() => bag.Add(null!));
    }
}
