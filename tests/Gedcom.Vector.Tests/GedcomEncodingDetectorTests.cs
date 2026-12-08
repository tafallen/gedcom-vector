using System.Text;
using Gedcom.Vector;
using Xunit;

namespace Gedcom.Vector.Tests.Gedcom;

public class GedcomEncodingDetectorTests
{
    [Fact]
    public void DetectUtf8BomReturnsUtf8AndSkipsThreeBytes()
    {
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF }.Concat("0 HEAD\n"u8.ToArray()).ToArray();

        using var stream = new MemoryStream(bytes);
        var result = GedcomEncodingDetector.Detect(stream);

        Assert.False(result.IsAnsel);
        Assert.Equal(3, result.PreambleLength);
        Assert.Equal("UTF-8", result.Encoding!.WebName.ToUpperInvariant());
    }

    [Fact]
    public void DetectUtf16LittleEndianBomReturnsUtf16LittleEndian()
    {
        var bytes = new byte[] { 0xFF, 0xFE }.Concat(Encoding.Unicode.GetBytes("0 HEAD\n")).ToArray();

        using var stream = new MemoryStream(bytes);
        var result = GedcomEncodingDetector.Detect(stream);

        Assert.False(result.IsAnsel);
        Assert.Equal(2, result.PreambleLength);
        Assert.Same(Encoding.Unicode, result.Encoding);
    }

    [Fact]
    public void DetectUtf16BigEndianBomReturnsUtf16BigEndian()
    {
        var bytes = new byte[] { 0xFE, 0xFF }.Concat(Encoding.BigEndianUnicode.GetBytes("0 HEAD\n")).ToArray();

        using var stream = new MemoryStream(bytes);
        var result = GedcomEncodingDetector.Detect(stream);

        Assert.False(result.IsAnsel);
        Assert.Equal(2, result.PreambleLength);
        Assert.Same(Encoding.BigEndianUnicode, result.Encoding);
    }

    [Fact]
    public void DetectNoBomCharUtf8ReturnsUtf8WithNoPreamble()
    {
        var bytes = Encoding.UTF8.GetBytes("0 HEAD\n1 CHAR UTF-8\n0 TRLR\n");

        using var stream = new MemoryStream(bytes);
        var result = GedcomEncodingDetector.Detect(stream);

        Assert.False(result.IsAnsel);
        Assert.Equal(0, result.PreambleLength);
        Assert.Equal("UTF-8", result.Encoding!.WebName.ToUpperInvariant());
    }

    [Fact]
    public void DetectNoBomCharAnselReturnsIsAnselTrue()
    {
        var bytes = Encoding.UTF8.GetBytes("0 HEAD\n1 CHAR ANSEL\n0 TRLR\n");

        using var stream = new MemoryStream(bytes);
        var result = GedcomEncodingDetector.Detect(stream);

        Assert.True(result.IsAnsel);
        Assert.Null(result.Encoding);
        Assert.Equal(0, result.PreambleLength);
    }

    [Fact]
    public void DetectNoBomCharAnsiReturnsWindows1252()
    {
        var bytes = Encoding.UTF8.GetBytes("0 HEAD\n1 CHAR ANSI\n0 TRLR\n");

        using var stream = new MemoryStream(bytes);
        var result = GedcomEncodingDetector.Detect(stream);

        Assert.False(result.IsAnsel);
        Assert.Equal(1252, result.Encoding!.CodePage);
    }

    [Fact]
    public void DetectNoBomCharUnicodeInEightBitTextReturnsUtf8()
    {
        var bytes = Encoding.UTF8.GetBytes("0 HEAD\n1 CHAR UNICODE\n0 TRLR\n");

        using var stream = new MemoryStream(bytes);
        var result = GedcomEncodingDetector.Detect(stream);

        Assert.False(result.IsAnsel);
        Assert.Equal(Encoding.UTF8.CodePage, result.Encoding!.CodePage);
    }

    // Code page 0 stands for ANSEL.
    [Theory]
    [InlineData("Utf-8", 65001)]
    [InlineData("utf8", 65001)]
    [InlineData("Ascii", 65001)]
    [InlineData("Unicode", 65001)]
    [InlineData("Ansel", 0)]
    [InlineData("Ansi", 1252)]
    [InlineData("Windows-1252", 1252)]
    [InlineData("windows1252", 1252)]
    [InlineData("Cp1252", 1252)]
    [InlineData("cp-1252", 1252)]
    [InlineData("Latin-1", 28591)]
    [InlineData("latin1", 28591)]
    [InlineData("Iso-8859-1", 28591)]
    [InlineData("iso8859-1", 28591)]
    [InlineData("IbmPc", 437)]
    [InlineData("cp437", 437)]
    [InlineData("Ibm Dos", 437)]
    [InlineData("MsDos", 437)]
    public void CharacterSetNamesAreRecognised(string name, int codePage)
    {
        foreach (var lineBreak in new[] { "\n", "\r", "\r\n" })
        {
            using var stream = new MemoryStream(Encoding.ASCII.GetBytes("0 HEAD" + lineBreak + "1 CHAR " + name + " " + lineBreak + "0 TRLR" + lineBreak));
            var result = GedcomEncodingDetector.Detect(stream);

            Assert.Equal(codePage == 0, result.IsAnsel);
            Assert.Equal(codePage, result.Encoding?.CodePage ?? 0);
        }
    }

    [Theory]
    [InlineData("0 HEAD\n1 CHAR ANSEL", true)]
    [InlineData("0 HEAD\n1 CHAR \n1 CHAR ANSEL", true)]
    [InlineData("0 HEAD\r \t 1   CHAR   ANSEL", true)]
    [InlineData("  0  HEAD\n\t1 CHAR ANSEL", true)]
    [InlineData("stray\n\n0\n0 HEAD\n1 CHAR ANSEL", true)]
    [InlineData("1 CHAR ANSEL", true)]
    [InlineData("1 SOUR x\n2 VERS 1\n1 CHAR ANSEL\n0 @I1@ INDI", true)]
    [InlineData("0 HEAD\n1 CHAR UTF-8\n1 CHAR ANSEL", false)]
    [InlineData("0 HEAD\n1 @X@ CHAR ANSEL", false)]
    [InlineData("0 HEAD\n1 SOUR x\n2 CHAR ANSEL", false)]
    [InlineData("0 HEAD\n0 HEAD\n1 CHAR ANSEL", false)]
    [InlineData("0 HEAD\n0\n1 CHAR ANSEL", false)]
    [InlineData("0\n1 CHAR ANSEL", false)]
    [InlineData("0 @I1@ INDI\n1 CHAR ANSEL", false)]
    [InlineData("0 @I1@ INDI\n0 HEAD\n1 CHAR ANSEL", false)]
    [InlineData("0 CHAR ANSEL", false)]
    [InlineData("0 HEAD\n1\tCHAR ANSEL", false)]
    [InlineData("0 HEAD\n1 CHAR\tANSEL", false)]
    [InlineData("0 HEAD\n1 char ANSEL", false)]
    [InlineData("0 HEAD\n1 1 CHAR ANSEL", false)]
    [InlineData("0 HEAD\n1 NOTE 1 CHAR ANSEL", false)]
    [InlineData("0 HEAD\n CHAR ANSEL", false)]
    [InlineData("0 HEAD\n1 CHARS ANSEL", false)]
    public void OnlyTheFirstCharLineOfTheHeaderDecides(string text, bool isAnsel)
    {
        using var stream = new MemoryStream(Encoding.ASCII.GetBytes(text));

        Assert.Equal(isAnsel, GedcomEncodingDetector.Detect(stream).IsAnsel);
    }

    // The CHAR line starts at the offset. The scan covers 4 KB, then 16 KB, then 64 KB while the header goes on.
    [Theory]
    [InlineData(4080, 25, true)]
    [InlineData(16370, 25, true)]
    [InlineData(40000, 1, true)]
    [InlineData(65500, 1, true)]
    [InlineData(65520, 1, true)]
    [InlineData(65524, 25, false)]
    [InlineData(70000, 1, false)]
    public void CharLineIsFoundWithinTheFirst64KB(int first, int count, bool isAnsel)
    {
        for (var offset = first; offset < first + count; offset++)
        {
            var start = "0 HEAD\n1 NOTE ";
            var text = start + new string('x', offset - start.Length - 1) + "\n1 CHAR ANSEL\n0 @I1@ INDI\n" + new string('y', 100_000);
            using var stream = new MemoryStream(Encoding.ASCII.GetBytes(text));
            var result = GedcomEncodingDetector.Detect(stream);

            Assert.Equal(isAnsel, result.IsAnsel);
            Assert.False(result.DeclaredNonUtf8);
            Assert.Equal(0, stream.Position);
        }
    }

    [Theory]
    [InlineData(4095)]
    [InlineData(4096)]
    [InlineData(4097)]
    [InlineData(16384)]
    public void UnterminatedCharLineCountsAtTheEndOfTheFile(int length)
    {
        const string Start = "0 HEAD\n1 NOTE ";
        const string End = "\n1 CHAR ANSEL";
        var text = Start + new string('x', length - Start.Length - End.Length) + End;
        using var stream = new MemoryStream(Encoding.ASCII.GetBytes(text));

        Assert.True(GedcomEncodingDetector.Detect(stream).IsAnsel);
    }

    [Theory]
    [InlineData("1 CHAR ANSEL\n")]
    [InlineData("1 GEDC\n2 VERS 7.0\n0 @I1@ INDI\n")]
    public void OrdinaryFileIsScannedFor4KBOnly(string header)
    {
        using var stream = new CountingStream(Encoding.ASCII.GetBytes("0 HEAD\n" + header + new string('x', 100_000)));

        GedcomEncodingDetector.Detect(stream);

        Assert.Equal(4096, stream.BytesRead);
    }

    // MemoryStream sends the span reads of a derived class here.
    private sealed class CountingStream(byte[] bytes) : MemoryStream(bytes)
    {
        public int BytesRead { get; private set; }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = base.Read(buffer, offset, count);
            BytesRead += read;
            return read;
        }
    }

    [Fact]
    public void DetectNoCharTagAtAllDefaultsToUtf8()
    {
        var bytes = Encoding.UTF8.GetBytes("0 HEAD\n1 GEDC\n0 TRLR\n");

        using var stream = new MemoryStream(bytes);
        var result = GedcomEncodingDetector.Detect(stream);

        Assert.False(result.IsAnsel);
        Assert.Equal("UTF-8", result.Encoding!.WebName.ToUpperInvariant());
    }

    [Fact]
    public void DetectUnrecognizedCharValueDefaultsToUtf8()
    {
        var bytes = Encoding.UTF8.GetBytes("0 HEAD\n1 CHAR MADE_UP_ENCODING\n0 TRLR\n");

        using var stream = new MemoryStream(bytes);
        var result = GedcomEncodingDetector.Detect(stream);

        Assert.False(result.IsAnsel);
        Assert.Equal("UTF-8", result.Encoding!.WebName.ToUpperInvariant());
    }

    [Fact]
    public void DetectNoBomCharLatin1ReturnsLatin1()
    {
        var bytes = Encoding.UTF8.GetBytes("0 HEAD\n1 CHAR LATIN-1\n0 TRLR\n");

        using var stream = new MemoryStream(bytes);
        var result = GedcomEncodingDetector.Detect(stream);

        Assert.False(result.IsAnsel);
        Assert.Same(Encoding.Latin1, result.Encoding);
    }

    [Fact]
    public void DetectNoBomCharIso88591ReturnsLatin1()
    {
        var bytes = Encoding.UTF8.GetBytes("0 HEAD\n1 CHAR ISO-8859-1\n0 TRLR\n");

        using var stream = new MemoryStream(bytes);
        var result = GedcomEncodingDetector.Detect(stream);

        Assert.False(result.IsAnsel);
        Assert.Same(Encoding.Latin1, result.Encoding);
    }
}

