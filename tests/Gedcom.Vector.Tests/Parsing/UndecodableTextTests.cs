using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Tests.Writing;
using Gedcom.Vector.Writing;
using Xunit;

namespace Gedcom.Vector.Tests.Parsing;

public class UndecodableTextTests
{
    private const string Utf8Head = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n1 CHAR UTF-8\n";

    // Line 6 is the first name, line 8 the second.
    private static readonly byte[] WindowsTextDeclaredUtf8 =
        Encoding.Latin1.GetBytes(Utf8Head + "0 @I1@ INDI\n1 NAME René /Baker/\n0 @I2@ INDI\n1 NAME Jürgen /Baker/\n0 TRLR\n");

    private static GedcomDocument Parse(byte[] bytes, int bytesPerRead = int.MaxValue) =>
        new GedcomImportAdapter().Parse(new ShortReadStream(bytes, bytesPerRead));

    private static GedcomDiagnostic Single(GedcomDocument document, int line, int count)
    {
        var diagnostic = Assert.Single(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.UndecodableText);
        Assert.Equal(GedcomDiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(line, diagnostic.Line);
        Assert.EndsWith("Places affected: " + count + ".", diagnostic.Message, StringComparison.Ordinal);
        return diagnostic;
    }

    private static void AssertNone(GedcomDocument document) =>
        Assert.DoesNotContain(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.UndecodableText);

    private static string? GivenName(GedcomDocument document, int index = 0) => document.Individuals[index].Names[0].GivenName;

    [Fact]
    public void WindowsTextDeclaredUtf8KeepsItsLetters()
    {
        var document = Parse(WindowsTextDeclaredUtf8);

        Assert.Equal("René", GivenName(document));
        Assert.Equal("Jürgen", GivenName(document, 1));
        Single(document, line: 6, count: 2);
    }

    [Fact]
    public void UndecodableTextIsTheSameForEveryReadSize()
    {
        var expected = Parse(WindowsTextDeclaredUtf8);
        var actual = Parse(WindowsTextDeclaredUtf8, bytesPerRead: 1);

        Assert.Empty(GedcomDocumentComparer.Compare(expected, actual));
        Assert.Equal(
            expected.Diagnostics.Select(d => (d.Code, d.Line, d.Message)),
            actual.Diagnostics.Select(d => (d.Code, d.Line, d.Message)));
        Single(actual, line: 6, count: 2);
    }

    [Fact]
    public async Task EveryParseMethodGivesOneDiagnosticPerFile()
    {
        var adapter = new GedcomImportAdapter();
        Single(await adapter.ParseAsync(new MemoryStream(WindowsTextDeclaredUtf8)), line: 6, count: 2);

        var clean = Encoding.UTF8.GetBytes(Utf8Head + "0 TRLR\n");
        var streams = Enumerable.Range(0, 64).Select(i => new MemoryStream(i % 2 == 0 ? WindowsTextDeclaredUtf8 : clean));
        var documents = await adapter.ParseParallelAsync(streams);
        for (var i = 0; i < documents.Length; i++)
        {
            if (i % 2 == 0)
            {
                Single(documents[i], line: 6, count: 2);
            }
            else
            {
                AssertNone(documents[i]);
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ValidUtf8RaisesNoEncodingDiagnostic(bool byteOrderMark)
    {
        // Two, three and four byte characters, and a real U+FFFD, at every alignment to the 4 KB boundary.
        var name = string.Concat(Enumerable.Repeat("é€\U0001F600�", 800));
        for (var pad = 0; pad < 12; pad++)
        {
            var text = Encoding.UTF8.GetBytes(Utf8Head + "0 @I1@ INDI\n1 NAME " + new string('x', pad) + name + "\n0 TRLR\n");
            var document = Parse(byteOrderMark ? [0xEF, 0xBB, 0xBF, .. text] : text);

            Assert.Equal(new string('x', pad) + name, document.Individuals[0].Names[0].Value);
            Assert.Empty(document.Diagnostics);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BrokenSurrogateAndUndefinedAnselByteAreReported(bool ansel)
    {
        // In ANSEL 0x80 is undefined; 0xE2 is a combining acute before its letter. Line 7 is the CONC line.
        static string Text(string charset, string broken) =>
            "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n1 CHAR " + charset + "\n0 @I1@ INDI\n1 NOTE a\n2 CONC b" + broken + "c\n0 TRLR\n";
        byte[] bytes = ansel
            ? Encoding.Latin1.GetBytes(Text("ANSEL", "\u0080âe"))
            : [0xFF, 0xFE, .. Text("UNICODE", "\uD83Dé").SelectMany(c => new[] { (byte)c, (byte)(c >> 8) })];

        var document = Parse(bytes);

        Assert.Equal("ab�éc", document.Individuals[0].Notes[0].Text);
        Single(document, line: 7, count: 1);
    }

    [Fact]
    public void UndecodableTextIsReportedWhenTheDiagnosticsAreFull()
    {
        // Three lines with an extra delimiter, then the affected line 8.
        var bytes = Encoding.Latin1.GetBytes(Utf8Head + "0  @I1@ INDI\n1  NOTE a\n1  NOTE b\n1 NOTE é\n0 TRLR\n");
        using var stream = new MemoryStream(bytes);

        var document = GedcomDocumentReader.Read(stream, new GedcomReadOptions { MaxDiagnostics = 1 }).Document;

        Assert.Equal(
            [GedcomDiagnosticCode.ExtraDelimiter, GedcomDiagnosticCode.UndecodableText, GedcomDiagnosticCode.DiagnosticsTruncated],
            document.Diagnostics.Select(d => d.Code));
        Single(document, line: 8, count: 1);
        Assert.Contains(" 2 further", document.Diagnostics[^1].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UndefinedAnselBytesInTagsAndXrefsDoNotCount()
    {
        const string Head = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n1 CHAR ANSEL\n";
        var document = Parse(Encoding.Latin1.GetBytes(Head + "0 @I\u0080@ INDI\n1 _A\u0080 x\n1 FAMS @Fâe@\n0 @Fâe@ FAM\n1 HUSB @I\u0080@\n0 TRLR\n"));

        AssertNone(document);
        Assert.DoesNotContain(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.DanglingPointer);
        Assert.Equal("@I\u0080@", document.Individuals[0].Xref);
    }

    [Fact]
    public void UndefinedAnselBytesCountInEveryKindOfValue()
    {
        // Line 6 is a pointer that the line without a level after it turns into text, so it is decoded after all.
        const string Head = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n1 CHAR ANSEL\n";
        var text = Head + "0 @I1@ INDI\n1 _A @X\u0080@\nstray \u0081\n1 NOTE \u0080\n2 CONT \u0080\u0080\n0 TRLR\n";

        var document = Parse(Encoding.Latin1.GetBytes(text));

        Single(document, line: 6, count: 5);
        Assert.Equal("�\n��", document.Individuals[0].Notes[0].Text);
        Assert.Equal("@X�@\nstray �", Assert.Single(document.Individuals[0].Extensions).Structure.Value);
    }

    [Fact]
    public void UndefinedWindowsBytesAreKept()
    {
        var bytes = Encoding.Latin1.GetBytes(Utf8Head + "0 @I1@ INDI\n1 NOTE x\u0081\u008D\u008F\u0090\u009D\u0080\n0 TRLR\n");

        var document = Parse(bytes);

        Assert.Equal("x\u0081\u008D\u008F\u0090\u009D€", document.Individuals[0].Notes[0].Text);
        Single(document, line: 6, count: 6);
    }

    // A truncated multi-byte sequence is one place, however the reads split it, and every one of its bytes is kept.
    public static TheoryData<byte[], string, int> BrokenSequences => new()
    {
        { [0xE9], "é", 1 },
        { [0xE2, 0x82], "â‚", 1 },
        { [0xF0, 0x9F, 0x98], "ðŸ˜", 1 },
        { [0xC3, 0xA9, 0xE9], "éé", 1 },
        { [0xE9, 0xFC], "éü", 2 },
        { [0xF0, 0x9F, 0x98, 0xC3, 0xA9], "ðŸ˜é", 1 },
    };

    [Theory]
    [MemberData(nameof(BrokenSequences))]
    public void BrokenSequenceIsTheSameAcrossEveryBoundary(byte[] broken, string expected, int count)
    {
        byte[] ending = [.. broken, .. "\r\n\r\n"u8, .. broken, .. "x"u8];
        foreach (var lineBreak in new[] { "\n", "\r", "\r\n" })
        {
            // The sequence starts or ends a line, and the pads move it over the 1 KB and 64 K buffer boundaries.
            foreach (var pad in Enumerable.Range(980, 60).Concat(Enumerable.Range(65500, 50)))
            {
                byte[] bytes = [.. Encoding.UTF8.GetBytes("é" + lineBreak + new string('x', pad) + lineBreak), .. ending];
                var bytesPerRead = pad < 2000 ? pad % 4 : 0;
                AssertLines(bytes, bytesPerRead == 0 ? int.MaxValue : bytesPerRead, GedcomEncodingDetector.Detect, 3, count * 2, "é", new string('x', pad), expected, "", expected + "x");
            }
        }

        AssertLines([.. "a\n"u8, .. broken], 1, GedcomEncodingDetector.Detect, 2, count, "a", expected);
        AssertLines([.. "a\n"u8, .. broken], int.MaxValue, GedcomEncodingDetector.Detect, 2, count, "a", expected);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BrokenUtf16IsLocatedAcrossEveryBoundary(bool bigEndian)
    {
        var encoding = new GedcomEncodingResult(bigEndian ? Encoding.BigEndianUnicode : Encoding.Unicode, false, 0);
        byte[] Bytes(string text) => [.. text.SelectMany(c => bigEndian ? new[] { (byte)(c >> 8), (byte)c } : [(byte)c, (byte)(c >> 8)])];

        foreach (var broken in new[] { "\uD83D", "\uDE00", "\uD83D😀" })
        {
            var expected = broken.Length == 1 ? "�" : "�\U0001F600";
            foreach (var pad in Enumerable.Range(490, 40))
            {
                foreach (var bytesPerRead in new[] { 1, 2, 3, int.MaxValue })
                {
                    AssertLines(Bytes("�\n" + new string('x', pad) + "\r\n" + broken + "\ny"), bytesPerRead, _ => encoding, 3, 1, "�", new string('x', pad), expected, "y");
                }
            }
        }

        // The file ends in half a character or half a surrogate pair.
        foreach (var bytesPerRead in new[] { 1, 2, 3, int.MaxValue })
        {
            AssertLines([.. Bytes("a\n"), 0x41], bytesPerRead, _ => encoding, 2, 1, "a", "�");
            AssertLines(Bytes("a\n\uD83D"), bytesPerRead, _ => encoding, 2, 1, "a", "�");
        }
    }

    [Fact]
    public void BrokenTextInTheCutPartOfALongLineIsLocated()
    {
        byte[] bytes = [.. Encoding.ASCII.GetBytes("a\n" + new string('x', 5000)), 0xE9, .. "\r\nb\n"u8, 0xE9];
        using var reader = new GedcomLineReader(new MemoryStream(bytes), new GedcomEncodingResult(new UTF8Encoding(false), false, 0), 8, 100);
        while (reader.TryReadLine(out _, out _))
        {
        }

        Assert.Equal(2, reader.UndecodableCount);
        Assert.Equal(2, reader.FirstUndecodableLine);
    }

    private static void AssertLines(byte[] bytes, int bytesPerRead, Func<Stream, GedcomEncodingResult> detect, int line, int count, params string[] expected)
    {
        foreach (var bufferSize in new[] { 16, GedcomLineReader.DefaultBufferSize })
        {
            using var stream = new ShortReadStream(bytes, bytesPerRead);
            using var reader = new GedcomLineReader(stream, detect(stream), bufferSize);
            var lines = new List<string>();
            while (reader.TryReadLine(out var text, out _))
            {
                lines.Add(text.ToString());
            }

            Assert.Equal(expected, lines);
            Assert.Equal(count, reader.UndecodableCount);
            Assert.Equal(line, reader.FirstUndecodableLine);
        }
    }

    [Theory]
    [InlineData("ANSEL", "Renâe")]
    [InlineData("ANSI", "René")]
    public void CarriageReturnOnlyHeaderIsScanned(string charset, string raw)
    {
        var text = "0 HEAD\r1 GEDC\r2 VERS 5.5.1\r1 CHAR " + charset + "\r0 @I1@ INDI\r1 NAME " + raw + " /Baker/\r0 TRLR\r";

        var document = Parse(Encoding.Latin1.GetBytes(text));

        Assert.Equal("René", GivenName(document));
        Assert.Empty(document.Diagnostics);
    }

    [Theory]
    [InlineData("5.5.1", "", "1 _GAME x\n2 CHAR ANSI\n")]
    [InlineData("5.5.1", "1 SOUR X\n2 _DB y\n3 CHAR ANSI\n1 CHAR UTF-8\n", "")]
    [InlineData("7.0", "", "1 _GAME x\n2 CHAR ANSI\n")]
    [InlineData("5.5.1", "", "0 @C1@ CHAR ANSEL\n")]
    public void CharLineOutsideTheHeaderDoesNotChangeTheEncoding(string version, string header, string after)
    {
        var text = "0 HEAD\n1 GEDC\n2 VERS " + version + "\n" + header + "0 @I1@ INDI\n1 NAME René /Müller/\n" + after + "0 TRLR\n";

        var document = Parse(Encoding.UTF8.GetBytes(text));

        Assert.Equal("René /Müller/", document.Individuals[0].Names[0].Value);
        Assert.DoesNotContain(document.Diagnostics, d => d.Code is GedcomDiagnosticCode.NonUtf8Encoding or GedcomDiagnosticCode.UndecodableText);
    }

    [Fact]
    public void UnicodeDeclaredInAnEightBitFileIsUtf8()
    {
        var document = Parse(Encoding.UTF8.GetBytes(Utf8Head.Replace("UTF-8", "UNICODE", StringComparison.Ordinal) + "0 @I1@ INDI\n1 NAME René /Baker/\n0 TRLR\n"));

        Assert.Equal("René", GivenName(document));
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void Utf16OutputWrittenToAStringAndSavedAsUtf8IsRead()
    {
        var source = Parse(Encoding.UTF8.GetBytes(Utf8Head + "0 @I1@ INDI\n1 NAME René /Baker/\n0 @I2@ INDI\n1 NAME Zoë /Baker/\n0 TRLR\n"));
        var text = new GedcomExportWriter().WriteToString(source, new GedcomWriteOptions { Encoding = GedcomOutputEncoding.Utf16 });
        Assert.Contains("1 CHAR UNICODE", text, StringComparison.Ordinal);

        var document = Parse(Encoding.UTF8.GetBytes(text));

        Assert.Equal(2, document.Individuals.Count);
        Assert.Equal("René", GivenName(document));
        Assert.Equal("Zoë", GivenName(document, 1));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(false, int.MaxValue)]
    [InlineData(true, 1)]
    [InlineData(true, int.MaxValue)]
    public void Utf16WithoutByteOrderMarkIsRead(bool bigEndian, int bytesPerRead)
    {
        var text = Utf8Head.Replace("UTF-8", "UNICODE", StringComparison.Ordinal) + "0 @I1@ INDI\n1 NAME René /Baker/\n0 TRLR\n";

        var document = Parse((bigEndian ? Encoding.BigEndianUnicode : Encoding.Unicode).GetBytes(text), bytesPerRead);

        Assert.Equal("René", GivenName(document));
        Assert.Empty(document.Diagnostics);
    }

    // MemoryStream sends the span and async reads of a derived class here.
    private sealed class ShortReadStream(byte[] bytes, int bytesPerRead) : MemoryStream(bytes)
    {
        public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(count, bytesPerRead));
    }
}
