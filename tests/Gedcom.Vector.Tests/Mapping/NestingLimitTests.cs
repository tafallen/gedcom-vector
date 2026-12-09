using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Tests.Conversion;
using Gedcom.Vector.Tests.Parsing;
using Xunit;

namespace Gedcom.Vector.Tests.Mapping;

/// <summary>Plan 6b Ruling 6: the model holds structures down to level 100; deeper ones are kept whole as extensions.</summary>
public class NestingLimitTests
{
    // The chain starts on line 6: lines 1 to 5 are the header, the source and the individual.
    private const int FirstChainLine = 6;

    [Fact]
    public void StructuresBelowLevelOneHundredAreKept()
    {
        var text = DeepInput.NoteSourceChain70(103);
        var document = ConversionTestHelper.Read(text);

        // Levels 1 to 100 are modelled: notes at odd levels, citations at even ones.
        GedcomElement element = document.Individuals[0].Notes[0];
        for (var level = 2; level <= 100; level++)
        {
            element = level % 2 == 0 ? ((NoteStructure)element).Citations[0] : ((SourceCitation)element).Notes[0];
            Assert.Equal(0, element.SourceOrder);
        }

        // Level 101 is the citation's only extension, kept whole with its two levels below.
        var citation = Assert.IsType<SourceCitation>(element);
        Assert.Empty(citation.Notes);
        var kept = Assert.Single(citation.Extensions).Structure;
        Assert.Equal("NOTE", kept.Tag);
        Assert.Equal("Note 101", kept.Value);
        Assert.Equal("SOUR", kept.Children[0].Tag);
        Assert.Equal("NOTE", kept.Children[0].Children[0].Tag);

        var diagnostic = Assert.Single(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.NestingTooDeep);
        Assert.Equal(GedcomDiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(FirstChainLine + 100, diagnostic.Line);
        Assert.Equal("@I1@", diagnostic.RecordXref);
        Assert.Equal("INDI" + string.Concat(Enumerable.Range(1, 101).Select(l => l % 2 == 1 ? ".NOTE" : ".SOUR")), diagnostic.TagPath);
        Assert.DoesNotContain("Note", diagnostic.Message, StringComparison.Ordinal);

        Assert.Equal(text, ConversionTestHelper.Write(document, GedcomSpecVersion.Gedcom70, out var written));
        Assert.Empty(written);
    }

    [Fact]
    public void AStructureAtLevelOneHundredIsModelled()
    {
        var document = ConversionTestHelper.Read(DeepInput.NoteSourceChain70(100));
        Assert.DoesNotContain(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.NestingTooDeep);
    }

    [Fact]
    public void EachStructureKeptForItsDepthIsReportedOnce()
    {
        // Two level-101 structures under one parent, and a scalar at level 101 under another: three warnings, one per
        // structure kept, none for what lies below them.
        var lines = new System.Text.StringBuilder("0 HEAD\n1 GEDC\n2 VERS 7.0\n0 @S1@ SOUR\n0 @I1@ INDI\n");
        for (var level = 1; level <= 100; level++)
        {
            lines.Append(level).Append(level % 2 == 1 ? " NOTE n\n" : " SOUR @S1@\n");
        }

        lines.Append("101 NOTE a\n102 SOUR @S1@\n103 NOTE b\n101 NOTE c\n101 PAGE 5\n0 TRLR\n");
        var text = lines.ToString();
        var document = ConversionTestHelper.Read(text);
        Assert.Equal(3, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.NestingTooDeep));
        Assert.Equal(text, ConversionTestHelper.Write(document, GedcomSpecVersion.Gedcom70, out _));
    }
}
