using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Tests.Parsing;
using Xunit;

namespace Gedcom.Vector.Tests.Conversion;

/// <summary>Conversion of structures nested below level 100, which the model keeps as extensions (Plan 6b Ruling 6).</summary>
public class DeepConversionTests
{
    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void AConversionReportsAStructureKeptForItsDepthOnce(GedcomSpecVersion target)
    {
        var document = ConversionTestHelper.Read(DeepInput.NoteSourceChain70(103));
        var result = GedcomVersionConverter.Convert(document, target);

        var diagnostic = Assert.Single(result.Report.Diagnostics, d => d.Code == GedcomDiagnosticCode.NestingTooDeep);
        Assert.Equal("@I1@", diagnostic.RecordXref);
        Assert.DoesNotContain("Note", diagnostic.Message, StringComparison.Ordinal);
        Assert.Empty(result.Document.Diagnostics);
    }

    [Fact]
    public void AConversionLeavesStructuresBelowLevelOneHundredAsWritten()
    {
        // 5.5.1 holds a note with citations as a NOTE record, so each modelled note of the chain becomes one (50 notes,
        // at levels 1 to 99). The note at level 101 is not converted: it stays as written, with its substructures,
        // under the citation it belongs to, now in the record made for the note at level 99.
        var document = ConversionTestHelper.Read(DeepInput.NoteSourceChain70(103));
        var result = GedcomVersionConverter.Convert(document, GedcomSpecVersion.Gedcom551);
        Assert.Equal(50, result.Report.Entries.Count(e => e.Code == GedcomDiagnosticCode.RecordCreated && e.TagPath.EndsWith("NOTE", StringComparison.Ordinal)));

        var lines = ConversionTestHelper.Write(result.Document, GedcomSpecVersion.Gedcom551, out _).Split('\n');
        var at = Array.FindIndex(lines, l => l.EndsWith(" NOTE Note 101", StringComparison.Ordinal));
        var level = int.Parse(lines[at].AsSpan(0, lines[at].IndexOf(' ', StringComparison.Ordinal)), System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal((level + 1) + " SOUR @S1@", lines[at + 1]);
        Assert.Equal((level + 2) + " NOTE Note 103", lines[at + 2]);
        Assert.Equal("0 @N1@ NOTE Note 99", lines[at - 2]);
    }

    [Fact]
    public void APointerBelowLevelOneHundredIsRenamed()
    {
        // Every record xref is valid in 7.0; only a pointer in an extension at level 103 is not, and it is renamed.
        var builder = new System.Text.StringBuilder("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n0 @I1@ INDI\n");
        for (var level = 1; level <= 102; level++)
        {
            builder.Append(level).Append(" _X\n");
        }

        var text = builder.Append("103 _PTR @i-2@\n0 TRLR\n").ToString();
        var result = GedcomVersionConverter.Convert(ConversionTestHelper.Read(text), GedcomSpecVersion.Gedcom70);
        var output = ConversionTestHelper.Write(result.Document, GedcomSpecVersion.Gedcom70, out _);
        Assert.Contains("\n103 _PTR @I_2@\n", output, StringComparison.Ordinal);
        var entry = Assert.Single(result.Report.Entries, e => e.Code == GedcomDiagnosticCode.XrefRenamed);
        Assert.Equal(104, entry.TagPath.Split('.').Length);
    }
}
