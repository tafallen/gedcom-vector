using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Tests.Conversion;
using Gedcom.Vector.Tests.Parsing;
using Xunit;

namespace Gedcom.Vector.Tests.Writing;

/// <summary>Modelled elements built in code below level 100, which reading never produces (Plan 6b Ruling 6).</summary>
public class DeepModelWriterTests
{
    [Fact]
    public void AnElementAtLevelOneHundredIsWritten()
    {
        var document = Chain(100);
        var text = ConversionTestHelper.Write(document, GedcomSpecVersion.Gedcom70, out var diagnostics);
        Assert.Contains("\n99 NOTE Secret 99\n100 SOUR @S1@\n0 @S1@ SOUR\n", text, StringComparison.Ordinal);
        Assert.All(diagnostics, d => Assert.Equal(GedcomDiagnosticCode.HeaderValueRewritten, d.Code));
    }

    [Fact]
    public void AnElementBelowLevelOneHundredIsNotWrittenOnASmallStack()
    {
        var document = Chain(999);
        InvalidOperationException? thrown = null;
        DeepInput.RunOnSmallStack(() => thrown = Assert.Throws<InvalidOperationException>(() => ConversionTestHelper.Write(document, GedcomSpecVersion.Gedcom70, out _)));
        Assert.NotNull(thrown);
        Assert.Contains("NOTE element under INDI.NOTE.SOUR", thrown.Message, StringComparison.Ordinal);
        Assert.Contains("in record @I1@", thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Secret", thrown.Message, StringComparison.Ordinal);
    }

    // An individual with a chain of notes (odd levels) and citations (even levels) down to depth.
    private static GedcomDocument Chain(int depth)
    {
        var document = new GedcomDocument { SourceVersion = GedcomSpecVersion.Gedcom70 };
        document.Sources.Add(new SourceRecord { Xref = "@S1@" });
        var individual = new Individual { Xref = "@I1@" };
        document.Individuals.Add(individual);
        var note = new NoteStructure { Text = "Secret 1" };
        individual.Notes.Add(note);
        for (var level = 2; level <= depth; level += 2)
        {
            var citation = new SourceCitation { SourceXref = "@S1@" };
            note.Citations.Add(citation);
            if (level == depth)
            {
                break;
            }

            note = new NoteStructure { Text = "Secret " + (level + 1) };
            citation.Notes.Add(note);
        }

        return document;
    }
}
