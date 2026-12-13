using System.Globalization;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Tests.Conversion;
using Xunit;
using Xunit.Abstractions;

namespace Gedcom.Vector.Tests.Corpus;

public class SmokeCorpusMappingTests(ITestOutputHelper output)
{
    [Fact]
    public void SmokeCorpusMapsEveryStandardRecord()
    {
        var files = CorpusPaths.SmokeFiles();
        Assert.NotEmpty(files);
        foreach (var file in files)
        {
            var name = Path.GetFileName(file);
            GedcomReadResult result;
            using (var stream = File.OpenRead(file))
            {
                result = GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = true });
            }

            var document = result.Document;
            var failure = MappingFailure(document);
            Assert.True(failure is null, name + ": " + failure);

            var mapped = document.Individuals.Count + document.Families.Count + document.Sources.Count
                + document.Repositories.Count + document.SharedNotes.Count + document.Multimedia.Count
                + document.Submitters.Count + (document.Submission is null ? 0 : 1);
            var errors = document.Diagnostics.Count(d => d.Severity == GedcomDiagnosticSeverity.Error);
            var warnings = document.Diagnostics.Count(d => d.Severity == GedcomDiagnosticSeverity.Warning);
            var infos = document.Diagnostics.Count(d => d.Severity == GedcomDiagnosticSeverity.Info);
            output.WriteLine(
                $"{name}: mapped {mapped}, extension {document.ExtensionRecords.Count}, diagnostics error {errors} warning {warnings} info {infos}");
        }
    }

    [Theory]
    [MemberData(nameof(PublicCorpus.PresentFiles), MemberType = typeof(PublicCorpus))]
    public void PublicCorpusMapsEveryStandardRecord(string path) =>
        ExpectedFailures.Run(path, ExpectedFailures.Mapping, () => MappingFailure(PublicCorpus.ReadDocument(path)));

    [Fact]
    public void EveryUnmappedRecordIsNamedWithoutItsXrefWhenThatCanBeAName()
    {
        var document = ConversionTestHelper.Read("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n0 @X1@ XXX\n0 @John Smith@ YYY\n0 _ZZZ\n0 ZZZ\n0 TRLR\n");

        Assert.Equal(
            "standard record left unmapped, line 4 xref @X1@ tag XXX; standard record left unmapped, line 5 xref - tag YYY; standard record left unmapped, line 7 xref - tag ZZZ",
            MappingFailure(document));
        Assert.Null(MappingFailure(ConversionTestHelper.Read("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n0 @I1@ INDI\n0 _ZZZ\n0 TRLR\n")));
    }

    // Null when every standard record was mapped without a mapping error, else every failure (no values).
    private static string? MappingFailure(GedcomDocument document)
    {
        var problems = new List<string>();

        // Mapping diagnostics (3001-3009) must never be Errors. Reader-level (1xxx/2xxx) codes are out of scope.
        foreach (var diagnostic in document.Diagnostics)
        {
            var code = (int)diagnostic.Code;
            if (code is >= 3001 and <= 3009 && diagnostic.Severity == GedcomDiagnosticSeverity.Error)
            {
                problems.Add("mapping Error GV" + code.ToString(CultureInfo.InvariantCulture) + " record " + (diagnostic.RecordXref ?? "-"));
            }
        }

        // Every record left in ExtensionRecords is an underscore-tagged extension or a tagless placeholder.
        foreach (var record in document.ExtensionRecords)
        {
            var tag = record.Structure.Tag;
            if (tag.Length != 0 && tag[0] != '_')
            {
                problems.Add("standard record left unmapped, line " + (record.Structure.SourceLine?.ToString(CultureInfo.InvariantCulture) ?? "?")
                    + " xref " + (DiagnosticArguments.SafeXref(record.Structure.Xref) ?? "-") + " tag " + LineAccountingTests.TagOf(record.Structure));
            }
        }

        return problems.Count == 0 ? null : string.Join("; ", problems);
    }

    [Theory]
    [InlineData("dates-551.ged", 21, 8)]
    [InlineData("dates-70.ged", 19, 7)]
    public void DateSmokeFilesAreClean(string fileName, int expectedDates, int expectedAges)
    {
        GedcomDocument document;
        using (var stream = File.OpenRead(CorpusPaths.SmokeFile(fileName)))
        {
            document = GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = true }).Document;
        }

        var codes = new List<int>();
        foreach (var diagnostic in document.Diagnostics)
        {
            codes.Add((int)diagnostic.Code);
        }

        for (var code = 3011; code <= 3014; code++)
        {
            Assert.DoesNotContain(code, codes);
        }

        Assert.Single(codes, code => code == 3015);

        var dates = 0;
        var ages = 0;
        foreach (var individual in document.Individuals)
        {
            foreach (var item in individual.Events)
            {
                dates += AssertDate(fileName, item.Detail.Date);
                ages += AssertAge(fileName, item.Age);
            }
        }

        foreach (var family in document.Families)
        {
            foreach (var item in family.Events)
            {
                dates += AssertDate(fileName, item.Detail.Date);
                ages += AssertAge(fileName, item.HusbandAge);
                ages += AssertAge(fileName, item.WifeAge);
            }
        }

        Assert.Equal(expectedDates, dates);
        Assert.Equal(expectedAges, ages);
    }

    private static int AssertDate(string fileName, GedcomDate? date)
    {
        if (date is null)
        {
            return 0;
        }

        Assert.True(
            date.Kind is not (GedcomDateKind.Unparsed or GedcomDateKind.Empty),
            fileName + ": date kind " + date.Kind);
        return 1;
    }

    private static int AssertAge(string fileName, GedcomAge? age)
    {
        if (age is null)
        {
            return 0;
        }

        Assert.True(age.Kind != GedcomAgeKind.Unparsed, fileName + ": age kind " + age.Kind);
        return 1;
    }
}
