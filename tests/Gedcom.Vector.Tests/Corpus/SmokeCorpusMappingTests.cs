using System.Globalization;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Parsing;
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

            // Mapping diagnostics (3001-3009) must never be Errors. Reader-level (1xxx/2xxx) codes are out of scope.
            foreach (var diagnostic in document.Diagnostics)
            {
                var code = (int)diagnostic.Code;
                Assert.False(
                    code is >= 3001 and <= 3009 && diagnostic.Severity == GedcomDiagnosticSeverity.Error,
                    name + ": mapping Error GV" + code.ToString(CultureInfo.InvariantCulture)
                        + " record " + (diagnostic.RecordXref ?? "-"));
            }

            // Every record left in ExtensionRecords is an underscore-tagged extension or a tagless placeholder.
            foreach (var record in document.ExtensionRecords)
            {
                var tag = record.Structure.Tag;
                var allowed = tag.Length == 0 || tag[0] == '_';
                Assert.True(
                    allowed,
                    name + ": standard record left unmapped, xref " + (record.Structure.Xref ?? "-")
                        + " tag " + (LineAccountingTests.TagOf(record.Structure)));
            }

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
}
