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

    /// <summary>
    /// Writes <paramref name="document"/>, re-reads the output, normalises the header lines the write rewrote (Ruling 7,
    /// <see cref="NormaliseRewrittenHeader"/>; this changes <paramref name="document"/>), asserts that
    /// <see cref="GedcomDocumentComparer"/> finds no difference and that a second write is identical.
    /// </summary>
    internal static (string Text, IReadOnlyList<GedcomDiagnostic> Diagnostics, GedcomDocument Reread) WriteAndReread(GedcomDocument document, GedcomWriteOptions? options = null)
    {
        var text = GedcomDocumentWriter.WriteToString(document, options ?? Lf, out var result);
        var reread = Read(text);
        NormaliseRewrittenHeader(document, reread, result.Diagnostics);
        var differences = GedcomDocumentComparer.Compare(document, reread);
        Assert.True(differences.Count == 0, GedcomDocumentComparer.Describe(differences));
        var second = GedcomDocumentWriter.WriteToString(reread, options ?? Lf, out _);
        Assert.Equal(text, second);
        return (text, result.Diagnostics, reread);
    }

    /// <summary>
    /// Copies into <paramref name="original"/>, from <paramref name="reread"/>, each header member the write added or
    /// changed and reported with <see cref="GedcomDiagnosticCode.HeaderValueRewritten"/> (Ruling 7), by exact tag path:
    /// <c>HEAD.GEDC.VERS</c> (the format version, or the whole format when the original had none),
    /// <c>HEAD.GEDC.FORM</c> (the form, or the whole format) and <c>HEAD.CHAR</c> (the character set and its version).
    /// A 4001 at any other path throws, naming the path only.
    /// </summary>
    internal static void NormaliseRewrittenHeader(GedcomDocument original, GedcomDocument reread, IReadOnlyList<GedcomDiagnostic> diagnostics)
    {
        foreach (var diagnostic in diagnostics)
        {
            if (diagnostic.Code != GedcomDiagnosticCode.HeaderValueRewritten)
            {
                continue;
            }

            var header = original.Header;
            switch (diagnostic.TagPath)
            {
                case "HEAD.GEDC.VERS" or "HEAD.GEDC.FORM" when header.Format is null:
                    header.Format = reread.Header.Format;
                    break;
                case "HEAD.GEDC.VERS" when header.Format is { } format:
                    format.Version = reread.Header.Format?.Version;
                    break;
                case "HEAD.GEDC.FORM" when header.Format is { } format:
                    format.Form = reread.Header.Format?.Form;
                    break;
                case "HEAD.CHAR":
                    header.CharacterSet = reread.Header.CharacterSet;
                    header.CharacterSetVersion = reread.Header.CharacterSetVersion;
                    break;
                default:
                    throw new InvalidOperationException("No normalisation for a rewritten header line at " + diagnostic.TagPath + ".");
            }
        }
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
