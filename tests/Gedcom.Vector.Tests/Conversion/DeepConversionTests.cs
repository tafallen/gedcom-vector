using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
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
        // Every record xref is valid in 7.0; only a pointer in an extension at level 103, to no record, is not: it is renamed.
        var builder = new System.Text.StringBuilder("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n0 @I1@ INDI\n");
        for (var level = 1; level <= 102; level++)
        {
            builder.Append(level).Append(" _X\n");
        }

        var text = builder.Append("103 _PTR @i-2@\n0 TRLR\n").ToString();
        var result = GedcomVersionConverter.Convert(ConversionTestHelper.Read(text), GedcomSpecVersion.Gedcom70);
        var output = ConversionTestHelper.Write(result.Document, GedcomSpecVersion.Gedcom70, out _);
        Assert.Contains("\n103 _PTR @X1@\n", output, StringComparison.Ordinal);
        var entry = Assert.Single(result.Report.Entries, e => e.Code == GedcomDiagnosticCode.XrefRenamed);
        Assert.Equal(104, entry.TagPath.Split('.').Length);
    }

    [Fact]
    public void TheModelledPartsOfAScalarAtLevelOneHundredAreConvertedAsAtAnyDepth()
    {
        // A DATE at level 100 holds its TIME and PHRASE at level 101 as parts of its value, as the read keeps them: a
        // copy models them, and a conversion handles them exactly as it does a date near the top of the file.
        var deep = DatedChain(98);
        Assert.DoesNotContain(ConversionTestHelper.Read(deep).Diagnostics, d => d.Code == GedcomDiagnosticCode.NestingTooDeep);

        var copy = GedcomVersionConverter.Convert(ConversionTestHelper.Read(deep), GedcomSpecVersion.Gedcom70);
        Assert.DoesNotContain(copy.Report.Diagnostics, d => d.Code == GedcomDiagnosticCode.NestingTooDeep);
        GedcomElement element = copy.Document.Individuals[0].Notes[0];
        for (var level = 2; level <= 98; level++)
        {
            element = level % 2 == 0 ? ((NoteStructure)element).Citations[0] : ((SourceCitation)element).Notes[0];
        }

        var date = ((SourceCitation)element).Data!.Date!;
        Assert.NotNull(date.Time);
        Assert.Equal("p", date.Phrase);

        var deepResult = GedcomVersionConverter.Convert(ConversionTestHelper.Read(deep), GedcomSpecVersion.Gedcom551);
        var shallowResult = GedcomVersionConverter.Convert(ConversionTestHelper.Read(DatedChain(2)), GedcomSpecVersion.Gedcom551);
        Assert.DoesNotContain(deepResult.Report.Diagnostics, d => d.Code is GedcomDiagnosticCode.NestingTooDeep or GedcomDiagnosticCode.UnexpectedSubstructure);
        Assert.Equal(DateEntries(shallowResult.Report), DateEntries(deepResult.Report));
        Assert.Equal(DateDiagnostics(shallowResult.Report), DateDiagnostics(deepResult.Report));
        Assert.Equal(
            DateLines(ConversionTestHelper.Write(shallowResult.Document, GedcomSpecVersion.Gedcom551, out _)),
            DateLines(ConversionTestHelper.Write(deepResult.Document, GedcomSpecVersion.Gedcom551, out _)));
    }

    [Fact]
    public void ALongValueAtTheDeepestLevelGivesNoLineLengthNoteInAConversion()
    {
        // The converter's own 5.5.1 text cannot fold a line at level 999, but it reads it back whole: nothing reaches
        // the caller longer than it was, so the internal write's 4004 is not the caller's concern.
        var builder = new System.Text.StringBuilder("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n0 @I1@ INDI\n");
        for (var level = 1; level < 999; level++)
        {
            builder.Append(level).Append(" _X\n");
        }

        var value = new string('a', 200) + " " + new string('b', 200);
        var text = builder.Append("999 _X ").Append(value).Append("\n0 TRLR\n").ToString();
        DeepInput.RunOnSmallStack(() =>
        {
            var result = GedcomVersionConverter.Convert(ConversionTestHelper.Read(text), GedcomSpecVersion.Gedcom70);
            Assert.DoesNotContain(result.Report.Diagnostics, d => d.Code == GedcomDiagnosticCode.LineLengthExceeded);
            Assert.Contains("\n999 _X " + value + "\n", ConversionTestHelper.Write(result.Document, GedcomSpecVersion.Gedcom70, out _), StringComparison.Ordinal);
        });
    }

    // The 7.0 NOTE/SOUR chain down to a citation at citationLevel, whose DATA holds a DATE with a TIME and a PHRASE.
    private static string DatedChain(int citationLevel)
    {
        var builder = new System.Text.StringBuilder("0 HEAD\n1 GEDC\n2 VERS 7.0\n0 @S1@ SOUR\n0 @I1@ INDI\n");
        for (var level = 1; level <= citationLevel; level++)
        {
            builder.Append(level).Append(level % 2 == 1 ? " NOTE n\n" : " SOUR @S1@\n");
        }

        var data = citationLevel + 1;
        return builder.Append(data).Append(" DATA\n")
            .Append(data + 1).Append(" DATE 1 JAN 2000\n")
            .Append(data + 2).Append(" TIME 10:00\n")
            .Append(data + 2).Append(" PHRASE p\n0 TRLR\n").ToString();
    }

    private static string DateEntries(ConversionReport report) => string.Join(
        "\n",
        report.Entries.Where(e => e.TagPath.Contains(".DATA.DATE", StringComparison.Ordinal))
            .Select(e => e.TagPath[(e.TagPath.IndexOf(".DATA.DATE", StringComparison.Ordinal) + 1)..] + " " + e.Code + " " + e.Action));

    private static string DateDiagnostics(ConversionReport report) => string.Join(
        "\n",
        report.Diagnostics.Where(d => d.TagPath?.Contains(".DATA.DATE", StringComparison.Ordinal) == true).Select(d => d.Code));

    // The DATA line and the lines under it, with the DATA line's level taken as 0.
    private static string DateLines(string text)
    {
        var lines = text.Split('\n');
        var at = Array.FindIndex(lines, l => l.EndsWith(" DATA", StringComparison.Ordinal));
        Assert.True(at >= 0, "No DATA line.");
        var dataLevel = int.Parse(lines[at].AsSpan(0, lines[at].IndexOf(' ', StringComparison.Ordinal)), System.Globalization.CultureInfo.InvariantCulture);
        var result = new List<string>();
        for (var i = at; i < lines.Length; i++)
        {
            var space = lines[i].IndexOf(' ', StringComparison.Ordinal);
            var level = int.Parse(lines[i].AsSpan(0, space), System.Globalization.CultureInfo.InvariantCulture);
            if (i > at && level <= dataLevel)
            {
                break;
            }

            result.Add((level - dataLevel) + lines[i][space..]);
        }

        return string.Join("\n", result);
    }
}
