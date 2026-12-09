using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Tests.Conversion;
using Xunit;

namespace Gedcom.Vector.Tests.Parsing;

/// <summary>Deeply nested and damaged input: no crash on a small stack, no text lost, and every result writable.</summary>
public class DeepInputTests
{
    private const int DeepestLevel = 999;

    [Fact]
    public void DeepNestingRunsOnASmallStack()
    {
        var text = DeepInput.NoteSourceChain70(DeepestLevel);
        DeepInput.RunOnSmallStack(() =>
        {
            var document = ConversionTestHelper.Read(text);
            Assert.Single(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.NestingTooDeep);

            // Written in its own version, the file comes back line for line.
            var written = ConversionTestHelper.Write(document, GedcomSpecVersion.Gedcom70, out _);
            Assert.Equal(text, written);
            Assert.Equal(written, ConversionTestHelper.Write(ConversionTestHelper.Read(written), GedcomSpecVersion.Gedcom70, out _));

            // Converted both ways, every note text and every citation stays.
            var to551 = GedcomVersionConverter.Convert(document, GedcomSpecVersion.Gedcom551);
            var written551 = ConversionTestHelper.Write(to551.Document, GedcomSpecVersion.Gedcom551, out _);
            AssertChainKept(written551, DeepestLevel, "@S1@");

            var back = GedcomVersionConverter.Convert(ConversionTestHelper.Read(written551), GedcomSpecVersion.Gedcom70);
            var written70 = ConversionTestHelper.Write(back.Document, GedcomSpecVersion.Gedcom70, out _);
            AssertChainKept(written70, DeepestLevel, "@S1@");
            AssertChainKept(ConversionTestHelper.Write(ConversionTestHelper.Read(written70), GedcomSpecVersion.Gedcom70, out _), DeepestLevel, "@S1@");
        });
    }

    [Fact]
    public void ADeepExtensionIsRenamedOnASmallStack()
    {
        // 5.5.1 holds the chain as an extension from level 3, and 7.0 does not allow its pointers: the conversion
        // renames every one of them, down to level 999.
        var text = DeepInput.NoteSourceChain551(DeepestLevel);
        DeepInput.RunOnSmallStack(() =>
        {
            var document = ConversionTestHelper.Read(text);
            var written = ConversionTestHelper.Write(document, GedcomSpecVersion.Gedcom551, out _);
            Assert.Equal(text, written);

            var to70 = GedcomVersionConverter.Convert(document, GedcomSpecVersion.Gedcom70);
            var written70 = ConversionTestHelper.Write(to70.Document, GedcomSpecVersion.Gedcom70, out _);
            Assert.DoesNotContain("@s-1@", written70, StringComparison.Ordinal);
            AssertChainKept(written70, DeepestLevel, "@S_1@");

            var back = GedcomVersionConverter.Convert(ConversionTestHelper.Read(written70), GedcomSpecVersion.Gedcom551);
            AssertChainKept(ConversionTestHelper.Write(back.Document, GedcomSpecVersion.Gedcom551, out _), DeepestLevel, "@S_1@");
        });
    }

    // Every line of the chain is written once: each note text, and a citation of the source for each other line.
    private static void AssertChainKept(string text, int depth, string source)
    {
        var notes = new HashSet<string>(StringComparer.Ordinal);
        var citations = 0;
        foreach (var line in text.Split('\n'))
        {
            var at = line.IndexOf(" Note ", StringComparison.Ordinal);
            if (at >= 0)
            {
                var number = int.Parse(line.AsSpan(at + 6), System.Globalization.CultureInfo.InvariantCulture);
                Assert.InRange(number, 1, depth);
                Assert.True(notes.Add(line[(at + 1)..]), "A note text is written twice.");
            }

            if (line.EndsWith("SOUR " + source, StringComparison.Ordinal))
            {
                citations++;
            }
        }

        Assert.True(notes.Count + citations == depth, "The chain has " + depth + " lines; " + notes.Count + " notes and " + citations + " citations were written.");
    }
}
