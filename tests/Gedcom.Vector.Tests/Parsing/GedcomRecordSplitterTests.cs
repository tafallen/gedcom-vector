using System.Text;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Xunit;

namespace Gedcom.Vector.Tests.Parsing;

public class GedcomRecordSplitterTests
{
    private static string Generated(int individuals, string eol = "\n", int extraLinesInFirst = 0)
    {
        var text = new StringBuilder();
        text.Append("0 HEAD").Append(eol).Append("1 GEDC").Append(eol).Append("2 VERS 5.5.1").Append(eol);
        for (int i = 1; i <= individuals; i++)
        {
            text.Append("0 @I").Append(i).Append("@ INDI").Append(eol);
            text.Append("1 NAME Person ").Append(i).Append(" /Test/").Append(eol);
            if (i == 1)
            {
                for (int n = 0; n < extraLinesInFirst; n++)
                {
                    text.Append("1 NOTE line ").Append(n).Append(eol);
                }
            }

            text.Append("1 SEX M").Append(eol);
        }

        text.Append("0 TRLR").Append(eol);
        return text.ToString();
    }

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    // The level-0 record order of a single-threaded read, with each record's first line.
    private static List<(int Order, int Line)> ReaderRecords(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        var document = GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = false }).Document;
        return document.ExtensionRecords
            .Select(r => (r.SourceOrder!.Value, r.Structure.SourceLine!.Value))
            .OrderBy(r => r.Item1)
            .ToList();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(8)]
    public void SplitterKeepsWholeRecords(int chunkCount)
    {
        var bytes = Bytes(Generated(100));
        int start = Encoding.UTF8.GetByteCount("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n");

        var result = GedcomRecordSplitter.Split(bytes, start, 4, 1, chunkCount);

        Assert.False(result.Unsplittable);
        Assert.InRange(result.Chunks.Count, 1, chunkCount);
        Assert.Equal(start, result.Chunks[0].Offset);
        int expectedOffset = start;
        foreach (var chunk in result.Chunks)
        {
            Assert.Equal(expectedOffset, chunk.Offset);
            Assert.True(bytes.AsSpan(chunk.Offset).StartsWith("0 "u8));
            expectedOffset += chunk.Length;
        }

        Assert.Equal(bytes.Length, expectedOffset);
        Assert.Equal(101, result.Chunks.Sum(c => c.RecordCount));
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r")]
    [InlineData("\r\n")]
    [InlineData("mixed")]
    public void SplitterLineNumbersMatchTheReader(string eol)
    {
        string text = eol == "mixed" ? MixedTerminators() : Generated(60, eol);
        var bytes = Bytes(text);
        var records = ReaderRecords(bytes);

        var result = GedcomRecordSplitter.Split(bytes, 0, 1, 0, 5);

        Assert.True(result.Chunks.Count > 1);
        foreach (var chunk in result.Chunks)
        {
            Assert.Equal(records[chunk.FirstRecordIndex].Line, chunk.FirstLine);
        }
    }

    private static string MixedTerminators()
    {
        var text = new StringBuilder("0 HEAD\r\n1 GEDC\r2 VERS 5.5.1\n\n");
        for (int i = 1; i <= 60; i++)
        {
            string eol = (i % 3) switch { 0 => "\n", 1 => "\r", _ => "\r\n" };
            text.Append("0 @I").Append(i).Append("@ INDI").Append(eol).Append("1 NAME N").Append(i).Append(eol).Append(eol);
        }

        return text.Append("0 TRLR\r\n").ToString();
    }

    [Fact]
    public void SplitterRecordIndexMatchesSourceOrder()
    {
        var bytes = Bytes(Generated(50, "\r\n"));
        var records = ReaderRecords(bytes);

        var result = GedcomRecordSplitter.Split(bytes, 0, 1, 0, 4);

        Assert.Equal(52, result.Chunks.Sum(c => c.RecordCount));
        int next = 0;
        foreach (var chunk in result.Chunks)
        {
            Assert.Equal(records[chunk.FirstRecordIndex].Order, chunk.FirstRecordIndex);
            Assert.Equal(next, chunk.FirstRecordIndex);
            next += chunk.RecordCount;
        }
    }

    [Fact]
    public void SplitterHandlesOneHugeRecord()
    {
        var bytes = Bytes(Generated(20, "\n", 5000));

        var result = GedcomRecordSplitter.Split(bytes, 0, 1, 0, 4);

        Assert.False(result.Unsplittable);
        Assert.All(result.Chunks, c => Assert.True(bytes.AsSpan(c.Offset).StartsWith("0 "u8)));
        Assert.Equal(22, result.Chunks.Sum(c => c.RecordCount));
        Assert.Equal(bytes.Length, result.Chunks.Sum(c => c.Length));
        // The huge record is a chunk of its own or leads one; no chunk is cut inside it.
        Assert.True(result.Chunks[0].Length > 5000 * 10);
    }

    [Fact]
    public void SplitterFlagsRepeatedSubmission() =>
        Assert.True(GedcomRecordSplitter.Split(Bytes("0 HEAD\n0 SUBN\n0 @I1@ INDI\n0 SUBN\n0 TRLR\n"), 0, 1, 0, 2).Unsplittable);

    [Fact]
    public void SplitterFlagsRecordAfterTrailer() =>
        Assert.True(GedcomRecordSplitter.Split(Bytes("0 HEAD\n0 @I1@ INDI\n0 TRLR\n0 @I2@ INDI\n"), 0, 1, 0, 2).Unsplittable);

    [Fact]
    public void SplitterFlagsSecondHeader()
    {
        Assert.True(GedcomRecordSplitter.Split(Bytes("0 HEAD\n0 @I1@ INDI\n0 HEAD\n0 TRLR\n"), 0, 1, 0, 2).Unsplittable);

        // From after the first header, any HEAD is a second one.
        Assert.True(GedcomRecordSplitter.Split(Bytes("0 HEAD\n0 @I1@ INDI\n0 HEAD\n0 TRLR\n"), 7, 2, 1, 2).Unsplittable);
    }

    [Fact]
    public void SplitterAcceptsAFileWithoutSubmissionOrTrailer()
    {
        var result = GedcomRecordSplitter.Split(Bytes("0 HEAD\n0 @I1@ INDI\n0 @I2@ INDI\n"), 0, 1, 0, 2);

        Assert.False(result.Unsplittable);
        Assert.Equal(3, result.Chunks.Sum(c => c.RecordCount));
    }

    [Theory]
    [InlineData(" 0 @I2@ INDI")]
    [InlineData("\t0 @I2@ INDI")]
    [InlineData("00 @I2@ INDI")]
    [InlineData("000 @I2@ INDI")]
    [InlineData("0")]
    [InlineData(" 0 HEAD")]
    [InlineData("00 TRLR")]
    [InlineData("0  HEAD")]
    [InlineData("0 @ HEAD")]
    [InlineData("0 @A@B@ TRLR")]
    [InlineData("0 @A B@ SUBN\n0 @C D@ SUBN")]
    public void SplitterFlagsNonCanonicalAndRepeatedForms(string line)
    {
        var bytes = Bytes("0 HEAD\n0 @I1@ INDI\n" + line + "\n0 @I3@ INDI\n0 TRLR\n");

        Assert.True(GedcomRecordSplitter.Split(bytes, 0, 1, 0, 3).Unsplittable);
    }

    [Theory]
    [InlineData("0  HEAD")]
    [InlineData("0 @ HEAD")]
    [InlineData("0   @S1@   SUBN")]
    [InlineData("0 @A B@ SUBN")]
    public void SplitterFlagsRepeatedTagsInTheFormsTheReaderAccepts(string repeated)
    {
        var bytes = Bytes("0 HEAD\n0 " + repeated[2..].Split(' ')[^1] + "\n0 @I1@ INDI\n" + repeated + "\n0 TRLR\n");

        Assert.True(GedcomRecordSplitter.Split(bytes, 0, 1, 0, 3).Unsplittable);
    }

    [Fact]
    public void SplitterMatchesTheReaderForCanonicalFormsWithExtraSpaces()
    {
        var text = new StringBuilder("0 HEAD\n");
        for (int i = 1; i <= 40; i++)
        {
            text.Append(i % 2 == 0 ? "0   @I" : "0 @I").Append(i).Append(i % 3 == 0 ? "@   INDI\n" : "@ INDI\n").Append("1 NAME N\n");
        }

        text.Append("0 TRLR\n");
        var bytes = Bytes(text.ToString());
        var records = ReaderRecords(bytes);

        var result = GedcomRecordSplitter.Split(bytes, 0, 1, 0, 4);

        Assert.False(result.Unsplittable);
        Assert.Equal(records.Count, result.Chunks.Sum(c => c.RecordCount));
        foreach (var chunk in result.Chunks)
        {
            Assert.Equal(records[chunk.FirstRecordIndex].Line, chunk.FirstLine);
            Assert.Equal(records[chunk.FirstRecordIndex].Order, chunk.FirstRecordIndex);
        }
    }
}
