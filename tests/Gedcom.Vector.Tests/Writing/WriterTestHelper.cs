using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Writing;
using Xunit;

namespace Gedcom.Vector.Tests.Writing;

/// <summary>Reads text, writes it in the same version with LF line ends and reads the output back.</summary>
internal static class WriterTestHelper
{
    internal static readonly GedcomWriteOptions Lf = new() { LineEnding = GedcomLineEnding.Lf };

    internal static GedcomDocument Read(string text)
    {
        using var stream = new MemoryStream(new UTF8Encoding(false).GetBytes(text));
        return GedcomDocumentReader.Read(stream, new GedcomReadOptions()).Document;
    }

    /// <summary>Writes <paramref name="document"/>, re-reads the output and asserts that a second write is identical.</summary>
    internal static (string Text, IReadOnlyList<GedcomDiagnostic> Diagnostics, GedcomDocument Reread) WriteAndReread(GedcomDocument document, GedcomWriteOptions? options = null)
    {
        var text = GedcomDocumentWriter.WriteToString(document, options ?? Lf, out var result);
        var reread = Read(text);
        var second = GedcomDocumentWriter.WriteToString(reread, options ?? Lf, out _);
        Assert.Equal(text, second);
        return (text, result.Diagnostics, reread);
    }

    /// <summary>Asserts that reading <paramref name="input"/> and writing it again gives it back exactly, with no diagnostic from the write.</summary>
    internal static GedcomDocument AssertRoundTrip(string input)
    {
        var (text, diagnostics, reread) = WriteAndReread(Read(input));
        Assert.Equal(input, text);
        Assert.True(diagnostics.Count == 0, string.Join(", ", diagnostics.Select(d => d.Code + " at " + d.TagPath)));
        return reread;
    }
}
