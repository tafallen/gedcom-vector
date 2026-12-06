using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Tests.Writing;
using Xunit;
using static Gedcom.Vector.Tests.Conversion.ConversionTestHelper;

namespace Gedcom.Vector.Tests.Conversion;

public class ConverterPipelineTests
{
    private const string CropInput70 =
        "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n"
        + "0 @I1@ INDI\n1 OBJE @O1@\n2 CROP\n3 TOP 1\n"
        + "0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM image/png\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n";

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void ConvertingToTheSameVersionReturnsAnEqualDocumentAndAnEmptyReport(GedcomSpecVersion version)
    {
        for (var variant = 0; variant <= 1; variant++)
        {
            var source = Read(SpecFixture.Build(version, variant));

            var result = GedcomVersionConverter.Convert(source, version);

            Assert.NotSame(source, result.Document);
            Assert.Equal(version, result.Document.SourceVersion);
            var differences = GedcomDocumentComparer.Compare(source, result.Document);
            Assert.True(differences.Count == 0, GedcomDocumentComparer.Describe(differences));
            Assert.True(result.Report.Entries.Count == 0, Describe(result.Report.Entries));
            Assert.Equal(version, result.Report.From);
            Assert.Equal(version, result.Report.To);
        }
    }

    [Fact]
    public void ASeventyOnlyStructureIsDroppedAndReportedForFiveFiveOne()
    {
        var (output, report) = Convert(CropInput70, GedcomSpecVersion.Gedcom551);

        Assert.DoesNotContain("CROP", output, StringComparison.Ordinal);
        Assert.DoesNotContain(" TOP ", output, StringComparison.Ordinal);
        var entry = Assert.Single(report.Entries);
        Assert.Equal("@I1@", entry.RecordXref);
        Assert.Equal("INDI.OBJE.CROP", entry.TagPath);
        Assert.Equal(GedcomDiagnosticCode.NotInTargetVersion, entry.Code);
        Assert.Equal(ConversionAction.Dropped, entry.Action);
        Assert.Equal(GedcomSpecVersion.Gedcom70, report.From);
        Assert.Equal(GedcomSpecVersion.Gedcom551, report.To);
    }

    [Fact]
    public void KeepAsExtensionRenamesTheLostStructureAndKeepsItsChildren()
    {
        var (output, report) = Convert(CropInput70, GedcomSpecVersion.Gedcom551, DowngradeStrategy.ReportAndKeepAsExtension);

        Assert.Contains("1 OBJE @O1@\n2 _CROP\n3 TOP 1\n", output, StringComparison.Ordinal);
        var entry = Assert.Single(report.Entries);
        Assert.Equal("@I1@", entry.RecordXref);
        Assert.Equal("INDI.OBJE.CROP", entry.TagPath);
        Assert.Equal(GedcomDiagnosticCode.KeptAsExtension, entry.Code);
        Assert.Equal(ConversionAction.KeptAsExtension, entry.Action);

        var reread = Read(output);
        var link = Assert.Single(Assert.Single(reread.Individuals).Media);
        var extension = Assert.Single(link.Extensions);
        Assert.Equal("_CROP", extension.Structure.Tag);
        Assert.Equal("TOP", Assert.Single(extension.Structure.Children).Tag);
    }

    [Fact]
    public void TheHeaderVersionIsTheTargetVersion()
    {
        var source = Read(SpecFixture.Build(GedcomSpecVersion.Gedcom551));

        var up = GedcomVersionConverter.Convert(source, GedcomSpecVersion.Gedcom70);
        Assert.Equal("7.0", up.Document.Header.Format?.Version);
        Assert.Equal(GedcomSpecVersion.Gedcom70, up.Document.SourceVersion);

        var down = GedcomVersionConverter.Convert(up.Document, GedcomSpecVersion.Gedcom551);
        Assert.Equal("5.5.1", down.Document.Header.Format?.Version);
        Assert.Equal(GedcomSpecVersion.Gedcom551, down.Document.SourceVersion);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551, GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom70, GedcomSpecVersion.Gedcom551)]
    public void ReportMessagesHoldNoValues(GedcomSpecVersion from, GedcomSpecVersion to)
    {
        var text = from == GedcomSpecVersion.Gedcom551
            ? "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n1 FILE Secretvalue\n1 SUBM @U1@\n"
                + "0 @U1@ SUBM\n1 NAME Secretvalue\n1 RFN Secretvalue\n"
                + "0 @I1@ INDI\n1 NAME Secretvalue /Secretvalue/\n1 RFN Secretvalue\n1 AFN Secretvalue\n1 NOTE Secretvalue\n0 TRLR\n"
            : "0 HEAD\n1 GEDC\n2 VERS 7.0\n"
                + "0 @I1@ INDI\n1 NAME Secretvalue /Secretvalue/\n2 TRAN Secretvalue\n3 LANG en\n1 UID Secretvalue\n"
                + "1 OBJE @O1@\n2 CROP\n3 TOP 1\n2 TITL Secretvalue\n"
                + "0 @O1@ OBJE\n1 FILE Secretvalue\n2 FORM image/jpeg\n0 TRLR\n";

        foreach (var strategy in new[] { DowngradeStrategy.ReportAndDrop, DowngradeStrategy.ReportAndKeepAsExtension })
        {
            var (_, report) = Convert(text, to, strategy);

            // The secret values sit in modelled structures the target version loses.
            var lostPaths = from == GedcomSpecVersion.Gedcom551
                ? new[] { "HEAD.FILE", "INDI.RFN", "INDI.AFN" }
                : ["INDI.NAME.TRAN", "INDI.UID"];
            foreach (var lost in lostPaths)
            {
                Assert.Contains(report.Entries, e => e.TagPath == lost);
            }
            foreach (var entry in report.Entries)
            {
                Assert.DoesNotContain("Secretvalue", entry.Message, StringComparison.Ordinal);
                Assert.DoesNotContain("Secretvalue", entry.TagPath, StringComparison.Ordinal);
                Assert.DoesNotContain("Secretvalue", entry.RecordXref ?? "", StringComparison.Ordinal);
            }

            foreach (var diagnostic in report.Diagnostics)
            {
                Assert.DoesNotContain("Secretvalue", diagnostic.Message, StringComparison.Ordinal);
                Assert.DoesNotContain("Secretvalue", diagnostic.TagPath ?? "", StringComparison.Ordinal);
            }
        }
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551, GedcomSpecVersion.Gedcom551)]
    [InlineData(GedcomSpecVersion.Gedcom70, GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551, GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom70, GedcomSpecVersion.Gedcom551)]
    public void StructuresTheSourceHeldAsExtensionsStayAsWritten(GedcomSpecVersion from, GedcomSpecVersion to)
    {
        // An unknown standard tag (UnmodelledStandardTag) and a FAMC with text instead of a pointer (InvalidPayload).
        var header = from == GedcomSpecVersion.Gedcom551
            ? "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n"
            : "0 HEAD\n1 GEDC\n2 VERS 7.0\n";
        var input = header + "0 @I1@ INDI\n1 FOO x\n2 BAR y\n1 FAMC text\n0 TRLR\n";
        var source = Read(input);
        Assert.Contains(source.Diagnostics, d => d.Code == GedcomDiagnosticCode.UnmodelledStandardTag);
        Assert.Contains(source.Diagnostics, d => d.Code == GedcomDiagnosticCode.InvalidPayload);

        foreach (var strategy in new[] { DowngradeStrategy.ReportAndDrop, DowngradeStrategy.ReportAndKeepAsExtension })
        {
            var (output, report) = Convert(input, to, strategy);

            Assert.Contains("0 @I1@ INDI\n1 FOO x\n2 BAR y\n1 FAMC text\n", output, StringComparison.Ordinal);
            Assert.DoesNotContain(report.Entries, e => e.TagPath.StartsWith("INDI", StringComparison.Ordinal));
            if (from == to)
            {
                Assert.True(report.Entries.Count == 0, Describe(report.Entries));
            }
        }
    }

    [Fact]
    public void ConvertingTwiceKeepsSourceExtensions()
    {
        var once = GedcomVersionConverter.Convert(Read("0 HEAD\n1 GEDC\n2 VERS 7.0\n0 @I1@ INDI\n1 FOO x\n1 FAMC text\n0 TRLR\n"), GedcomSpecVersion.Gedcom70);
        var twice = GedcomVersionConverter.Convert(once.Document, GedcomSpecVersion.Gedcom70);

        Assert.Empty(once.Report.Entries);
        Assert.Empty(twice.Report.Entries);
        var differences = GedcomDocumentComparer.Compare(once.Document, twice.Document);
        Assert.True(differences.Count == 0, GedcomDocumentComparer.Describe(differences));
        Assert.Equal(2, Assert.Single(twice.Document.Individuals).Extensions.Count);
    }

    [Fact]
    public void KeptExtensionsGetNoSchemaEntry()
    {
        const string input = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n1 FILE family.ged\n0 TRLR\n";

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70, DowngradeStrategy.ReportAndKeepAsExtension);

        Assert.Contains("\n1 _FILE family.ged\n", output, StringComparison.Ordinal);
        Assert.DoesNotContain("SCHMA", output, StringComparison.Ordinal);
        Assert.Contains(report.Entries, e => e.TagPath == "HEAD.FILE" && e.Code == GedcomDiagnosticCode.KeptAsExtension);
        var reread = Read(output);
        Assert.Contains(reread.Header.Extensions, e => e.Structure.Tag == "_FILE" && e.Structure.ExtensionUri is null);
    }

    [Fact]
    public void ReportEntriesHaveTheirCodesSeverityAndAMessage()
    {
        var (_, report) = Convert(CropInput70, GedcomSpecVersion.Gedcom551);

        var entry = Assert.Single(report.Entries);
        Assert.Contains("CROP", entry.Message, StringComparison.Ordinal);
        Assert.Equal(GedcomDiagnosticSeverity.Warning, DiagnosticMessages.For(entry.Code).Severity);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551, GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom70, GedcomSpecVersion.Gedcom551)]
    public void RefnWithATypeIsUnchangedAndUnreported(GedcomSpecVersion from, GedcomSpecVersion to)
    {
        var header = from == GedcomSpecVersion.Gedcom551
            ? "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 SUBM @U1@\n1 CHAR UTF-8\n"
            : "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n";
        var input = header + "0 @U1@ SUBM\n1 NAME N\n0 @I1@ INDI\n1 REFN R1\n2 TYPE kind\n0 TRLR\n";

        var (output, report) = Convert(input, to);

        Assert.Contains("0 @I1@ INDI\n1 REFN R1\n2 TYPE kind\n", output, StringComparison.Ordinal);
        Assert.True(report.Entries.Count == 0, Describe(report.Entries));
    }

    [Fact]
    public void AfnSurvivesAnUpgradeAndDowngrade()
    {
        const string input = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 SUBM @U1@\n1 CHAR UTF-8\n"
            + "0 @U1@ SUBM\n1 NAME N\n1 RFN srv:1\n0 @I1@ INDI\n1 RIN 9\n1 AFN 1234\n1 RFN srv:2\n0 @F1@ FAM\n1 RIN 8\n0 TRLR\n";

        var up = GedcomVersionConverter.Convert(Read(input), GedcomSpecVersion.Gedcom70);
        var down = GedcomVersionConverter.Convert(up.Document, GedcomSpecVersion.Gedcom551);

        Assert.Equal(5, up.Report.Entries.Count(e => e.Code == GedcomDiagnosticCode.IdentifierConverted));
        Assert.Equal(5, down.Report.Entries.Count(e => e.Code == GedcomDiagnosticCode.IdentifierConverted));
        Assert.DoesNotContain(down.Report.Entries, e => e.Code == GedcomDiagnosticCode.KeptAsExtension);
        var output = Write(down.Document, GedcomSpecVersion.Gedcom551, out _);
        Assert.Contains("0 @U1@ SUBM\n1 NAME N\n1 RFN srv:1\n", output, StringComparison.Ordinal);
        Assert.Contains("0 @I1@ INDI\n1 RIN 9\n1 AFN 1234\n1 RFN srv:2\n", output, StringComparison.Ordinal);
        Assert.Contains("0 @F1@ FAM\n1 RIN 8\n", output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UidAndExidAreKeptAsExtensionsWhateverTheStrategyAndReportedOnce(bool keepAsExtension)
    {
        var strategy = keepAsExtension ? DowngradeStrategy.ReportAndKeepAsExtension : DowngradeStrategy.ReportAndDrop;
        const string input = "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n"
            + "0 @I1@ INDI\n1 UID 11111111-2222-3333-4444-555555555555\n1 EXID abc\n2 TYPE https://example.com/t\n0 TRLR\n";

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom551, strategy);

        Assert.Contains("1 _UID 11111111-2222-3333-4444-555555555555\n", output, StringComparison.Ordinal);
        Assert.Contains("1 _EXID abc\n2 TYPE https://example.com/t\n", output, StringComparison.Ordinal);
        Assert.Equal(["@I1@ INDI.UID KeptAsExtension KeptAsExtension", "@I1@ INDI.EXID KeptAsExtension KeptAsExtension"], DescribeLines(report));
    }

    [Fact]
    public void ALongFiveFiveOneConcatenatedNoteConvertsInFullWithoutALineTooLong()
    {
        // 6,000 CONC lines of 200 characters join to more than the reader's 1,048,576 character line limit.
        const int pieces = 6_000;
        var piece = new string('x', 200);
        var builder = new System.Text.StringBuilder();
        builder.Append("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n");
        builder.Append("0 @N1@ NOTE ").Append(piece).Append('\n');
        for (var i = 1; i < pieces; i++)
        {
            builder.Append("1 CONC ").Append(piece).Append('\n');
        }

        builder.Append("0 TRLR\n");

        var (output, report) = Convert(builder.ToString(), GedcomSpecVersion.Gedcom70);

        Assert.DoesNotContain(report.Diagnostics, d => d.Code == GedcomDiagnosticCode.LineTooLong);
        var line = output.Split('\n').Single(l => l.StartsWith("0 @N1@ SNOTE ", StringComparison.Ordinal));
        Assert.Equal("0 @N1@ SNOTE ".Length + (pieces * piece.Length), line.Length);
    }

    [Fact]
    public void ALongSevenSingleLineValueConvertsInFull()
    {
        // 1,200,000 characters on one 7.0 line: more than the reader's default 1,048,576 character line limit.
        const int length = 1_200_000;
        var text = string.Create(length, 0, static (span, _) =>
        {
            for (var i = 0; i < span.Length; i++)
            {
                span[i] = i % 10 == 9 ? ' ' : (char)('a' + (i % 26));
            }
        });
        var document = new GedcomDocument { SourceVersion = GedcomSpecVersion.Gedcom70 };
        var individual = new Individual { Xref = "@I1@" };
        individual.Notes.Add(new NoteStructure { Text = text });
        document.Individuals.Add(individual);

        var result = GedcomVersionConverter.Convert(document, GedcomSpecVersion.Gedcom551);

        Assert.DoesNotContain(result.Report.Diagnostics, d => d.Code == GedcomDiagnosticCode.LineTooLong);
        Assert.Empty(result.Document.Diagnostics);
        var converted = Assert.Single(Assert.Single(result.Document.Individuals).Notes).Text;
        Assert.Equal(length, converted?.Length);
        Assert.True(string.Equals(text, converted, StringComparison.Ordinal), "The converted note differs from the source.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LostRestrictionItemsAreReportedWithTheStrategy(bool keepAsExtension)
    {
        var strategy = keepAsExtension ? DowngradeStrategy.ReportAndKeepAsExtension : DowngradeStrategy.ReportAndDrop;
        const string input = "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME N\n0 @I1@ INDI\n1 RESN CONFIDENTIAL, LOCKED\n0 TRLR\n";

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom551, strategy);

        if (keepAsExtension)
        {
            Assert.Contains("1 RESN confidential\n1 _RESN LOCKED\n", output, StringComparison.Ordinal);
            Assert.Equal(["@I1@ INDI.RESN ValueRewritten Transformed", "@I1@ INDI.RESN KeptAsExtension KeptAsExtension"], DescribeLines(report));
        }
        else
        {
            Assert.DoesNotContain("LOCKED", output, StringComparison.Ordinal);
            Assert.Equal(["@I1@ INDI.RESN ValueRewritten Transformed", "@I1@ INDI.RESN ValueNotConvertible Dropped"], DescribeLines(report));
        }
    }

    private static string[] DescribeLines(ConversionReport report) =>
        report.Entries.Select(e => e.RecordXref + " " + e.TagPath + " " + e.Code + " " + e.Action).ToArray();
}
