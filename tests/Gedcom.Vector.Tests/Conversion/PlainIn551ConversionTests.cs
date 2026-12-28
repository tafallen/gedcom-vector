using Gedcom.Vector.Conversion;
using Gedcom.Vector.Model;
using Xunit;
using static Gedcom.Vector.Tests.Conversion.ConversionTestHelper;

namespace Gedcom.Vector.Tests.Conversion;

/// <summary>
/// What 5.5.1 allows under a structure only at some places, where 7.0 allows it at all of them. The mapping rules know a
/// structure by its type, so a read takes it anywhere; a conversion must not write it where 5.5.1 has no such line.
/// </summary>
public class PlainIn551ConversionTests
{
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n";

    public static TheoryData<string, string, string, string> Cases() => new()
    {
        // The place of an ordinance and of the events that a source records is text alone.
        { "0 @I1@ INDI\n1 BAPL\n2 PLAC Here\n3 MAP\n4 LATI N1\n4 LONG E1\n", "0 @I1@ INDI\n1 BAPL\n2 PLAC Here\n", "3 _MAP\n4 LATI N1\n4 LONG E1\n", "@I1@ INDI.BAPL.PLAC.MAP" },
        { "0 @F1@ FAM\n1 SLGS\n2 PLAC Here\n3 NOTE x\n", "0 @F1@ FAM\n1 SLGS\n2 PLAC Here\n", "3 _NOTE x\n", "@F1@ FAM.SLGS.PLAC.NOTE" },
        { "0 @S1@ SOUR\n1 DATA\n2 EVEN BIRT\n3 PLAC Here\n4 FORM Town\n", "0 @S1@ SOUR\n1 DATA\n2 EVEN BIRT\n3 PLAC Here\n", "4 _FORM Town\n", "@S1@ SOUR.DATA.EVEN.PLAC.FORM" },

        // So is the date of a status.
        { "0 @I1@ INDI\n1 BAPL\n2 STAT EXCLUDED\n3 DATE 27 MAR 2022\n4 TIME 15:47\n", "0 @I1@ INDI\n1 BAPL\n2 STAT EXCLUDED\n3 DATE 27 MAR 2022\n", "4 _TIME 15:47\n", "@I1@ INDI.BAPL.STAT.DATE.TIME" },

        // A link to a record has nothing under it.
        { "0 @I1@ INDI\n1 OBJE @O1@\n2 TITL A title\n", "0 @I1@ INDI\n1 OBJE @O1@\n", "2 _TITL A title\n", "@I1@ INDI.OBJE.TITL" },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void WhatFiveFiveOneDoesNotAllowThereFollowsTheStrategy(string lines, string dropped, string kept, string path)
    {
        const string Rest = "0 @F2@ FAM\n0 TRLR\n";

        var (output, report) = Convert(Head70 + lines + Rest, GedcomSpecVersion.Gedcom551);
        Assert.EndsWith(dropped + Rest, output, StringComparison.Ordinal);
        Assert.Contains(path + " NotInTargetVersion Dropped", Lines(report));

        (output, report) = Convert(Head70 + lines + Rest, GedcomSpecVersion.Gedcom551, DowngradeStrategy.ReportAndKeepAsExtension);
        Assert.EndsWith(dropped + kept + Rest, output, StringComparison.Ordinal);
        Assert.Contains(path + " KeptAsExtension KeptAsExtension", Lines(report));
    }

    [Fact]
    public void TheDateOfTheHeadersSourceDataHasNoTime()
    {
        const string Input = "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SOUR A\n2 DATA B\n3 DATE 27 MAR 2022\n4 TIME 15:47\n1 DATE 28 MAR 2022\n2 TIME 16:00\n0 TRLR\n";

        var (output, report) = Convert(Input, GedcomSpecVersion.Gedcom551);

        Assert.DoesNotContain("15:47", output, StringComparison.Ordinal);
        Assert.Contains("1 DATE 28 MAR 2022\n2 TIME 16:00\n", output, StringComparison.Ordinal);
        Assert.Contains(Lines(report), l => l.EndsWith(" HEAD.SOUR.DATA.DATE.TIME NotInTargetVersion Dropped", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("0 @I1@ INDI\n1 BIRT\n2 PLAC Here\n3 MAP\n4 LATI N1\n4 LONG E1\n")]
    [InlineData("0 @I1@ INDI\n1 EVEN x\n2 TYPE y\n2 PLAC Here\n3 FORM Town\n")]
    [InlineData("0 @I1@ INDI\n1 CHAN\n2 DATE 27 MAR 2022\n3 TIME 15:47\n")]
    public void TheSameElsewhereStays(string lines)
    {
        var (output, report) = Convert(Head70 + lines + "0 TRLR\n", GedcomSpecVersion.Gedcom551);

        Assert.EndsWith(lines + "0 TRLR\n", output, StringComparison.Ordinal);
        Assert.Empty(report.Entries);
    }

    // The change of version is no reason to drop what the source had as an extension already.
    [Theory]
    [InlineData("0 @I1@ INDI\n1 OBJE @O1@\n2 FILE a.jpg\n2 FORM jpg\n2 NOTE hello\n", "0 @I1@ INDI\n1 OBJE @O1@\n2 _FILE a.jpg\n2 _FORM jpg\n2 _NOTE hello\n")]
    [InlineData("0 @I1@ INDI\n1 BAPL\n2 PLAC Here\n3 FONE x\n4 TYPE y\n3 ROMN r\n", "0 @I1@ INDI\n1 BAPL\n2 PLAC Here\n3 _FONE x\n4 TYPE y\n3 _ROMN r\n")]
    public void AnExtensionOfTheSourceStaysOne(string lines, string expected)
    {
        var (output, report) = Convert(Head70 + lines + "0 TRLR\n", GedcomSpecVersion.Gedcom551);

        Assert.EndsWith(expected + "0 TRLR\n", output, StringComparison.Ordinal);
        Assert.All(report.Entries, e => Assert.Equal(ConversionAction.KeptAsExtension, e.Action));
    }

    // Only a conversion: a 5.5.1 file that has them is read and written as it was.
    [Fact]
    public void ACopyOfA551DocumentKeepsThem()
    {
        const string Lines551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n"
            + "0 @I1@ INDI\n1 BAPL\n2 PLAC Here\n3 MAP\n4 LATI N1\n4 LONG E1\n0 TRLR\n";

        var (output, report) = Convert(Lines551, GedcomSpecVersion.Gedcom551);

        Assert.EndsWith("2 PLAC Here\n3 MAP\n4 LATI N1\n4 LONG E1\n0 TRLR\n", output, StringComparison.Ordinal);
        Assert.Empty(report.Entries);
    }

    private static IEnumerable<string> Lines(ConversionReport report) =>
        report.Entries.Select(e => (e.RecordXref ?? "-") + " " + e.TagPath + " " + e.Code + " " + e.Action);
}
