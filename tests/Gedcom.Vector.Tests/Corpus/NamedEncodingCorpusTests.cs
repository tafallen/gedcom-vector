using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Tests.Writing;
using Gedcom.Vector.Writing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Gedcom.Vector.Tests.Corpus;

/// <summary>The public corpus files with Windows-1250 text, of which four declare ANSI and one ANSEL.</summary>
public class NamedEncodingCorpusTests
{
    [SkippableTheory]
    [InlineData("anonymised/brotherskeeper-5.5-w1250.ged")]
    [InlineData("anonymised/brotherskeeper-5.5.1-w1250.ged")]
    [InlineData("anonymised/brotherskeeper-ansel-w1250.ged")]
    [InlineData("anonymised/familyhistorian-5.5.1-w1250.ged")]
    [InlineData("anonymised/geneanet-5.5.1-w1250.ged")]
    public void Windows1250FilesReadWithTheirEncodingNamed(string path)
    {
        Skip.If(PublicCorpus.Present.All(f => f.Path != path), "The file is not present. Run tools/Get-Corpus.ps1.");
        var bytes = PublicCorpus.ReadBytes(path);

        Assert.False(HasTheLetters(bytes, null), path + " has the letters without the name.");
        Assert.True(HasTheLetters(bytes, "windows-1250"), path + " is misread with the name.");
    }

    // The letter that every one of these files has and Windows-1252 does not, with nothing lost.
    private static bool HasTheLetters(byte[] bytes, string? encodingName)
    {
        var options = Options.Create(new GedcomImportOptions { EncodingName = encodingName });
        var document = new GedcomImportAdapter(NullLogger<GedcomImportAdapter>.Instance, options).Parse(new MemoryStream(bytes));
        var text = GedcomDocumentWriter.WriteToString(document, WriterTestHelper.Lf, out _);
        return text.Contains('č') && !text.Contains('\uFFFD')
            && document.Diagnostics.All(d => d.Code != GedcomDiagnosticCode.UndecodableText);
    }
}
