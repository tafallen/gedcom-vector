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
        + "0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM image/jpeg\n0 @U1@ SUBM\n1 NAME N\n0 TRLR\n";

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
}
