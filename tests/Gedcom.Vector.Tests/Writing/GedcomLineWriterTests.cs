using System.Text;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;
using Xunit;

namespace Gedcom.Vector.Tests.Writing;

public class GedcomLineWriterTests
{
    private const string Emoji = "\U0001F600";

    private sealed class Observer : ILineWriterObserver
    {
        public int LengthExceeded { get; private set; }

        public int PointerFlags { get; private set; }

        public void LineLengthExceeded(GedcomStructure? structure) => LengthExceeded++;

        public void PointerFlagOnText(GedcomStructure structure) => PointerFlags++;

        public void InvalidXref(GedcomStructure structure)
        {
        }
    }

    private static string Write(
        GedcomStructure structure,
        GedcomSpecVersion version,
        int maxLineLength,
        GedcomLineEnding ending = GedcomLineEnding.Lf,
        ILineWriterObserver? observer = null)
    {
        using var writer = new GedcomLineWriter(version, ending, maxLineLength, observer);
        writer.WriteStructure(structure, 0);
        return string.Create(writer.Length, writer, static (span, w) => w.CopyTo(span));
    }

    internal static GedcomStructure Note(string value) => new() { Tag = "NOTE", Value = value };

    internal static string Words(int length)
    {
        var builder = new StringBuilder();
        var word = 3;
        while (builder.Length < length)
        {
            if (builder.Length > 0)
            {
                builder.Append(' ');
            }

            builder.Append('w', word);
            word = (word % 7) + 3;
        }

        return builder.ToString(0, length).TrimEnd();
    }

    private static void AssertReadsBack(string text, GedcomSpecVersion version, string? expectedValue)
    {
        var parsed = GedcomStructure.ParseGedcomText(text, version);
        Assert.Equal(expectedValue, parsed.Value);
    }

    [Fact]
    public void FoldsAtMaxLengthBetweenNonSpaceCharacters()
    {
        var value = Words(100);

        var text = Write(Note(value), GedcomSpecVersion.Gedcom551, 40);

        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.True(lines.Length > 1);
        Assert.All(lines, line => Assert.True(line.Length <= 40, "line length " + line.Length));
        foreach (var line in lines.Skip(1))
        {
            Assert.StartsWith("1 CONC ", line);
            var piece = line["1 CONC ".Length..];
            Assert.False(piece.StartsWith(' '));
            Assert.False(piece.EndsWith(' '));
        }

        foreach (var line in lines.SkipLast(1))
        {
            Assert.False(line.EndsWith(' '));
        }

        AssertReadsBack(text, GedcomSpecVersion.Gedcom551, value);
    }

    [Fact]
    public void NeverSplitsASurrogatePair()
    {
        // "0 NOTE " is 7 characters, so the 33 character budget ends between the two halves of the emoji.
        var value = new string('a', 32) + Emoji + new string('b', 30);

        var text = Write(Note(value), GedcomSpecVersion.Gedcom551, 40);

        foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            Assert.False(char.IsHighSurrogate(line[^1]));
            Assert.True(line.Length <= 40);
        }

        Assert.Contains("CONC", text, StringComparison.Ordinal);
        AssertReadsBack(text, GedcomSpecVersion.Gedcom551, value);
    }

    [Fact]
    public void RunOfSpacesLongerThanTheLineIsWrittenWhole()
    {
        var value = "a" + new string(' ', 60) + "b";
        var observer = new Observer();

        var text = Write(Note(value), GedcomSpecVersion.Gedcom551, 40, observer: observer);

        Assert.Equal("0 NOTE " + value + "\n", text);
        Assert.Equal(1, observer.LengthExceeded);
        AssertReadsBack(text, GedcomSpecVersion.Gedcom551, value);
    }

    [Fact]
    public void ContSegmentsAreEscapedOnTheirOwn()
    {
        var text = Write(Note("a\n@b"), GedcomSpecVersion.Gedcom70, 0);

        Assert.Equal("0 NOTE a\n1 CONT @@b\n", text);
        AssertReadsBack(text, GedcomSpecVersion.Gedcom70, "a\n@b");
    }

    [Fact]
    public void FoldedPiecesAreEscapedOnTheirOwn()
    {
        // The second piece starts with "@", so it needs its own escape and the budget counts it.
        var value = new string('a', 33) + "@" + new string('b', 20);

        var text = Write(Note(value), GedcomSpecVersion.Gedcom551, 40);

        Assert.Contains("1 CONC @@b", text, StringComparison.Ordinal);
        AssertReadsBack(text, GedcomSpecVersion.Gedcom551, value);
    }

    [Fact]
    public void FoldInsideTheEscapeExemptionPrefixKeepsTheValue()
    {
        // The long xref and tag leave a budget of 2 or less, so the fold can fall inside "@@#".
        var structure = new GedcomStructure { Tag = "NOTE", Xref = "@" + new string('X', 20) + "@", Value = "@@#" + new string('x', 40) };

        var text = Write(structure, GedcomSpecVersion.Gedcom551, 32);

        Assert.Contains("CONC", text, StringComparison.Ordinal);
        AssertReadsBack(text, GedcomSpecVersion.Gedcom551, structure.Value);
    }

    [Fact]
    public void UnbreakableWordLongerThanTheLineIsFoldedForwardAndReported()
    {
        var value = "a" + new string(' ', 50) + new string('w', 100);
        var observer = new Observer();

        var text = Write(Note(value), GedcomSpecVersion.Gedcom551, 40, observer: observer);

        Assert.Equal(1, observer.LengthExceeded);
        Assert.Contains(text.Split((char)10), line => line.Length > 40);
        AssertReadsBack(text, GedcomSpecVersion.Gedcom551, value);
    }

    [Fact]
    public void PlaceholderSegmentsKeepLeadingSpaces()
    {
        var placeholder = new GedcomStructure { Tag = "", Value = "  x\n  y" };

        var text = Write(placeholder, GedcomSpecVersion.Gedcom70, 0);

        Assert.Equal("0\n1 CONC   x\n1 CONT   y\n", text);
        AssertReadsBack(text, GedcomSpecVersion.Gedcom70, "  x\n  y");
    }

    [Theory]
    [InlineData("a\n\nb\n")]
    [InlineData("\n")]
    public void TrailingAndBlankLineBreaksRoundTrip(string value)
    {
        foreach (var version in new[] { GedcomSpecVersion.Gedcom551, GedcomSpecVersion.Gedcom70 })
        {
            var text = Write(Note(value), version, 0);

            AssertReadsBack(text, version, value);
        }
    }

    [Fact]
    public void SevenDotZeroNeverFolds()
    {
        var value = Words(1000);

        var text = Write(Note(value), GedcomSpecVersion.Gedcom70, 0);

        Assert.Equal("0 NOTE " + value + "\n", text);
        Assert.DoesNotContain("CONC", text, StringComparison.Ordinal);
    }

    [Fact]
    public void SevenDotZeroIgnoresTheMaxLineLength()
    {
        var value = Words(300);

        var text = Write(Note(value), GedcomSpecVersion.Gedcom70, 40);

        Assert.Equal("0 NOTE " + value + "\n", text);
    }

    [Fact]
    public void LineEndingCrLf()
    {
        var text = Write(Note("a\nb"), GedcomSpecVersion.Gedcom70, 0, GedcomLineEnding.CrLf);

        Assert.Equal("0 NOTE a\r\n1 CONT b\r\n", text);
    }

    [Fact]
    public void LineEndingLf()
    {
        var text = Write(Note("a\r\nb"), GedcomSpecVersion.Gedcom70, 0, GedcomLineEnding.Lf);

        Assert.Equal("0 NOTE a\n1 CONT b\n", text);
    }

    [Fact]
    public void PointersAreNeverFolded()
    {
        var pointer = "@" + new string('I', 100) + "@";
        var structure = new GedcomStructure { Tag = "FAMC", Value = pointer, ValueIsPointer = true };

        var text = Write(structure, GedcomSpecVersion.Gedcom551, 40);

        Assert.Equal("0 FAMC " + pointer + "\n", text);
        var parsed = GedcomStructure.ParseGedcomText(text, GedcomSpecVersion.Gedcom551);
        Assert.True(parsed.ValueIsPointer);
        Assert.Equal(pointer, parsed.Value);
    }

    [Fact]
    public void FirstLineLimitCountsLevelXrefAndTag()
    {
        var structure = new GedcomStructure { Tag = "NOTE", Xref = "@N1@", Value = Words(100) };

        var text = Write(structure, GedcomSpecVersion.Gedcom551, 40);

        Assert.All(text.Split('\n', StringSplitOptions.RemoveEmptyEntries), line => Assert.True(line.Length <= 40));
        AssertReadsBack(text, GedcomSpecVersion.Gedcom551, structure.Value);
    }

    [Fact]
    public void ALineOfExactlyTheLimitWithAnEscapeIsNotReported()
    {
        // "0 NOTE " is 7 characters, so the value ends at column 255. A 5.5.1 "@#" escape is written unescaped.
        var value = "@#DJULIAN@ " + new string('x', 255 - 7 - 11);
        var observer = new Observer();

        var text = Write(Note(value), GedcomSpecVersion.Gedcom551, 255, observer: observer);

        Assert.Equal(0, observer.LengthExceeded);
        Assert.Equal(255, Assert.Single(text.Split('\n', StringSplitOptions.RemoveEmptyEntries)).Length);
        AssertReadsBack(text, GedcomSpecVersion.Gedcom551, value);
    }

    [Fact]
    public void AFoldedLineWithAnEscapeIsFilledToTheLimit()
    {
        // The value goes on past column 255. Its first piece needs no "@" (a 5.5.1 "@#" escape is written unescaped), so
        // no character is held back for one: the first line ends at column 255.
        var value = "@#DJULIAN@ " + new string('x', 300);
        var observer = new Observer();

        var text = Write(Note(value), GedcomSpecVersion.Gedcom551, 255, observer: observer);

        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(0, observer.LengthExceeded);
        Assert.Equal(255, lines[0].Length);
        Assert.All(lines, line => Assert.True(line.Length <= 255));
        AssertReadsBack(text, GedcomSpecVersion.Gedcom551, value);
    }

    [Fact]
    public void FoldedLongContSegmentsRoundTrip()
    {
        var value = "first\n" + Words(120) + "\nlast";

        var text = Write(Note(value), GedcomSpecVersion.Gedcom551, 40);

        Assert.All(text.Split('\n', StringSplitOptions.RemoveEmptyEntries), line => Assert.True(line.Length <= 40));
        AssertReadsBack(text, GedcomSpecVersion.Gedcom551, value);
    }

    [Fact]
    public void MaxLineLengthBelowThirtyTwoIsRejectedFor551()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GedcomLineWriter(GedcomSpecVersion.Gedcom551, GedcomLineEnding.Lf, 31));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GedcomLineWriter(GedcomSpecVersion.Gedcom551, GedcomLineEnding.Lf, -1));
        using var zero = new GedcomLineWriter(GedcomSpecVersion.Gedcom551, GedcomLineEnding.Lf, 0);
        using var seven = new GedcomLineWriter(GedcomSpecVersion.Gedcom70, GedcomLineEnding.Lf, 5);
    }

    [Fact]
    public void PointerFlagOnTextGoesToTheObserverAndIsWrittenAsText()
    {
        var observer = new Observer();
        var structure = new GedcomStructure { Tag = "NOTE", Value = "@@x", ValueIsPointer = true };

        var text = Write(structure, GedcomSpecVersion.Gedcom70, 0, observer: observer);

        Assert.Equal(1, observer.PointerFlags);
        Assert.Equal("0 NOTE @@@x\n", text);
    }

    [Fact]
    public void PointerFlagOnTextWithoutObserverThrowsNamingThePath()
    {
        var parent = new GedcomStructure { Tag = "INDI", Xref = "@I1@" };
        parent.Children.Add(new GedcomStructure { Tag = "NOTE", Value = "Smith", ValueIsPointer = true });

        var exception = Assert.Throws<InvalidOperationException>(() => Write(parent, GedcomSpecVersion.Gedcom70, 0));

        Assert.Contains("INDI.NOTE", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Smith", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void WriteToEncodesTheSameTextAsCopyTo()
    {
        var value = new string('a', 20000) + Emoji + "é" + new string('b', 20000);
        using var writer = new GedcomLineWriter(GedcomSpecVersion.Gedcom70, GedcomLineEnding.CrLf, 0);
        writer.WriteStructure(Note(value), 0);
        var expected = string.Create(writer.Length, writer, static (span, w) => w.CopyTo(span));

        using var utf8 = new MemoryStream();
        writer.WriteTo(utf8, new UTF8Encoding(false));
        using var utf16 = new MemoryStream();
        writer.WriteTo(utf16, new UnicodeEncoding(false, false));

        Assert.Equal(expected, new UTF8Encoding(false).GetString(utf8.ToArray()));
        Assert.Equal(expected, Encoding.Unicode.GetString(utf16.ToArray()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StreamingEncodesTheSameTextAndHoldsOneChunk(bool utf16)
    {
        // The emoji's surrogate pair straddles the first chunk boundary ("0 NOTE " is 7 characters).
        var value = new string('a', CharChunkPool.ChunkSize - 8) + Emoji + "é" + Words(60_000);
        Encoding encoding = utf16 ? new UnicodeEncoding(false, false) : new UTF8Encoding(false);
        using var buffered = new GedcomLineWriter(GedcomSpecVersion.Gedcom70, GedcomLineEnding.CrLf, 0);
        buffered.WriteStructure(Note(value), 0);
        using var expected = new MemoryStream();
        buffered.WriteTo(expected, encoding);

        using var streamed = new MemoryStream();
        using var writer = new GedcomLineWriter(GedcomSpecVersion.Gedcom70, GedcomLineEnding.CrLf, 0);
        writer.StreamTo(streamed, encoding);
        writer.WriteStructure(Note(value), 0);

        Assert.Equal(1, writer.ChunkCount);
        Assert.True(streamed.Length > 0, "nothing was streamed before Flush");
        writer.Flush();
        Assert.Equal(expected.ToArray(), streamed.ToArray());
        Assert.Equal(buffered.Length, writer.Length);
    }

    [Fact]
    public void AStreamingWriterRefusesToCopyOrStartTwice()
    {
        using var writer = new GedcomLineWriter(GedcomSpecVersion.Gedcom70, GedcomLineEnding.Lf, 0);
        var encoding = new UTF8Encoding(false);
        Assert.Throws<InvalidOperationException>(writer.Flush);
        writer.StreamTo(Stream.Null, encoding);

        Assert.Throws<InvalidOperationException>(() => writer.StreamTo(Stream.Null, encoding));
        Assert.Throws<InvalidOperationException>(() => writer.WriteTo(Stream.Null, encoding));
        Assert.Throws<InvalidOperationException>(() => writer.CopyTo(new char[1]));
    }
}
