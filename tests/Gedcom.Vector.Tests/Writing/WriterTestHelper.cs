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
    /// <see cref="NormaliseRewrittenHeader"/>, on a copy: <paramref name="document"/> is not changed), asserts that
    /// <see cref="GedcomDocumentComparer"/> finds no difference and that a second write is identical.
    /// </summary>
    internal static (string Text, IReadOnlyList<GedcomDiagnostic> Diagnostics, GedcomDocument Reread) WriteAndReread(GedcomDocument document, GedcomWriteOptions? options = null)
    {
        var text = GedcomDocumentWriter.WriteToString(document, options ?? Lf, out var result);
        var reread = Read(text);
        var expected = NormaliseRewrittenHeader(document, reread, result.Diagnostics);
        var differences = GedcomDocumentComparer.Compare(expected, reread);
        Assert.True(differences.Count == 0, GedcomDocumentComparer.Describe(differences));
        var second = GedcomDocumentWriter.WriteToString(reread, options ?? Lf, out _);
        Assert.Equal(text, second);
        return (text, result.Diagnostics, reread);
    }

    /// <summary>
    /// Returns <paramref name="original"/> as the comparer should expect it after a write that raised
    /// <paramref name="diagnostics"/>: where the write added or changed a header member and reported it with
    /// <see cref="GedcomDiagnosticCode.HeaderValueRewritten"/> (Ruling 7), that member is taken from
    /// <paramref name="reread"/>, by exact tag path: <c>HEAD.GEDC.VERS</c> (the format version, or the whole format when
    /// the original had none), <c>HEAD.GEDC.FORM</c> (the form, or the whole format) and <c>HEAD.CHAR</c> (the character
    /// set and its version). <paramref name="original"/> is not changed: with any 4001 the result is a shallow copy of it
    /// with a copy of its header (and of the header's format), so it shares every record. A 4001 at any other path
    /// throws, naming the path only.
    /// </summary>
    internal static GedcomDocument NormaliseRewrittenHeader(GedcomDocument original, GedcomDocument reread, IReadOnlyList<GedcomDiagnostic> diagnostics)
    {
        if (!diagnostics.Any(d => d.Code == GedcomDiagnosticCode.HeaderValueRewritten))
        {
            return original;
        }

        var expected = ShallowCopy(original);
        var header = ShallowCopy(original.Header);
        if (header.Format is { } originalFormat)
        {
            header.Format = ShallowCopy(originalFormat);
        }

        expected.Header = header;
        foreach (var diagnostic in diagnostics)
        {
            if (diagnostic.Code != GedcomDiagnosticCode.HeaderValueRewritten)
            {
                continue;
            }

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

        return expected;
    }

    // A member-wise copy: the copy's reference members (lists, nested elements) are the original's.
    private static T ShallowCopy<T>(T value)
        where T : class =>
        (T)MemberwiseCloneMethod.Invoke(value, null)!;

    private static readonly System.Reflection.MethodInfo MemberwiseCloneMethod =
        typeof(object).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

    /// <summary>Asserts that reading <paramref name="input"/> and writing it again gives it back exactly, with no diagnostic from the write.</summary>
    internal static GedcomDocument AssertRoundTrip(string input)
    {
        var (text, diagnostics, reread) = WriteAndReread(Read(input));
        Assert.Equal(input, text);
        Assert.True(diagnostics.Count == 0, string.Join(", ", diagnostics.Select(d => d.Code + " at " + d.TagPath)));
        return reread;
    }
}
