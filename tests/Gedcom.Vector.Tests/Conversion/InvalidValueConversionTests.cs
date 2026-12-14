using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Xunit;
using static Gedcom.Vector.Tests.Conversion.ConversionTestHelper;

namespace Gedcom.Vector.Tests.Conversion;

/// <summary>
/// A 5.5.1 payload that 5.5.1 itself does not allow and that 7.0 has no form for, not even a <c>PHRASE</c>: the structure
/// is kept as <c>_</c> plus its tag, whatever the strategy, so that the 7.0 file is valid and nothing is lost.
/// </summary>
public class InvalidValueConversionTests
{
    private const string Head551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n";
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n";

    [Theory]
    [InlineData("0 @I1@ INDI\n1 SEX male\n", "0 @I1@ INDI\n1 _SEX male\n", "INDI.SEX")]
    [InlineData("0 @I1@ INDI\n1 SEX\n", "0 @I1@ INDI\n1 _SEX\n", "INDI.SEX")]
    [InlineData("0 @I1@ INDI\n1 SOUR @S1@\n2 QUAY 4\n0 @S1@ SOUR\n", "0 @I1@ INDI\n1 SOUR @S1@\n2 _QUAY 4\n0 @S1@ SOUR\n", "INDI.SOUR.QUAY")]
    [InlineData("0 @I1@ INDI\n1 FAMC @F1@\n2 STAT likely\n0 @F1@ FAM\n", "0 @I1@ INDI\n1 FAMC @F1@\n2 _STAT likely\n0 @F1@ FAM\n", "INDI.FAMC.STAT")]
    [InlineData("0 @I1@ INDI\n1 BAPL\n2 STAT Cleared\n3 DATE 1 JAN 1980\n", "0 @I1@ INDI\n1 BAPL\n2 _STAT Cleared\n3 DATE 1 JAN 1980\n", "INDI.BAPL.STAT")]
    [InlineData("0 @I1@ INDI\n1 ADOP\n2 FAMC @F1@\n3 ADOP uncle\n0 @F1@ FAM\n", "0 @I1@ INDI\n1 ADOP\n2 FAMC @F1@\n3 _ADOP uncle\n0 @F1@ FAM\n", "INDI.ADOP.FAMC.ADOP")]
    [InlineData("0 @I1@ INDI\n1 NCHI three\n2 DATE 1900\n", "0 @I1@ INDI\n1 _NCHI three\n2 DATE 1900\n", "INDI.NCHI")]
    [InlineData("0 @I1@ INDI\n1 NMR -1\n", "0 @I1@ INDI\n1 _NMR -1\n", "INDI.NMR")]
    [InlineData("0 @F1@ FAM\n1 NCHI 2 or 3\n", "0 @F1@ FAM\n1 _NCHI 2 or 3\n", "FAM.NCHI")]
    [InlineData("0 @I1@ INDI\n1 CHAN\n2 DATE 1 JAN 2020\n3 TIME (noon)\n", "0 @I1@ INDI\n1 CHAN\n2 DATE 1 JAN 2020\n3 _TIME (noon)\n", "INDI.CHAN.DATE.TIME")]
    [InlineData("0 @I1@ INDI\n1 RESN none\n", "0 @I1@ INDI\n1 _RESN none\n", "INDI.RESN")]
    [InlineData("0 @I1@ INDI\n1 RESN\n", "0 @I1@ INDI\n1 _RESN\n", "INDI.RESN")]
    public void AValueWithoutASevenFormIsKeptAsAnExtension(string input, string expected, string path)
    {
        foreach (var strategy in new[] { DowngradeStrategy.ReportAndDrop, DowngradeStrategy.ReportAndKeepAsExtension })
        {
            var (output, report) = Convert(Head551 + input + "0 TRLR\n", GedcomSpecVersion.Gedcom70, strategy);

            Assert.Equal(Head70 + expected + "0 TRLR\n", output);
            var entry = Assert.Single(report.Entries);
            Assert.Equal((path, GedcomDiagnosticCode.KeptAsExtension, ConversionAction.KeptAsExtension), (entry.TagPath, entry.Code, entry.Action));
        }
    }

    [Theory]
    [InlineData("0 @I1@ INDI\n1 SEX _X1\n")]
    [InlineData("0 @I1@ INDI\n1 SOUR @S1@\n2 QUAY 0\n0 @S1@ SOUR\n")]
    [InlineData("0 @I1@ INDI\n1 NCHI 003\n1 NMR 0\n")]
    [InlineData("0 @I1@ INDI\n1 RESN LOCKED, _MINE\n")]
    public void AValueThatSevenAllowsStays(string input)
    {
        var (output, report) = Convert(Head551 + input + "0 TRLR\n", GedcomSpecVersion.Gedcom70);

        Assert.Equal(Head70 + input + "0 TRLR\n", output);
        Assert.Empty(report.Entries);
    }

    // 7.0 allows an extension value in every enumeration, so it is no text for a PHRASE.
    [Theory]
    [InlineData("1 NAME A /B/\n2 TYPE _STEP\n", "1 NAME A /B/\n2 TYPE _STEP\n")]
    [InlineData("1 ASSO @I1@\n2 ROLE _CHILD\n", "1 ASSO @I1@\n2 RELA _CHILD\n")]
    [InlineData("1 SOUR @S1@\n2 EVEN BIRT\n3 ROLE _CHILD\n", "1 SOUR @S1@\n2 EVEN BIRT\n3 ROLE _CHILD\n")]
    [InlineData("1 SOUR @S1@\n2 EVEN _PARTY\n", "1 SOUR @S1@\n2 EVEN _PARTY\n")]
    [InlineData("1 FAMC @F1@\n2 PEDI _STEP\n", "1 FAMC @F1@\n2 PEDI _STEP\n")]
    public void AnExtensionValueStaysInBothConversions(string seven, string fiveFiveOne)
    {
        const string Others = "0 @S1@ SOUR\n0 @F1@ FAM\n1 CHIL @I1@\n0 TRLR\n";
        var (there, _) = Convert(Head70 + "0 @I1@ INDI\n" + seven + Others, GedcomSpecVersion.Gedcom551);
        Assert.EndsWith("\n0 @I1@ INDI\n" + fiveFiveOne + Others, there, StringComparison.Ordinal);

        var (back, report) = Convert(there, GedcomSpecVersion.Gedcom70);
        Assert.EndsWith("\n0 @I1@ INDI\n" + seven + Others, back, StringComparison.Ordinal);
        Assert.DoesNotContain(report.Entries, e => e.Code == GedcomDiagnosticCode.PhraseMerged);
    }

    // The words 7.0 has still restrict; the others are kept beside them.
    [Fact]
    public void TheKnownWordsOfARestrictionStay()
    {
        var (output, report) = Convert(Head551 + "0 @I1@ INDI\n1 RESN none, locked, secret\n0 TRLR\n", GedcomSpecVersion.Gedcom70);

        Assert.Contains("\n1 RESN LOCKED\n1 _RESN none, secret\n", output, StringComparison.Ordinal);
        Assert.Equal(
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.KeptAsExtension],
            report.Entries.Select(e => e.Code));
    }

    // The events a source records: a list as RESN is, with a period and a place, which stay with the known ones.
    [Theory]
    [InlineData("2 EVEN birt,Deat\n", "2 EVEN BIRT, DEAT\n", GedcomDiagnosticCode.ValueRewritten)]
    [InlineData("2 EVEN BIRT, _MINE\n", "2 EVEN BIRT, _MINE\n")]
    [InlineData("2 EVEN BIRT, baptisms, DEAT\n3 DATE FROM 1900 TO 1950\n3 PLAC Town\n", "2 EVEN BIRT, DEAT\n3 DATE FROM 1900 TO 1950\n3 PLAC Town\n2 _EVEN baptisms\n", GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.KeptAsExtension)]
    [InlineData("2 EVEN Parish events\n3 PLAC Town\n", "2 _EVEN Parish events\n3 PLAC Town\n", GedcomDiagnosticCode.KeptAsExtension)]
    [InlineData("2 EVEN\n3 PLAC Town\n", "2 _EVEN\n3 PLAC Town\n", GedcomDiagnosticCode.KeptAsExtension)]
    public void TheUnknownEventsOfASourceAreKeptBesideTheKnownOnes(string input, string expected, params GedcomDiagnosticCode[] codes)
    {
        foreach (var strategy in new[] { DowngradeStrategy.ReportAndDrop, DowngradeStrategy.ReportAndKeepAsExtension })
        {
            var (output, report) = Convert(Head551 + "0 @S1@ SOUR\n1 DATA\n" + input + "0 TRLR\n", GedcomSpecVersion.Gedcom70, strategy);

            Assert.Equal(Head70 + "0 @S1@ SOUR\n1 DATA\n" + expected + "0 TRLR\n", output);
            Assert.Equal(codes, report.Entries.Select(e => e.Code));
            Assert.All(report.Entries, e => Assert.Equal("SOUR.DATA.EVEN", e.TagPath));
        }
    }

    // A record lifted out of a restricted structure takes the words 7.0 has, or the _RESN when there are none, whether the
    // RESN stands before or after it.
    [Theory]
    [InlineData("1 RESN none\n", "1 _RESN none\n")]
    [InlineData("1 RESN locked, secret\n", "1 RESN LOCKED\n")]
    public void ACreatedRecordTakesTheRestriction(string restriction, string expected)
    {
        const string Media = "1 OBJE\n2 FILE a.jpg\n3 FORM image/jpeg\n";
        foreach (var children in new[] { restriction + Media, Media + restriction })
        {
            var (output, _) = Convert(Head551 + "0 @I1@ INDI\n" + children + "0 TRLR\n", GedcomSpecVersion.Gedcom70);

            Assert.Contains("0 @O1@ OBJE\n" + expected + "1 FILE a.jpg\n", output, StringComparison.Ordinal);
        }
    }
}
