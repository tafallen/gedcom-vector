using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Xunit;
using static Gedcom.Vector.Tests.Conversion.ConversionTestHelper;

namespace Gedcom.Vector.Tests.Conversion;

/// <summary>Rows that drop a structure, add one beside it or look at its siblings: in linear time, with one outcome.</summary>
public class SiblingEditTests
{
    private const string Head = "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n";

    public static TheoryData<string, string?, DowngradeStrategy> ManySiblings => new()
    {
        { "1 FAMC @VOID@", null, DowngradeStrategy.ReportAndDrop },
        { "1 RESN ,", null, DowngradeStrategy.ReportAndDrop },
        { "1 LANG xx-unknown", null, DowngradeStrategy.ReportAndDrop },
        { "1 RESN LOCKED, CONFIDENTIAL", null, DowngradeStrategy.ReportAndKeepAsExtension },
        { "1 NOTE x", "1 EXID a\n2 TYPE https://gedcom.io/terms/v7/AFN", DowngradeStrategy.ReportAndDrop },
    };

    // Counted, not timed: no list of siblings is gone through more than twice, however many of them a row changes.
    [Theory]
    [MemberData(nameof(ManySiblings))]
    public void ManyChangedSiblingsAreReadOnce(string first, string? second, DowngradeStrategy strategy)
    {
        const int count = 5_000;
        var person = new GedcomStructure { Tag = first.Contains("LANG", StringComparison.Ordinal) ? "SUBM" : "INDI", Xref = "@I1@" };
        foreach (var line in second is null ? [first] : new[] { first, second })
        {
            for (var i = 0; i < count; i++)
            {
                person.Children.Add(GedcomStructure.ParseGedcomText(line));
            }
        }

        var siblings = person.Children.Count;
        var report = new ConversionReport(GedcomSpecVersion.Gedcom70, GedcomSpecVersion.Gedcom551);
        var session = new ConversionSession([person], report.From, report.To, strategy, report);

        GedcomVersionConverter.ApplyRows(session);

        Assert.InRange(session.SiblingsRead, 1, 2 * siblings);
        Assert.InRange(report.Entries.Count, count, 3 * count);
        Assert.Equal(0, session.PendingEdits);
    }

    [Fact]
    public void RemovedStructuresLeaveTheirSiblingsInOrder()
    {
        var (output, report) = Convert(
            Head + "0 @I1@ INDI\n1 FAMC @VOID@\n1 FAMC @F1@\n1 BIRT\n2 SOUR @VOID@\n2 SOUR @S1@\n2 SOUR @VOID@\n1 ASSO @VOID@\n2 ROLE FRIEND\n1 FAMC @F2@\n1 FAMC @VOID@\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551);

        Assert.Contains("0 @I1@ INDI\n1 FAMC @F1@\n1 BIRT\n2 SOUR @S1@\n1 FAMC @F2@\n", output, StringComparison.Ordinal);
        Assert.Equal(5, report.Entries.Count(e => e.Code == GedcomDiagnosticCode.VoidPointerDropped));
    }

    [Fact]
    public void ARemovedRestrictionCoversNoSibling()
    {
        // The RESN has no item, so it is dropped and the note with a citation may move to a record.
        var (output, _) = Convert(Head + "0 @I1@ INDI\n1 RESN ,\n1 NOTE Hello\n2 SOUR @S1@\n0 TRLR\n", GedcomSpecVersion.Gedcom551);

        Assert.Contains("0 @I1@ INDI\n1 NOTE @N1@\n", output, StringComparison.Ordinal);
    }

    [Fact]
    public void OnlyTheFirstIdentifierOfAKindGetsItsTag()
    {
        const string afn = "\n2 TYPE https://gedcom.io/terms/v7/AFN\n";

        var (output, _) = Convert(
            Head + "0 @I1@ INDI\n1 EXID a" + afn + "1 EXID b" + afn + "0 @I2@ INDI\n1 EXID c" + afn + "1 AFN own\n0 @I3@ INDI\n1 EXID d" + afn + "0 TRLR\n",
            GedcomSpecVersion.Gedcom551);

        Assert.Contains("0 @I1@ INDI\n1 AFN a\n1 _EXID b" + afn, output, StringComparison.Ordinal);
        Assert.Contains("1 _EXID c" + afn, output, StringComparison.Ordinal);
        Assert.Contains("0 @I3@ INDI\n1 AFN d\n", output, StringComparison.Ordinal);
    }
}
