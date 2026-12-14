using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Xunit;
using static Gedcom.Vector.Tests.Conversion.ConversionTestHelper;

namespace Gedcom.Vector.Tests.Conversion;

/// <summary>
/// The report of a structure below one that the target version cannot hold: when that one is dropped with everything
/// below it, no entry says that a part of it was kept.
/// </summary>
public class DroppedParentTests
{
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n";

    [Theory]
    [InlineData("0 @I1@ INDI\n1 CREA\n2 DATE sometime\n", "@I1@ INDI.CREA")]
    [InlineData("0 @I1@ INDI\n1 INIL\n2 STAT COMPLETED\n3 DATE sometime\n", "@I1@ INDI.INIL")]
    [InlineData("0 @F1@ FAM\n1 FACT x\n2 TYPE t\n2 RESN LOCKED\n", "@F1@ FAM.FACT")]
    [InlineData("0 @F1@ FAM\n1 FACT x\n2 TYPE t\n2 UID u\n2 EXID e\n3 TYPE https://example.com\n", "@F1@ FAM.FACT")]
    public void NothingBelowADroppedStructureIsReportedAsKept(string record, string dropped)
    {
        var (output, report) = Convert(Head70 + record + "0 TRLR\n", GedcomSpecVersion.Gedcom551);

        Assert.EndsWith("\n" + record[..(record.IndexOf('\n', StringComparison.Ordinal) + 1)] + "0 TRLR\n", output, StringComparison.Ordinal);
        Assert.Equal(dropped + " NotInTargetVersion Dropped", Describe(report.Entries));
    }

    [Theory]
    [InlineData("0 @I1@ INDI\n1 CREA\n2 DATE sometime\n", "@I1@ INDI.CREA.DATE", "@I1@ INDI.CREA", "1 _CREA\n2 _DATE sometime\n")]
    [InlineData("0 @F1@ FAM\n1 FACT x\n2 TYPE t\n2 UID u\n", "@F1@ FAM.FACT.UID", "@F1@ FAM.FACT", "1 _FACT x\n2 TYPE t\n2 _UID u\n")]
    public void AStructureKeptBelowAKeptOneIsStillReported(string record, string inner, string outer, string expected)
    {
        var (output, report) = Convert(Head70 + record + "0 TRLR\n", GedcomSpecVersion.Gedcom551, DowngradeStrategy.ReportAndKeepAsExtension);

        Assert.Contains(expected, output, StringComparison.Ordinal);
        Assert.Equal(inner + " KeptAsExtension KeptAsExtension" + Environment.NewLine + outer + " KeptAsExtension KeptAsExtension", Describe(report.Entries));
    }

    // Two structures of one record with the same tag path can differ in what becomes of them, so the path does not tell.
    [Fact]
    public void OnlyTheEntriesBelowTheDroppedStructureGo()
    {
        const string input = Head70
            + "0 @I1@ INDI\n1 FACT x\n2 TYPE t\n2 UID a\n1 CREA\n2 DATE sometime\n1 UID b\n"
            + "0 @F1@ FAM\n1 FACT x\n2 TYPE t\n2 UID c\n1 MARR\n2 UID d\n0 TRLR\n";

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom551);

        Assert.Contains("2 _UID a\n1 _UID b\n", output, StringComparison.Ordinal);
        Assert.Contains("1 MARR\n2 _UID d\n", output, StringComparison.Ordinal);
        Assert.Equal(
            [
                "@F1@ FAM.FACT NotInTargetVersion", "@F1@ FAM.MARR.UID KeptAsExtension",
                "@I1@ INDI.CREA NotInTargetVersion", "@I1@ INDI.FACT.UID KeptAsExtension", "@I1@ INDI.UID KeptAsExtension",
            ],
            report.Entries.Select(e => e.RecordXref + " " + e.TagPath + " " + e.Code).Order(StringComparer.Ordinal));
    }

    // What was dropped or rewritten before its parent went is still true.
    [Fact]
    public void TheOtherEntriesBelowADroppedStructureStay()
    {
        const string input = Head70 + "0 @F1@ FAM\n1 FACT x\n2 TYPE t\n2 UID u\n2 HUSB\n3 AGE 3w\n4 PHRASE p\n0 TRLR\n";

        var (_, report) = Convert(input, GedcomSpecVersion.Gedcom551);

        Assert.Equal(
            ["FAM.FACT NotInTargetVersion", "FAM.FACT.HUSB.AGE ValueRewritten", "FAM.FACT.HUSB.AGE.PHRASE ValueNotConvertible"],
            report.Entries.Select(e => e.TagPath + " " + e.Code).Order(StringComparer.Ordinal));
    }
}
