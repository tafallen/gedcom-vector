using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Xunit;
using static Gedcom.Vector.Tests.Conversion.ConversionTestHelper;

namespace Gedcom.Vector.Tests.Conversion;

/// <summary>
/// The rows that lift content into a new record (inline SOUR, embedded OBJE, 7.0 NOTE with citations) never move it out
/// of a privacy restriction: the nearest RESN on its record or an ancestor is copied onto the new record where the
/// target's record type has RESN, and otherwise the content is not lifted.
/// </summary>
public class RestrictionLiftTests
{
    private const string Head551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n1 SUBM @U1@\n";
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n";
    private const string Out551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 SUBM @U1@\n1 CHAR UTF-8\n";
    private const string Submitter = "0 @U1@ SUBM\n1 NAME N\n";

    [Fact]
    public void EmbeddedMediaUnderARestrictedEventTakesTheRestrictionToItsRecord()
    {
        var (output, report) = Convert(
            Head551 + Submitter + "0 @I1@ INDI\n1 BIRT\n2 RESN confidential\n2 OBJE\n3 FILE a.jpg\n4 FORM jpeg\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70);

        Assert.Equal(
            Head70 + Submitter + "0 @I1@ INDI\n1 BIRT\n2 RESN CONFIDENTIAL\n2 OBJE @O1@\n0 @O1@ OBJE\n1 RESN CONFIDENTIAL\n1 FILE a.jpg\n2 FORM image/jpeg\n0 TRLR\n",
            output);
        Assert.Contains(report.Entries, e => e.Code == GedcomDiagnosticCode.RecordCreated);
    }

    [Fact]
    public void EmbeddedMediaTakesTheNearestRestriction()
    {
        var (output, result, _) = ConvertAndWrite(
            Head551 + Submitter + "0 @I1@ INDI\n1 RESN locked\n1 BIRT\n2 RESN privacy\n2 OBJE\n3 FILE a.jpg\n4 FORM jpeg\n1 OBJE\n2 FILE b.jpg\n3 FORM jpeg\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70);

        Assert.Contains("0 @O1@ OBJE\n1 RESN PRIVACY\n1 FILE a.jpg\n", output, StringComparison.Ordinal);
        Assert.Contains("0 @O2@ OBJE\n1 RESN LOCKED\n1 FILE b.jpg\n", output, StringComparison.Ordinal);

        // A 7.0 OBJE record holds RESN: the new records map into the 7.0 model without a diagnostic.
        Assert.True(result.Report.Diagnostics.Count == 0, string.Join(", ", result.Report.Diagnostics.Select(d => d.Code + " " + d.TagPath)));
    }

    [Fact]
    public void ARestrictionCoversOnlyItsOwnStructure()
    {
        var (output, _) = Convert(
            Head551 + Submitter
                + "0 @I1@ INDI\n1 BIRT\n2 RESN privacy\n2 OBJE\n3 FILE a.jpg\n1 DEAT\n2 OBJE\n3 FILE b.jpg\n"
                + "0 @I2@ INDI\n1 OBJE\n2 FILE c.jpg\n1 RESN locked\n1 OBJE\n2 FILE d.jpg\n0 @I3@ INDI\n1 BIRT\n2 OBJE\n3 FILE e.jpg\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70);

        Assert.Contains(
            "0 @O1@ OBJE\n1 RESN PRIVACY\n1 FILE a.jpg\n0 @O2@ OBJE\n1 FILE b.jpg\n0 @O3@ OBJE\n1 RESN LOCKED\n1 FILE c.jpg\n"
                + "0 @O4@ OBJE\n1 RESN LOCKED\n1 FILE d.jpg\n0 @O5@ OBJE\n1 FILE e.jpg\n",
            output,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(",PRIVACY", "privacy")]
    [InlineData("PRIVACY,", "privacy")]
    [InlineData(", ,CONFIDENTIAL", "confidential")]
    public void EmptyRestrictionItemsAreIgnored(string restriction, string expected)
    {
        var (output, report) = Convert(
            Head70 + Submitter + $"0 @I1@ INDI\n1 BIRT\n2 RESN {restriction}\n2 NOTE Met in 1900\n3 SOUR @S1@\n0 @S1@ SOUR\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551);

        Assert.Equal(Out551 + Submitter + $"0 @I1@ INDI\n1 BIRT\n2 RESN {expected}\n2 NOTE Met in 1900\n0 @S1@ SOUR\n0 TRLR\n", output);
        Assert.Equal(GedcomDiagnosticCode.ValueRewritten, report.Entries.Single(e => e.TagPath == "INDI.BIRT.RESN").Code);
    }

    // 5.5.1 holds one word: the strongest, wherever it is. The others are kept beside it, whatever the strategy.
    [Theory]
    [InlineData("LOCKED, CONFIDENTIAL", "confidential", "LOCKED")]
    [InlineData("CONFIDENTIAL, LOCKED", "confidential", "LOCKED")]
    [InlineData("locked,Privacy", "privacy", "locked")]
    [InlineData("LOCKED, PRIVACY, CONFIDENTIAL", "confidential", "LOCKED,PRIVACY")]
    [InlineData("_OWN, ,LOCKED", "locked", "_OWN")]
    [InlineData("_OWN, _OTHER", "_OWN", "_OTHER")]
    public void TheStrongestRestrictionStaysAndTheOthersAreKept(string restriction, string expected, string rest)
    {
        foreach (var strategy in new[] { DowngradeStrategy.ReportAndDrop, DowngradeStrategy.ReportAndKeepAsExtension })
        {
            var (output, report) = Convert(Head70 + Submitter + $"0 @I1@ INDI\n1 RESN {restriction}\n0 TRLR\n", GedcomSpecVersion.Gedcom551, strategy);

            Assert.Contains($"0 @I1@ INDI\n1 RESN {expected}\n1 _RESN {rest}\n", output, StringComparison.Ordinal);
            var kept = Assert.Single(report.Entries, e => e.Code == GedcomDiagnosticCode.KeptAsExtension);
            Assert.Equal(("@I1@", "INDI.RESN", ConversionAction.KeptAsExtension), (kept.RecordXref, kept.TagPath, kept.Action));
            Assert.DoesNotContain(report.Entries, e => e.Action == ConversionAction.Dropped);
        }
    }

    [Theory]
    [InlineData("0 @O1@ OBJE\n1 RESN LOCKED, CONFIDENTIAL\n1 FILE a.jpg\n2 FORM image/jpeg\n", "1 _RESN LOCKED, CONFIDENTIAL\n", "OBJE.RESN")]
    [InlineData("0 @F1@ FAM\n1 NCHI 2\n2 RESN PRIVACY\n", "1 NCHI 2\n2 _RESN PRIVACY\n", "FAM.NCHI.RESN")]
    public void ARestrictionWhere551HasNoneIsKeptWhole(string record, string expected, string path)
    {
        foreach (var strategy in new[] { DowngradeStrategy.ReportAndDrop, DowngradeStrategy.ReportAndKeepAsExtension })
        {
            var (output, report) = Convert(Head70 + Submitter + record + "0 TRLR\n", GedcomSpecVersion.Gedcom551, strategy);

            Assert.Contains(expected, output, StringComparison.Ordinal);
            var entry = Assert.Single(report.Entries, e => e.TagPath == path);
            Assert.Equal((GedcomDiagnosticCode.KeptAsExtension, ConversionAction.KeptAsExtension), (entry.Code, entry.Action));
        }
    }

    // The record's restriction is kept as _RESN before its note is converted; the note must not be lifted out of it.
    [Fact]
    public void ARestrictionKeptAsAnExtensionStillCoversItsRecord()
    {
        var (output, _) = Convert(
            Head70 + Submitter + "0 @O1@ OBJE\n1 RESN CONFIDENTIAL\n1 FILE a.jpg\n2 FORM image/jpeg\n1 NOTE Met in 1900\n2 SOUR @S1@\n0 @S1@ SOUR\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551);

        Assert.Contains("\n1 NOTE Met in 1900\n", output, StringComparison.Ordinal);
        Assert.DoesNotContain("@N1@", output, StringComparison.Ordinal);
    }

    // As _UID and _EXID do: an extension is not converted, so a conversion back to 7.0 leaves it beside the RESN.
    [Fact]
    public void AKeptRestrictionStaysAnExtensionOnTheWayBack()
    {
        var (there, _) = Convert(Head70 + Submitter + "0 @I1@ INDI\n1 RESN LOCKED, CONFIDENTIAL\n0 TRLR\n", GedcomSpecVersion.Gedcom551);

        var (back, _) = Convert(there, GedcomSpecVersion.Gedcom70);

        Assert.Contains("0 @I1@ INDI\n1 RESN CONFIDENTIAL\n1 _RESN LOCKED\n", back, StringComparison.Ordinal);
    }

    [Fact]
    public void ARestrictionOfOnlyCommasIsReported()
    {
        var (output, report) = Convert(Head70 + Submitter + "0 @I1@ INDI\n1 RESN , ,\n0 TRLR\n", GedcomSpecVersion.Gedcom551);

        Assert.Equal(Out551 + Submitter + "0 @I1@ INDI\n0 TRLR\n", output);
        Assert.Equal(["@I1@ INDI.RESN ValueNotConvertible Dropped"], report.Entries.Select(e => e.RecordXref + " " + e.TagPath + " " + e.Code + " " + e.Action));
    }

    // A 7.0 SOUR record has no RESN, so the inline citation stays inline under its restriction; 7.0 cannot hold it there,
    // so the sweep reports it dropped rather than moving it out of the restriction.
    [Fact]
    public void InlineSourceUnderARestrictedEventIsNotLifted()
    {
        var (output, report) = Convert(
            Head551 + Submitter + "0 @I1@ INDI\n1 BIRT\n2 RESN confidential\n2 SOUR Parish register\n3 QUAY 2\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70);

        Assert.Equal(Head70 + Submitter + "0 @I1@ INDI\n1 BIRT\n2 RESN CONFIDENTIAL\n0 TRLR\n", output);
        Assert.DoesNotContain(report.Entries, e => e.Code == GedcomDiagnosticCode.RecordCreated);
        Assert.Contains(report.Entries, e => e.Code == GedcomDiagnosticCode.NotInTargetVersion && e.TagPath == "INDI.BIRT.SOUR");
    }

    [Fact]
    public void InlineSourceWithoutARestrictionIsLifted()
    {
        var (output, _) = Convert(Head551 + Submitter + "0 @I1@ INDI\n1 BIRT\n2 SOUR Parish register\n0 TRLR\n", GedcomSpecVersion.Gedcom70);

        Assert.Contains("2 SOUR @S1@\n0 @S1@ SOUR\n1 TITL Parish register\n", output, StringComparison.Ordinal);
    }

    // A 5.5.1 NOTE record has no RESN, so a restricted 7.0 note with citations stays inline; 5.5.1 cannot hold the
    // citation there, so the sweep reports it dropped.
    [Fact]
    public void NoteWithCitationsUnderARestrictedEventIsNotLifted()
    {
        var (output, report) = Convert(
            Head70 + Submitter + "0 @I1@ INDI\n1 BIRT\n2 RESN CONFIDENTIAL\n2 NOTE Met in 1900\n3 SOUR @S1@\n0 @S1@ SOUR\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551);

        Assert.Equal(Out551 + Submitter + "0 @I1@ INDI\n1 BIRT\n2 RESN confidential\n2 NOTE Met in 1900\n0 @S1@ SOUR\n0 TRLR\n", output);
        Assert.DoesNotContain(report.Entries, e => e.Code == GedcomDiagnosticCode.RecordCreated);
        Assert.Contains(report.Entries, e => e.Code == GedcomDiagnosticCode.NotInTargetVersion && e.TagPath == "INDI.BIRT.NOTE.SOUR");
    }

    [Fact]
    public void NoteWithCitationsUnderARestrictedRecordIsNotLifted()
    {
        var (output, report) = Convert(
            Head70 + Submitter + "0 @I1@ INDI\n1 RESN PRIVACY\n1 BIRT\n2 NOTE Met in 1900\n3 SOUR @S1@\n0 @S1@ SOUR\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551);

        Assert.Equal(Out551 + Submitter + "0 @I1@ INDI\n1 RESN privacy\n1 BIRT\n2 NOTE Met in 1900\n0 @S1@ SOUR\n0 TRLR\n", output);
        Assert.DoesNotContain(report.Entries, e => e.Code == GedcomDiagnosticCode.RecordCreated);
        Assert.Contains(report.Entries, e => e.Code == GedcomDiagnosticCode.NotInTargetVersion && e.TagPath == "INDI.BIRT.NOTE.SOUR");
    }

    [Fact]
    public void NoteWithCitationsWithoutARestrictionIsLifted()
    {
        var (output, _) = Convert(Head70 + Submitter + "0 @I1@ INDI\n1 BIRT\n2 NOTE Met in 1900\n3 SOUR @S1@\n0 @S1@ SOUR\n0 TRLR\n", GedcomSpecVersion.Gedcom551);

        Assert.Contains("2 NOTE @N1@\n", output, StringComparison.Ordinal);
        Assert.Contains("0 @N1@ NOTE Met in 1900\n1 SOUR @S1@\n", output, StringComparison.Ordinal);
    }
}
