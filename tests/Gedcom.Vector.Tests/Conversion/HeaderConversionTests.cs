using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Xunit;
using static Gedcom.Vector.Tests.Conversion.ConversionTestHelper;

namespace Gedcom.Vector.Tests.Conversion;

public class HeaderConversionTests
{
    private const string Head551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n";
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n";

    private const string Submission551 =
        Head551 + "1 SUBM @U1@\n1 SUBN @N1@\n1 FILE family.ged\n"
        + "0 @U1@ SUBM\n1 NAME N\n0 @N1@ SUBN\n1 ANCE 3\n0 TRLR\n";

    [Fact]
    public void ACodeBuiltDocumentConverts()
    {
        var document = new GedcomDocument { SourceVersion = GedcomSpecVersion.Gedcom70 };
        document.Individuals.Add(new Individual { Xref = "@I1@" });

        var result = GedcomVersionConverter.Convert(document, GedcomSpecVersion.Gedcom551);

        var submitter = Assert.Single(result.Document.Submitters);
        Assert.Equal("Unknown", submitter.Name);
        Assert.Equal(submitter.Xref, result.Document.Header.SubmitterXref);
        Assert.Equal("@U1@", submitter.Xref);
        Assert.Equal("LINEAGE-LINKED", result.Document.Header.Format?.Form?.Name);
        Assert.Equal("UTF-8", result.Document.Header.CharacterSet);
        var entry = Assert.Single(result.Report.Entries);
        Assert.Equal(GedcomDiagnosticCode.RecordCreated, entry.Code);
        Assert.Equal("@U1@", entry.RecordXref);
        Assert.Equal("SUBM", entry.TagPath);
        Assert.Contains("SUBM", entry.Message, StringComparison.Ordinal);
        Assert.Empty(result.Report.Diagnostics);
    }

    [Fact]
    public void AHeaderWithoutSubmitterPointsToTheFirstSubmitterRecord()
    {
        var (output, report) = Convert(Head70 + "0 @A1@ SUBM\n1 NAME N\n0 TRLR\n", GedcomSpecVersion.Gedcom551);

        Assert.Contains("\n1 SUBM @A1@\n", output, StringComparison.Ordinal);
        Assert.DoesNotContain("Unknown", output, StringComparison.Ordinal);
        var entry = Assert.Single(report.Entries);
        Assert.Null(entry.RecordXref);
        Assert.Equal("HEAD.SUBM", entry.TagPath);
        Assert.Equal(GedcomDiagnosticCode.HeaderValueRewritten, entry.Code);
        Assert.Equal(ConversionAction.Transformed, entry.Action);
        Assert.Contains("SUBM", entry.Message, StringComparison.Ordinal);
        Assert.Empty(report.Diagnostics);
    }

    [Fact]
    public void SubmissionStructuresAreDroppedAndReportedForSeventy()
    {
        var (output, report) = Convert(Submission551, GedcomSpecVersion.Gedcom70);

        Assert.Equal(Head70 + "1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n", output);
        Assert.Equal(
            ["HEAD.SUBN", "HEAD.FILE", "SUBN"],
            report.Entries.Select(e => e.TagPath).ToArray());
        Assert.All(report.Entries, e => Assert.Equal(GedcomDiagnosticCode.NotInTargetVersion, e.Code));
        Assert.All(report.Entries, e => Assert.Equal(ConversionAction.Dropped, e.Action));
    }

    [Fact]
    public void SubmissionStructuresAreKeptAsExtensionsForSeventy()
    {
        var (output, report) = Convert(Submission551, GedcomSpecVersion.Gedcom70, DowngradeStrategy.ReportAndKeepAsExtension);

        Assert.Contains("\n1 _SUBN @N1@\n", output, StringComparison.Ordinal);
        Assert.Contains("\n1 _FILE family.ged\n", output, StringComparison.Ordinal);
        Assert.Contains("\n0 @N1@ _SUBN\n1 ANCE 3\n", output, StringComparison.Ordinal);
        Assert.Equal(3, report.Entries.Count);
        Assert.All(report.Entries, e => Assert.Equal(GedcomDiagnosticCode.KeptAsExtension, e.Code));
    }

    [Fact]
    public void AnUnknownGedcomFormIsKeptAsExtensionForSeventy()
    {
        const string input = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM EVENT-LINKED\n1 CHAR UTF-8\n0 TRLR\n";

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70, DowngradeStrategy.ReportAndKeepAsExtension);

        Assert.Contains("\n2 _FORM EVENT-LINKED\n", output, StringComparison.Ordinal);
        var entry = Assert.Single(report.Entries);
        Assert.Equal("HEAD.GEDC.FORM", entry.TagPath);
        Assert.Equal(GedcomDiagnosticCode.KeptAsExtension, entry.Code);
    }

    [Fact]
    public void TheStandardFormAndCharacterSetAreRemovedSilentlyWhateverTheStrategy()
    {
        const string input = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n2 VERS 1.0\n0 TRLR\n";

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70, DowngradeStrategy.ReportAndKeepAsExtension);

        Assert.Equal(Head70 + "0 TRLR\n", output);
        Assert.True(report.Entries.Count == 0, Describe(report.Entries));
    }

    [Theory]
    [InlineData("ANSEL")]
    [InlineData("ASCII")]
    public void AStandardCharacterSetIsRemovedSilently(string characterSet)
    {
        var input = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR " + characterSet + "\n2 VERS 1\n0 TRLR\n";

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70);

        Assert.Equal(Head70 + "0 TRLR\n", output);
        Assert.True(report.Entries.Count == 0, Describe(report.Entries));
    }

    [Fact]
    public void ANonStandardCharacterSetIsDroppedAndReportedForSeventy()
    {
        // The source declares ANSI, which the converter's own UTF-8 text cannot show: the rows still see it.
        const string Input = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR ANSI\n0 TRLR\n";

        var (output, report) = Convert(Input, GedcomSpecVersion.Gedcom70);

        Assert.Equal(Head70 + "0 TRLR\n", output);
        var entry = Assert.Single(report.Entries);
        Assert.Null(entry.RecordXref);
        Assert.Equal("HEAD.CHAR", entry.TagPath);
        Assert.Equal(GedcomDiagnosticCode.NotInTargetVersion, entry.Code);
        Assert.Equal(ConversionAction.Dropped, entry.Action);
    }

    [Fact]
    public void AStandardCharacterSetWithMoreThanItsVersionIsReported()
    {
        const string Input = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n2 VERS 1\n3 _X y\n0 TRLR\n";

        var (output, report) = Convert(Input, GedcomSpecVersion.Gedcom70);

        Assert.Equal(Head70 + "0 TRLR\n", output);
        var entry = Assert.Single(report.Entries);
        Assert.Equal(("HEAD.CHAR", GedcomDiagnosticCode.NotInTargetVersion, ConversionAction.Dropped), (entry.TagPath, entry.Code, entry.Action));

        var (kept, _) = Convert(Input, GedcomSpecVersion.Gedcom70, DowngradeStrategy.ReportAndKeepAsExtension);
        Assert.Contains("\n1 _CHAR UTF-8\n2 VERS 1\n3 _X y\n", kept, StringComparison.Ordinal);
    }

    [Fact]
    public void AStandardCharacterSetWithTwoVersionsIsReported()
    {
        const string Input = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n2 VERS 1\n2 VERS 2\n0 TRLR\n";

        var (output, report) = Convert(Input, GedcomSpecVersion.Gedcom70);

        Assert.Equal(Head70 + "0 TRLR\n", output);
        var entry = Assert.Single(report.Entries);
        Assert.Equal(("HEAD.CHAR", GedcomDiagnosticCode.NotInTargetVersion, ConversionAction.Dropped), (entry.TagPath, entry.Code, entry.Action));

        var (kept, keptReport) = Convert(Input, GedcomSpecVersion.Gedcom70, DowngradeStrategy.ReportAndKeepAsExtension);
        Assert.Contains("\n1 _CHAR UTF-8\n2 VERS 1\n2 VERS 2\n", kept, StringComparison.Ordinal);
        Assert.Equal(GedcomDiagnosticCode.KeptAsExtension, Assert.Single(keptReport.Entries).Code);
    }

    [Fact]
    public void ANonStandardCharacterSetIsKeptAsExtensionWithTheKeepStrategy()
    {
        const string Input = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR ANSI\n2 VERS 1252\n0 TRLR\n";

        var (output, report) = Convert(Input, GedcomSpecVersion.Gedcom70, DowngradeStrategy.ReportAndKeepAsExtension);

        Assert.Contains("\n1 _CHAR ANSI\n2 VERS 1252\n", output, StringComparison.Ordinal);
        var entry = Assert.Single(report.Entries);
        Assert.Equal("HEAD.CHAR", entry.TagPath);
        Assert.Equal(GedcomDiagnosticCode.KeptAsExtension, entry.Code);
    }

    [Fact]
    public void ConvertingToTheSameVersionKeepsTheDeclaredCharacterSet()
    {
        var source = Read("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR ANSI\n2 VERS 1252\n0 TRLR\n");

        var copy = GedcomVersionConverter.Convert(source, GedcomSpecVersion.Gedcom551).Document;

        Assert.Equal("ANSI", copy.Header.CharacterSet);
        Assert.Equal("1252", copy.Header.CharacterSetVersion);
    }

    [Fact]
    public void FiveFiveOneDeclaresTheCharacterSetOfTheSevenDocument()
    {
        var (output, result, writeDiagnostics) = ConvertAndWrite(Head70 + "1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n", GedcomSpecVersion.Gedcom551);

        Assert.Equal("UTF-8", result.Document.Header.CharacterSet);
        Assert.Contains("\n1 CHAR UTF-8\n", output, StringComparison.Ordinal);
        Assert.True(result.Report.Entries.Count == 0, Describe(result.Report.Entries));
        Assert.DoesNotContain(writeDiagnostics, d => d.Code == GedcomDiagnosticCode.HeaderValueRewritten);
    }

    [Fact]
    public void ACharacterSetTheSevenHeaderAlreadyHoldsIsNotAddedAgain()
    {
        // A 7.0 header has no CHAR; one that holds it anyway keeps it as written, and no second one is added.
        var (output, result, _) = ConvertAndWrite(Head70 + "1 CHAR UTF-8\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n", GedcomSpecVersion.Gedcom551);

        Assert.Equal("UTF-8", result.Document.Header.CharacterSet);
        Assert.Single(output.Split('\n'), line => line.StartsWith("1 CHAR", StringComparison.Ordinal));
    }

    // The converted document must be what reading its own 5.5.1 text gives, where no SCHMA declares a URI.
    [Theory]
    [InlineData(DowngradeStrategy.ReportAndDrop)]
    [InlineData(DowngradeStrategy.ReportAndKeepAsExtension)]
    public void TheUrisOfExtensionsGoWithTheSchema(DowngradeStrategy strategy)
    {
        var source = Read(Head70 + "1 SCHMA\n2 TAG _X https://example.com/x\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n1 _X a\n2 _Y b\n3 _X c\n0 _X\n0 TRLR\n");
        Assert.Equal("https://example.com/x", source.ExtensionRecords[0].Structure.ExtensionUri);

        var result = GedcomVersionConverter.Convert(source, GedcomSpecVersion.Gedcom551, strategy);

        var extension = result.Document.Submitters[0].Extensions[0].Structure;
        Assert.Null(extension.ExtensionUri);
        Assert.Null(extension.Children[0].Children[0].ExtensionUri);
        Assert.Null(result.Document.ExtensionRecords[0].Structure.ExtensionUri);
        Assert.Equal("HEAD.SCHMA", Assert.Single(result.Report.Entries).TagPath);

        // A copy in 7.0 keeps them, and the source is not changed.
        var copy = GedcomVersionConverter.Convert(source, GedcomSpecVersion.Gedcom70, strategy).Document;
        Assert.Equal("https://example.com/x", copy.ExtensionRecords[0].Structure.ExtensionUri);
        Assert.Equal("https://example.com/x", source.ExtensionRecords[0].Structure.ExtensionUri);
    }

    [Fact]
    public void TheSchemaIsDroppedAndReportedForFiveFiveOne()
    {
        const string input = Head70 + "1 SCHMA\n2 TAG _X https://example.com/x\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n";

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom551);

        Assert.DoesNotContain("SCHMA", output, StringComparison.Ordinal);
        Assert.DoesNotContain("TAG", output, StringComparison.Ordinal);
        var entry = Assert.Single(report.Entries);
        Assert.Equal("HEAD.SCHMA", entry.TagPath);
        Assert.Equal(GedcomDiagnosticCode.NotInTargetVersion, entry.Code);
        Assert.Equal(ConversionAction.Dropped, entry.Action);
    }

    [Fact]
    public void AnUnconvertibleLanguageIsKeptAsExtensionWithTheKeepStrategy()
    {
        const string input = Head551 + "1 LANG Klingon\n0 TRLR\n";

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70, DowngradeStrategy.ReportAndKeepAsExtension);

        Assert.Contains("\n1 _LANG Klingon\n", output, StringComparison.Ordinal);
        var entry = Assert.Single(report.Entries);
        Assert.Equal("HEAD.LANG", entry.TagPath);
        Assert.Equal(GedcomDiagnosticCode.KeptAsExtension, entry.Code);
        Assert.Equal(ConversionAction.KeptAsExtension, entry.Action);
    }

    [Fact]
    public void LanguageEntriesCarryTheirPathAndNoValue()
    {
        var (_, report) = Convert(Head551 + "0 @U1@ SUBM\n1 NAME N\n1 LANG English\n1 LANG Klingon\n0 TRLR\n", GedcomSpecVersion.Gedcom70);

        Assert.Equal(2, report.Entries.Count);
        Assert.All(report.Entries, e => Assert.Equal("@U1@", e.RecordXref));
        Assert.All(report.Entries, e => Assert.Equal("SUBM.LANG", e.TagPath));
        Assert.All(report.Entries, e => Assert.DoesNotContain("Klingon", e.Message, StringComparison.Ordinal));
        Assert.All(report.Entries, e => Assert.DoesNotContain("English", e.Message, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("zh", "Mandrin")]
    [InlineData("zh-Hans", "Mandrin")]
    [InlineData("nb", "Norwegian")]
    [InlineData("nn", "Norwegian")]
    [InlineData("hr", "Serbo_Croa")]
    [InlineData("bs", "Serbo_Croa")]
    public void ASevenTagWithNoExactNameTakesTheNearestFiveFiveOneName(string tag, string name)
    {
        var (output, report) = Convert(Head70 + "1 SUBM @U1@\n1 LANG " + tag + "\n0 @U1@ SUBM\n1 NAME N\n1 LANG " + tag + "\n0 TRLR\n", GedcomSpecVersion.Gedcom551);

        Assert.Contains("\n1 LANG " + name + "\n", output, StringComparison.Ordinal);
        Assert.Contains("\n1 NAME N\n1 LANG " + name + "\n", output, StringComparison.Ordinal);
        Assert.Equal(["HEAD.LANG", "SUBM.LANG"], report.Entries.Select(e => e.TagPath).ToArray());
        Assert.All(report.Entries, e => Assert.Equal(GedcomDiagnosticCode.ValueRewritten, e.Code));
        Assert.All(report.Entries, e => Assert.Equal(ConversionAction.Transformed, e.Action));
        Assert.All(report.Entries, e => Assert.Contains(" " + tag.Split('-')[0] + " ", e.Message, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("zh-yue")]
    [InlineData("yue")]
    public void CantoneseTagsMapToCantonese(string tag)
    {
        var (output, report) = Convert(Head70 + "1 SUBM @U1@\n1 LANG " + tag + "\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n", GedcomSpecVersion.Gedcom551);

        Assert.Contains("\n1 LANG Cantonese\n", output, StringComparison.Ordinal);
        var entry = Assert.Single(report.Entries);
        Assert.Equal("HEAD.LANG", entry.TagPath);
        Assert.Equal(GedcomDiagnosticCode.ValueRewritten, entry.Code);
        Assert.Equal(ConversionAction.Transformed, entry.Action);
        Assert.DoesNotContain("nearest", entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(" zh ", entry.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Mandrin", "cmn")]
    [InlineData("Norwegian", "no")]
    [InlineData("Serbo_Croa", "hbs")]
    public void TheApproximateNamesKeepTheirTagsFromFiveFiveOne(string name, string tag)
    {
        var (output, _) = Convert(Head551 + "1 LANG " + name + "\n0 TRLR\n", GedcomSpecVersion.Gedcom70);

        Assert.Contains("\n1 LANG " + tag + "\n", output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("English", "en")]
    [InlineData("ENGLISH", "en")]
    [InlineData("german", "de")]
    [InlineData("Anglo-Saxon", "ang")]
    [InlineData("Catalan_Spn", "ca")]
    [InlineData("Serbo_Croa", "hbs")]
    [InlineData("Yiddish", "yi")]
    public void LanguageNamesConvertToTags(string name, string tag)
    {
        Assert.True(LanguageTable.TryToBcp47(name, out var converted));
        Assert.Equal(tag, converted);
    }

    [Theory]
    [InlineData("en", "English")]
    [InlineData("en-GB", "English")]
    [InlineData("EN-gb", "English")]
    [InlineData("ca", "Catalan")]
    [InlineData("zh-yue", "Cantonese")]
    [InlineData("ZH-YUE", "Cantonese")]
    [InlineData("zh-yue-HK", null)]
    [InlineData("yue-Hant", "Cantonese")]
    [InlineData("tlh", null)]
    [InlineData("", null)]
    public void LanguageTagsConvertToNamesByTheirPrimarySubtag(string tag, string? name)
    {
        Assert.Equal(name is not null, LanguageTable.TryTo551(tag, out var converted));
        Assert.Equal(name, converted);
    }

    [Theory]
    [InlineData("Lapp")]
    [InlineData("Pahari")]
    [InlineData("Prakrit")]
    [InlineData("Wendic")]
    [InlineData("Klingon")]
    public void LanguageNamesWithoutACodeAreNotInTheTable(string name) =>
        Assert.False(LanguageTable.TryToBcp47(name, out _));

    [Fact]
    public void EveryLanguageNameRoundTrips()
    {
        Assert.Equal(83, LanguageTable.All.Count);
        foreach (var (name, tag) in LanguageTable.All)
        {
            Assert.True(LanguageTable.TryToBcp47(name, out var converted), name);
            Assert.Equal(tag, converted);
            Assert.True(LanguageTable.TryTo551(tag, out var back), tag);
            Assert.True(LanguageTable.TryToBcp47(back, out var again), back);
            Assert.Equal(tag, again);
        }
    }
}
