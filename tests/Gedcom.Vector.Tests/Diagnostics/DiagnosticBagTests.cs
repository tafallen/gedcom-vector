using Gedcom.Vector.Diagnostics;
using Xunit;

namespace Gedcom.Vector.Tests.Diagnostics;

public class DiagnosticBagTests
{
    [Fact]
    public void AddUsesSeverityAndMessageForCode()
    {
        foreach (var code in Enum.GetValues<GedcomDiagnosticCode>())
        {
            var bag = new DiagnosticBag(10);
            var d = bag.Add(code, tag: "_FOO");
            Assert.Equal(code, d.Code);
            Assert.False(string.IsNullOrWhiteSpace(d.Message));
            Assert.DoesNotContain("{tag}", d.Message, StringComparison.Ordinal);
            Assert.True(Enum.IsDefined(d.Severity));
        }

        var nonUtf8 = new DiagnosticBag(10).Add(GedcomDiagnosticCode.NonUtf8Encoding);
        Assert.Equal(GedcomDiagnosticSeverity.Error, nonUtf8.Severity);
        Assert.Equal("GEDCOM 7.0 requires UTF-8 encoding. Non-UTF-8 encoding detected.", nonUtf8.Message);
        Assert.Equal(GedcomDiagnosticSeverity.Info, new DiagnosticBag(1).Add(GedcomDiagnosticCode.BlankLinesIgnored).Severity);
        Assert.Contains("_FOO", new DiagnosticBag(1).Add(GedcomDiagnosticCode.InvalidTag, tag: "_FOO").Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AddStopsAtCapAndAppendsOneTruncationEntry()
    {
        var bag = new DiagnosticBag(3);
        for (var i = 0; i < 5; i++)
        {
            bag.Add(GedcomDiagnosticCode.MissingTag, line: i + 1);
        }

        Assert.Equal(4, bag.Items.Count);
        Assert.Equal(GedcomDiagnosticCode.DiagnosticsTruncated, bag.Items[3].Code);
        Assert.Equal(2, bag.SuppressedCount);
        Assert.Null(bag.Items[3].Line);
    }

    // The count is not known until the end, so what a suppressed Add returns gives none.
    [Fact]
    public void AddReturnsOneMarkerWithoutACountForWhatItDoesNotStore()
    {
        var bag = new DiagnosticBag(1, GedcomDiagnosticCode.ExtraDelimiter);
        bag.Add(GedcomDiagnosticCode.MissingTag);
        var suppressed = bag.Add(GedcomDiagnosticCode.MissingTag);
        var leftOut = bag.Add(GedcomDiagnosticCode.ExtraDelimiter);

        Assert.Same(DiagnosticBag.NotStored, suppressed);
        Assert.Same(DiagnosticBag.NotStored, leftOut);
        Assert.Equal(GedcomDiagnosticCode.DiagnosticsTruncated, suppressed.Code);
        Assert.DoesNotContain(suppressed.Message, char.IsAsciiDigit);
        Assert.Equal(2, bag.Items.Count);
        Assert.DoesNotContain(DiagnosticBag.NotStored, bag.Items);
    }

    [Fact]
    public void ConstructorRejectsCapBelowOne()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DiagnosticBag(0));
    }

    [Fact]
    public void ToStringOmitsLineWhenNull()
    {
        var withLine = new GedcomDiagnostic(GedcomDiagnosticCode.MissingTag, GedcomDiagnosticSeverity.Warning, "msg", line: 7);
        var without = new GedcomDiagnostic(GedcomDiagnosticCode.MissingTag, GedcomDiagnosticSeverity.Warning, "msg");

        Assert.Equal("Warning GV1005 line 7: msg", withLine.ToString());
        Assert.Equal("Warning GV1005: msg", without.ToString());
        Assert.Throws<ArgumentException>(() => new GedcomDiagnostic(GedcomDiagnosticCode.MissingTag, GedcomDiagnosticSeverity.Warning, ""));
    }

    [Fact]
    public void ErrorsAreNeverSuppressedByTheCap()
    {
        var bag = new DiagnosticBag(2);
        for (var i = 0; i < 3; i++)
        {
            bag.Add(GedcomDiagnosticCode.MissingTag, line: i + 1);
        }

        var error = bag.Add(GedcomDiagnosticCode.LineTooLong, line: 9, recordXref: "@I1@", tagPath: "INDI.NOTE");

        Assert.Equal(GedcomDiagnosticCode.LineTooLong, error.Code);
        Assert.Equal(9, error.Line);
        Assert.Equal("INDI.NOTE", error.TagPath);
        Assert.Equal(
            [GedcomDiagnosticCode.MissingTag, GedcomDiagnosticCode.MissingTag, GedcomDiagnosticCode.LineTooLong, GedcomDiagnosticCode.DiagnosticsTruncated],
            bag.Items.Select(d => d.Code));
        Assert.Equal(1, bag.SuppressedCount);
    }

    [Fact]
    public void UndecodableTextIsNeverSuppressedAndDoesNotCountTowardsTheCap()
    {
        var full = new DiagnosticBag(1);
        full.Add(GedcomDiagnosticCode.MissingTag);
        full.Add(GedcomDiagnosticCode.MissingTag);
        Assert.False(full.IsFullFor(GedcomDiagnosticCode.UndecodableText));
        var added = full.Add(GedcomDiagnosticCode.UndecodableText, line: 5, tag: "3");

        Assert.Equal(5, added.Line);
        Assert.Equal(
            [GedcomDiagnosticCode.MissingTag, GedcomDiagnosticCode.UndecodableText, GedcomDiagnosticCode.DiagnosticsTruncated],
            full.Items.Select(d => d.Code));
        Assert.Contains(" 1 further", full.Items[^1].Message, StringComparison.Ordinal);

        var empty = new DiagnosticBag(1);
        empty.Add(GedcomDiagnosticCode.UndecodableText);
        empty.Add(GedcomDiagnosticCode.MissingTag);
        Assert.Equal(2, empty.Items.Count);
        Assert.Equal(0, empty.SuppressedCount);
    }

    [Fact]
    public void ErrorsDoNotCountTowardsTheCap()
    {
        var bag = new DiagnosticBag(1);
        bag.Add(GedcomDiagnosticCode.NonUtf8Encoding);
        bag.Add(GedcomDiagnosticCode.NonUtf8Encoding);
        bag.Add(GedcomDiagnosticCode.MissingTag);

        Assert.Equal(3, bag.Items.Count);
        Assert.Equal(0, bag.SuppressedCount);
    }

    [Fact]
    public void TruncationEntryGivesTheSuppressedCount()
    {
        var bag = new DiagnosticBag(1);
        bag.Add(GedcomDiagnosticCode.MissingTag);
        bag.Add(GedcomDiagnosticCode.MissingTag);

        Assert.Contains(" 1 further", bag.Items[^1].Message, StringComparison.Ordinal);

        for (var i = 0; i < 11; i++)
        {
            bag.Add(GedcomDiagnosticCode.MissingTag);
        }

        Assert.Contains(" 12 further", bag.Items[^1].Message, StringComparison.Ordinal);
        Assert.Equal(12, bag.SuppressedCount);
    }

    [Fact]
    public void TruncationEntryIsLastAndNeverDuplicated()
    {
        var bag = new DiagnosticBag(1);
        bag.Add(GedcomDiagnosticCode.MissingTag);
        bag.Add(GedcomDiagnosticCode.MissingTag);
        _ = bag.Items;
        bag.Add(GedcomDiagnosticCode.NonUtf8Encoding);
        bag.Add(GedcomDiagnosticCode.MissingTag);

        Assert.Equal(3, bag.Items.Count);
        Assert.Equal(3, bag.Items.Count);
        Assert.Equal(GedcomDiagnosticCode.DiagnosticsTruncated, bag.Items[^1].Code);
        Assert.Equal(1, bag.Items.Count(d => d.Code == GedcomDiagnosticCode.DiagnosticsTruncated));
        Assert.Contains(" 2 further", bag.Items[^1].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void NothingSuppressedMeansNoTruncationEntry()
    {
        var bag = new DiagnosticBag(2);
        bag.Add(GedcomDiagnosticCode.MissingTag);
        bag.Add(GedcomDiagnosticCode.MissingTag);

        Assert.Equal(2, bag.Items.Count);
        Assert.True(bag.IsFull);
        Assert.True(bag.IsFullFor(GedcomDiagnosticCode.MissingTag));
        Assert.False(bag.IsFullFor(GedcomDiagnosticCode.LineTooLong));
    }

    [Fact]
    public void PositionCountsStoredItemsWithoutTheTruncationEntry()
    {
        var bag = new DiagnosticBag(1);
        Assert.Equal(1, bag.Max);
        Assert.Equal(0, bag.Position);
        bag.Add(GedcomDiagnosticCode.MissingTag);
        bag.Add(GedcomDiagnosticCode.MissingTag);
        _ = bag.Items;

        Assert.Equal(1, bag.Position);
        bag.Add(GedcomDiagnosticCode.NonUtf8Encoding);
        Assert.Equal(2, bag.Position);
    }

    [Fact]
    public void AddExistingFollowsTheCapRulesOfAdd()
    {
        var source = new DiagnosticBag(10);
        var warning = source.Add(GedcomDiagnosticCode.MissingTag);
        var error = source.Add(GedcomDiagnosticCode.NonUtf8Encoding);
        var bag = new DiagnosticBag(1);

        bag.AddExisting(warning);
        bag.AddExisting(warning);
        bag.AddExisting(error);
        bag.AddSuppressed(3);

        Assert.Equal(3, bag.Items.Count);
        Assert.Same(warning, bag.Items[0]);
        Assert.Same(error, bag.Items[1]);
        Assert.Equal(4, bag.SuppressedCount);
        Assert.Contains(" 4 further", bag.Items[^1].Message, StringComparison.Ordinal);
    }
}
