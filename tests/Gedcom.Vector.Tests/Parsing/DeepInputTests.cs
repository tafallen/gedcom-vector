using System.Text;
using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Tests.Conversion;
using Gedcom.Vector.Writing;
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

    [Fact]
    public void LevelLessLinesAtTheDeepestLevelCanBeWritten()
    {
        // Lines without a level below a line at level 999 would continue its value at level 1000, which GEDCOM cannot
        // write; their text is kept in the value of its parent, at level 998, written with CONT lines at level 999.
        var builder = new StringBuilder("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n0 @I1@ INDI\n");
        for (var level = 1; level <= DeepestLevel; level++)
        {
            builder.Append(level).Append(" _X v").Append(level).Append('\n');
        }

        var text = builder.Append("Loose one\n\n  Loose two\n0 TRLR\n").ToString();
        DeepInput.RunOnSmallStack(() =>
        {
            var document = ConversionTestHelper.Read(text);
            Assert.Equal(2, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.LineWithoutLevel));
            var deepest = FindDeepest(document.Individuals[0].Extensions[0].Structure, out var parent);
            Assert.Equal("v999", deepest.Value);
            Assert.Equal("v998\nLoose one\n\n  Loose two", parent.Value);

            var written = ConversionTestHelper.Write(document, GedcomSpecVersion.Gedcom551, out _);
            Assert.Contains("998 _X v998\n999 CONT Loose one\n999 CONT\n999 CONT   Loose two\n999 _X v999\n", written, StringComparison.Ordinal);

            var reread = ConversionTestHelper.Read(written);
            Assert.DoesNotContain(reread.Diagnostics, d => d.Code is GedcomDiagnosticCode.LineWithoutLevel or GedcomDiagnosticCode.LineTooLong);
            Assert.Equal(written, ConversionTestHelper.Write(reread, GedcomSpecVersion.Gedcom551, out _));
        });
    }

    [Fact]
    public void ALevelLessLineAfterATaglessLineAtTheDeepestLevelCanBeWritten()
    {
        var builder = new StringBuilder("0 HEAD\n1 GEDC\n2 VERS 7.0\n0 @I1@ INDI\n");
        for (var level = 1; level < DeepestLevel; level++)
        {
            builder.Append(level).Append(" _X\n");
        }

        var text = builder.Append("999\nLoose\n0 TRLR\n").ToString();
        DeepInput.RunOnSmallStack(() =>
        {
            var document = ConversionTestHelper.Read(text);
            var written = ConversionTestHelper.Write(document, GedcomSpecVersion.Gedcom70, out _);
            Assert.Contains("998 _X\n999 CONT Loose\n999\n", written, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void ALongValueAtTheDeepestLevelIsNotFolded()
    {
        // A CONC line for it would need level 1000: the line is written whole, with the usual note that it is long.
        var builder = new StringBuilder("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n0 @I1@ INDI\n");
        for (var level = 1; level < DeepestLevel; level++)
        {
            builder.Append(level).Append(" _X\n");
        }

        var value = new string('a', 100) + " " + new string('b', 100);
        var text = builder.Append("999 _X ").Append(value).Append("\n0 TRLR\n").ToString();
        DeepInput.RunOnSmallStack(() =>
        {
            var document = ConversionTestHelper.Read(text);
            var written = GedcomDocumentWriter.WriteToString(
                document,
                new GedcomWriteOptions { TargetVersion = GedcomSpecVersion.Gedcom551, LineEnding = GedcomLineEnding.Lf, MaxLineLength = 80 },
                out var result);
            Assert.Contains("\n999 _X " + value + "\n", written, StringComparison.Ordinal);
            Assert.DoesNotContain(":", written, StringComparison.Ordinal);
            Assert.Contains(result.Diagnostics, d => d.Code == GedcomDiagnosticCode.LineLengthExceeded);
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

    private static GedcomStructure FindDeepest(GedcomStructure root, out GedcomStructure parent)
    {
        parent = root;
        var node = root;
        while (node.ChildCount > 0)
        {
            parent = node;
            node = node.Children[0];
        }

        return node;
    }
}
