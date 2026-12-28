using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Xunit;
using static Gedcom.Vector.Tests.Conversion.ConversionTestHelper;

namespace Gedcom.Vector.Tests.Conversion;

/// <summary>
/// What a conversion does with a structure that the source held as an extension although its tag has no leading
/// underscore: an unknown tag, a standard tag at a place where the source version does not define it, or a payload of the
/// wrong kind.
/// </summary>
public class SourceExtensionConversionTests
{
    private const string Head551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n";
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n";

    public static TheoryData<GedcomSpecVersion, DowngradeStrategy> Conversions() => new()
    {
        { GedcomSpecVersion.Gedcom551, DowngradeStrategy.ReportAndDrop },
        { GedcomSpecVersion.Gedcom551, DowngradeStrategy.ReportAndKeepAsExtension },
        { GedcomSpecVersion.Gedcom70, DowngradeStrategy.ReportAndDrop },
        { GedcomSpecVersion.Gedcom70, DowngradeStrategy.ReportAndKeepAsExtension },
    };

    [Theory]
    [MemberData(nameof(Conversions))]
    public void OneThatTheTargetDoesNotDefineGetsAnUnderscoreWhateverTheStrategy(GedcomSpecVersion from, DowngradeStrategy strategy)
    {
        // An unknown tag, and a FAMC with text instead of a pointer.
        var (output, report) = Convert(Head(from) + "0 @I1@ INDI\n1 FOO x\n2 BAR y\n3 BAZ\n1 FAMC text\n2 NOTE z\n0 TRLR\n", Other(from), strategy);

        Assert.Contains("0 @I1@ INDI\n1 _FOO x\n2 BAR y\n3 BAZ\n1 _FAMC text\n2 NOTE z\n0 TRLR\n", output, StringComparison.Ordinal);
        Assert.Equal(["@I1@ INDI.FOO KeptAsExtension KeptAsExtension", "@I1@ INDI.FAMC KeptAsExtension KeptAsExtension"], Lines(report));
        Assert.Contains("its value is not allowed there", report.Entries[1].Message, StringComparison.Ordinal);
        Assert.Empty(report.Diagnostics);
    }

    [Fact]
    public void AnAssociationUnderAnEventIsConvertedLikeAnyOther()
    {
        const string input = Head551 + "0 @I1@ INDI\n1 BIRT\n2 ASSO @I2@\n3 RELA Witness\n3 SOUR Parish register\n3 FOO x\n0 @I2@ INDI\n0 TRLR\n";

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70);

        Assert.Contains("1 BIRT\n2 ASSO @I2@\n3 ROLE OTHER\n4 PHRASE Witness\n3 SOUR @S1@\n3 _FOO x\n0 @I2@ INDI\n", output, StringComparison.Ordinal);
        Assert.Contains("0 @S1@ SOUR\n1 TITL Parish register\n", output, StringComparison.Ordinal);
        Assert.Contains("@S1@ SOUR RecordCreated Transformed", Lines(report));
        Assert.Contains("@I1@ INDI.BIRT.ASSO.FOO KeptAsExtension KeptAsExtension", Lines(report));
        Assert.DoesNotContain(report.Entries, e => e.TagPath == "INDI.BIRT.ASSO");
        Assert.Empty(report.Diagnostics);
    }

    // In 5.5.1 each is a pointer or has no value, in 7.0 a pointer.
    [Theory]
    [MemberData(nameof(Conversions))]
    public void ARepositoryOrAnObjectWithTextIsKept(GedcomSpecVersion from, DowngradeStrategy strategy)
    {
        const string records = "0 @S1@ SOUR\n1 REPO City archive\n2 CALN 5\n3 MEDI Book\n1 OBJE Portrait\n2 FILE my cat.jpg\n3 FORM jpg\n0 @I1@ INDI\n1 OBJE Portrait\n0 TRLR\n";

        var (output, report) = Convert(Head(from) + records, Other(from), strategy);

        var kept = records.Replace("1 REPO", "1 _REPO", StringComparison.Ordinal).Replace("1 OBJE", "1 _OBJE", StringComparison.Ordinal);
        Assert.EndsWith(kept, output, StringComparison.Ordinal);
        Assert.Equal(
            ["@S1@ SOUR.REPO KeptAsExtension KeptAsExtension", "@S1@ SOUR.OBJE KeptAsExtension KeptAsExtension", "@I1@ INDI.OBJE KeptAsExtension KeptAsExtension"],
            Lines(report));
        Assert.All(report.Entries, e => Assert.Contains("its value is not allowed there", e.Message, StringComparison.Ordinal));
        Assert.Empty(report.Diagnostics);
    }

    // The other version allows one, and the parent has it already, under the same tag or one that becomes it.
    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551, "1 ASSO @I1@\n2 RELA x\n2 ROLE GODP\n", "1 ASSO @I1@\n2 ROLE OTHER\n3 PHRASE x\n2 _ROLE GODP\n", "INDI.ASSO.ROLE")]
    [InlineData(GedcomSpecVersion.Gedcom551, "1 ASSO @I1@\n2 ROLE godp\n2 RELA x\n", "1 ASSO @I1@\n2 ROLE OTHER\n3 PHRASE x\n2 _ROLE godp\n", "INDI.ASSO.ROLE")]
    [InlineData(GedcomSpecVersion.Gedcom551, "1 NAME A\n2 ROMN B\n3 LANG ja\n", "1 NAME A\n2 TRAN B\n3 LANG und-Latn\n3 _LANG ja\n", "INDI.NAME.TRAN.LANG")]
    [InlineData(GedcomSpecVersion.Gedcom70, "1 ASSO @I1@\n2 ROLE GODP\n2 RELA x\n", "1 ASSO @I1@\n2 RELA GODP\n2 _RELA x\n", "INDI.ASSO.RELA")]
    [InlineData(GedcomSpecVersion.Gedcom70, "1 NAME A\n2 TRAN B\n3 LANG ja-Latn\n3 TYPE romaji\n", "1 NAME A\n2 ROMN B\n3 TYPE ja-Latn\n3 _TYPE romaji\n", "INDI.NAME.ROMN.TYPE")]
    public void ASecondOneOfWhatTheParentHasIsKept(GedcomSpecVersion from, string lines, string expected, string tagPath)
    {
        foreach (var strategy in new[] { DowngradeStrategy.ReportAndDrop, DowngradeStrategy.ReportAndKeepAsExtension })
        {
            var (output, report) = Convert(Head(from) + "0 @I1@ INDI\n" + lines + "0 TRLR\n", Other(from), strategy);

            Assert.EndsWith("0 @I1@ INDI\n" + expected + "0 TRLR\n", output, StringComparison.Ordinal);
            var entry = Assert.Single(report.Entries, e => e.TagPath == tagPath);
            Assert.Equal((GedcomDiagnosticCode.KeptAsExtension, ConversionAction.KeptAsExtension), (entry.Code, entry.Action));
            Assert.Contains("one is allowed there", entry.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(report.Diagnostics, d => d.Code == GedcomDiagnosticCode.CardinalityExceeded);
        }
    }

    [Theory]
    [InlineData("3 MEDI photo\n3 TYPE audio\n", "3 MEDI PHOTO\n3 _TYPE audio\n")]
    [InlineData("3 TYPE audio\n3 MEDI photo\n", "3 _TYPE audio\n3 MEDI PHOTO\n")]
    public void AFormThatHasAMediumKeepsItsType(string lines, string expected)
    {
        var (output, report) = Convert(Head551 + "0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM image/jpeg\n" + lines + "0 TRLR\n", GedcomSpecVersion.Gedcom70);

        Assert.EndsWith("\n2 FORM image/jpeg\n" + expected + "0 TRLR\n", output, StringComparison.Ordinal);
        Assert.Equal(
            ["@O1@ OBJE.FILE.FORM.MEDI ValueRewritten Transformed", "@O1@ OBJE.FILE.FORM.TYPE KeptAsExtension KeptAsExtension"],
            Lines(report).Order(StringComparer.Ordinal));
    }

    // The same to 5.5.1, where the two tags name one medium. An OTHER, which 5.5.1 does not have, leaves room for the TYPE.
    [Theory]
    [InlineData("3 MEDI PHOTO\n3 TYPE audio\n", "3 MEDI photo\n3 _TYPE audio\n")]
    [InlineData("3 TYPE audio\n3 MEDI PHOTO\n", "3 _TYPE audio\n3 MEDI photo\n")]
    [InlineData("3 MEDI OTHER\n3 TYPE audio\n", "3 TYPE audio\n")]
    public void AFormOf70ThatHasAMediumKeepsItsType(string lines, string expected)
    {
        var (output, report) = Convert(Head(GedcomSpecVersion.Gedcom70) + "0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM image/jpeg\n" + lines + "0 TRLR\n", GedcomSpecVersion.Gedcom551);

        Assert.Contains("\n2 FORM jpg\n" + expected + "0 ", output, StringComparison.Ordinal);
        Assert.Equal(
            expected.Contains("_TYPE", StringComparison.Ordinal) ? 1 : 0,
            report.Entries.Count(e => e is { TagPath: "OBJE.FILE.FORM.TYPE", Code: GedcomDiagnosticCode.KeptAsExtension } && e.Message.Contains("one is allowed there", StringComparison.Ordinal)));
        Assert.DoesNotContain(report.Diagnostics, d => d.Code == GedcomDiagnosticCode.CardinalityExceeded);
    }

    [Theory]
    [InlineData("1 ASSO @I1@\n2 RELA x\n3 PHRASE own\n", "1 ASSO @I1@\n2 ROLE OTHER\n3 PHRASE own; x\n")]
    [InlineData("1 SOUR @S1@\n2 EVEN BIRT\n3 ROLE (x)\n4 PHRASE own\n", "1 SOUR @S1@\n2 EVEN BIRT\n3 ROLE OTHER\n4 PHRASE own; x\n")]
    public void APhraseThatIsThereTakesTheText(string lines, string expected)
    {
        var (output, report) = Convert(Head551 + "0 @S1@ SOUR\n0 @I1@ INDI\n" + lines + "0 TRLR\n", GedcomSpecVersion.Gedcom70);

        Assert.EndsWith("0 @I1@ INDI\n" + expected + "0 TRLR\n", output, StringComparison.Ordinal);
        Assert.Single(report.Entries);
        Assert.Empty(report.Diagnostics);
    }

    [Fact]
    public void RepeatsOfTheSourceStay()
    {
        // Two of a tag the source version defines, two of one it does not.
        const string lines = "1 SOUR @S1@\n2 PAGE a\n2 PAGE b\n1 ASSO @I1@\n2 ROLE GODP\n2 ROLE CLERGY\n";

        var (output, report) = Convert(Head551 + "0 @S1@ SOUR\n0 @I1@ INDI\n" + lines + "0 TRLR\n", GedcomSpecVersion.Gedcom70);

        Assert.EndsWith("0 @I1@ INDI\n" + lines + "0 TRLR\n", output, StringComparison.Ordinal);
        Assert.Empty(report.Entries);
    }

    [Fact]
    public void ATranslationOfAFileIsConvertedLikeTheFile()
    {
        const string input = Head551 + "0 @O1@ OBJE\n1 FILE my cat.jpg\n2 FORM jpg\n2 TRAN small\\my cat.png\n3 FORM png\n0 TRLR\n";

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70);

        Assert.Contains("1 FILE my%20cat.jpg\n2 FORM image/jpeg\n2 TRAN small/my%20cat.png\n3 FORM image/png\n", output, StringComparison.Ordinal);
        Assert.Equal(
            ["@O1@ OBJE.FILE", "@O1@ OBJE.FILE.FORM", "@O1@ OBJE.FILE.TRAN", "@O1@ OBJE.FILE.TRAN.FORM"],
            report.Entries.Select(e => e.RecordXref + " " + e.TagPath).Order(StringComparer.Ordinal));
        Assert.All(report.Entries, e => Assert.Equal(GedcomDiagnosticCode.ValueRewritten, e.Code));
    }

    [Fact]
    public void AFileTranslationThatFiveFiveOneDoesNotHaveHasOneEntry()
    {
        const string input = Head70 + "0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM image/x\n2 TRAN my%20cat.png\n3 FORM image/png\n0 TRLR\n";

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom551, DowngradeStrategy.ReportAndKeepAsExtension);

        Assert.Contains("\n2 _TRAN my%20cat.png\n3 FORM image/png\n", output, StringComparison.Ordinal);
        Assert.DoesNotContain(report.Entries, e => e.TagPath == "OBJE.FILE.TRAN" && e.Code == GedcomDiagnosticCode.ValueRewritten);
    }

    [Fact]
    public void ADroppedOrRenamedOneLeavesItsSiblingsInOrder()
    {
        // 7.0 has RESN on an object, 5.5.1 does not; the value is in neither version.
        const string input = Head551 + "0 @O1@ OBJE\n1 RESN none\n1 FILE a.jpg\n2 FORM image/jpeg\n1 RESN locked\n1 RESN privacy, none\n0 TRLR\n";

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70);

        Assert.Contains("\n1 _RESN none\n", output, StringComparison.Ordinal);
        Assert.Contains("\n1 RESN LOCKED\n", output, StringComparison.Ordinal);
        Assert.Contains("\n1 RESN PRIVACY\n1 _RESN none\n", output, StringComparison.Ordinal);
        Assert.Equal(2, report.Entries.Count(e => e.TagPath == "OBJE.RESN" && e.Code == GedcomDiagnosticCode.KeptAsExtension));
    }

    [Fact]
    public void WhatFiveFiveOneDefinesIsConvertedThere()
    {
        // In a 7.0 file: an AFN, which only 5.5.1 has, a citation with text, and an embedded object.
        const string input = Head70 + "0 @I1@ INDI\n1 AFN 12-A\n1 SOUR Parish register\n2 PAGE 4\n1 OBJE\n2 FILE my%20cat.jpg\n3 FORM image/jpeg\n0 TRLR\n";

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom551);

        Assert.Contains("\n1 AFN 12-A\n", output, StringComparison.Ordinal);
        Assert.Contains("\n1 SOUR Parish register\n2 PAGE 4\n", output, StringComparison.Ordinal);
        Assert.Contains("\n1 OBJE\n2 FILE my cat.jpg\n", output, StringComparison.Ordinal);
        Assert.DoesNotContain(report.Entries, e => e.Action != ConversionAction.Transformed);
    }

    [Theory]
    [MemberData(nameof(Conversions))]
    public void ALevelZeroRecordKeepsItsXref(GedcomSpecVersion from, DowngradeStrategy strategy)
    {
        var (output, report) = Convert(Head(from) + "0 @X1@ XXX text\n1 NAME y\n0 @I1@ INDI\n1 _LINK @X1@\n0 TRLR\n", Other(from), strategy);

        Assert.Contains("0 @X1@ _XXX text\n1 NAME y\n", output, StringComparison.Ordinal);
        Assert.Contains("1 _LINK @X1@\n", output, StringComparison.Ordinal);
        Assert.Equal(["@X1@ XXX KeptAsExtension KeptAsExtension"], Lines(report));
    }

    [Theory]
    [MemberData(nameof(Conversions))]
    public void NothingBelowAnExtensionChanges(GedcomSpecVersion from, DowngradeStrategy strategy)
    {
        const string record = "0 @I1@ INDI\n1 _X a\n2 FOO b\n2 SEX male\n3 NOTE @I1@\n1 FOO c\n2 SEX male\n2 NOTE one\n3 CONT two\n2 BAR @@start\n2 BAZ @VOID@\n2 _Y\n3 QUX @I1@\n";

        var (output, report) = Convert(Head(from) + record + "0 TRLR\n", Other(from), strategy);

        Assert.Contains(record.Replace("1 FOO", "1 _FOO", StringComparison.Ordinal), output, StringComparison.Ordinal);
        Assert.Equal(["@I1@ INDI.FOO KeptAsExtension KeptAsExtension"], Lines(report));
    }

    [Fact]
    public void XrefsBelowOneAreRenamedLikeThoseBelowAnyExtension()
    {
        const string input = Head551 + "0 @i-1@ INDI\n1 _X @i-1@\n1 FOO @i-1@\n2 BAR @i-1@\n3 BAZ @none-1@\n0 TRLR\n";

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70);

        Assert.Contains("0 @I_1@ INDI\n1 _X @I_1@\n1 _FOO @I_1@\n2 BAR @I_1@\n3 BAZ @X1@\n", output, StringComparison.Ordinal);
        Assert.Equal(1, report.Entries.Count(e => e.Code == GedcomDiagnosticCode.KeptAsExtension));
        Assert.Equal(2, report.Entries.Count(e => e.Code == GedcomDiagnosticCode.XrefRenamed));
    }

    // A tag that an underscore does not make an extension tag, text with no tag and the trailer stay as they are.
    [Theory]
    [InlineData("1 foo x\n")]
    [InlineData("1 A-B x\n")]
    public void ATagThatWouldNotBeAnExtensionTagStays(string line)
    {
        var (output, report) = Convert(Head551 + "0 @I1@ INDI\n" + line + "0 TRLR\n", GedcomSpecVersion.Gedcom70);

        Assert.Contains("0 @I1@ INDI\n" + line, output, StringComparison.Ordinal);
        Assert.Empty(report.Entries);
    }

    [Fact]
    public void FiveFiveOneAllowsLowerCaseInAnExtensionTag()
    {
        var (output, _) = Convert(Head70 + "0 @I1@ INDI\n1 foo x\n0 TRLR\n", GedcomSpecVersion.Gedcom551);

        Assert.Contains("1 _foo x\n", output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    public void TheHeaderTheTrailerAndTextWithoutATagStay(GedcomSpecVersion from)
    {
        var (output, report) = Convert(Head(from) + "0 @I1@ INDI\n1 @X9@\n0 TRLR text\n", Other(from));

        Assert.Contains("0 @I1@ INDI\n1 @X9@\n", output, StringComparison.Ordinal);
        Assert.Contains("\n0 TRLR text\n", output, StringComparison.Ordinal);
        Assert.DoesNotContain("_TRLR", output, StringComparison.Ordinal);
        Assert.Empty(report.Entries);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    public void NothingIsLostAndEachIsReportedOnce(GedcomSpecVersion from)
    {
        // What the public corpus has: tags programs put where the version does not define them.
        const string records = "0 @I1@ INDI\n1 BIRT\n2 RIN MH:1\n2 PLAC Town\n3 NICK T\n1 EVEN x\n2 TYPE y\n2 RIN MH:2\n3 NOTE a\n4 CONT b\n"
            + "1 ALIA Ann /Lee/\n0 @S1@ SOUR\n1 TITL T\n1 NAME Register\n2 TYPE z\n1 CLAW\n2 RIN 3\n0 @R1@ REPO\n1 NAME R\n1 WIFE\n2 AGE 3y\n";

        var (output, report) = Convert(Head(from) + records + "0 TRLR\n", Other(from));

        var start = output.IndexOf("0 @I1@ INDI\n", StringComparison.Ordinal);
        Assert.Equal(records + "0 TRLR\n", output[start..].Replace("_", "", StringComparison.Ordinal));
        Assert.Equal(
            [
                "@I1@ INDI.ALIA", "@I1@ INDI.BIRT.PLAC.NICK", "@I1@ INDI.BIRT.RIN", "@I1@ INDI.EVEN.RIN",
                "@R1@ REPO.WIFE", "@S1@ SOUR.CLAW", "@S1@ SOUR.NAME",
            ],
            report.Entries.Select(e => e.RecordXref + " " + e.TagPath).Order(StringComparer.Ordinal));
        Assert.All(report.Entries, e => Assert.Equal(GedcomDiagnosticCode.KeptAsExtension, e.Code));
        Assert.Equal(report.Entries.Count, output[start..].Count(static c => c == '_'));

        var again = Convert(output, from);
        Assert.Empty(again.Report.Entries);
    }

    private static string Head(GedcomSpecVersion version) => version == GedcomSpecVersion.Gedcom551 ? Head551 : Head70;

    private static GedcomSpecVersion Other(GedcomSpecVersion version) =>
        version == GedcomSpecVersion.Gedcom551 ? GedcomSpecVersion.Gedcom70 : GedcomSpecVersion.Gedcom551;

    private static string[] Lines(ConversionReport report) =>
        report.Entries.Select(e => e.RecordXref + " " + e.TagPath + " " + e.Code + " " + e.Action).ToArray();
}
