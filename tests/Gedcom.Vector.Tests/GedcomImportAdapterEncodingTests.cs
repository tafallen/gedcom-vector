using System.Text;
using Gedcom.Vector;
using Gedcom.Vector.Tests.Writing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Gedcom.Vector.Tests.Gedcom;

public class GedcomImportAdapterEncodingTests
{
    static GedcomImportAdapterEncodingTests()
    {
        // GedcomEncodingDetector's own static constructor registers this too,
        // but this test constructs its Windows-1252 input bytes directly via
        // Encoding.GetEncoding(1252) before the adapter (and therefore the
        // detector) is ever invoked, so the test needs its own registration.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    private static GedcomImportAdapter CreateAdapter() =>
        new(NullLogger<GedcomImportAdapter>.Instance, Options.Create(new GedcomImportOptions()));

    [Fact]
    public void ParseUtf8WithBomDecodesNameCorrectly()
    {
        var gedcom = "0 HEAD\n1 CHAR UTF-8\n0 @I1@ INDI\n1 NAME Renée /École/\n0 TRLR\n";
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes(gedcom)).ToArray();

        var result = CreateAdapter().Parse(new MemoryStream(bytes));

        var name = Assert.Single(Assert.Single(result.Individuals).Names);
        Assert.Equal("Renée", name.GivenName);
        Assert.Equal("École", name.Surname);
    }

    [Fact]
    public void ParseUtf16WithBomDecodesNameCorrectly()
    {
        var gedcom = "0 HEAD\n1 CHAR UNICODE\n0 @I1@ INDI\n1 NAME Björn /Sørensen/\n0 TRLR\n";
        var bytes = new byte[] { 0xFF, 0xFE }.Concat(Encoding.Unicode.GetBytes(gedcom)).ToArray();

        var result = CreateAdapter().Parse(new MemoryStream(bytes));

        var name = Assert.Single(Assert.Single(result.Individuals).Names);
        Assert.Equal("Björn", name.GivenName);
        Assert.Equal("Sørensen", name.Surname);
    }

    [Fact]
    public void ParseDeclaredAnselDecodesCombiningDiacriticsCorrectly()
    {
        // "Muñoz" in ANSEL: M, u, [0xE4 tilde], n, o, z. "García" in ANSEL:
        // G, a, r, c, [0xE2 acute], i, a (the acute precedes the 'i' it modifies).
        var header = "0 HEAD\n1 CHAR ANSEL\n0 @I1@ INDI\n1 NAME "u8.ToArray();
        var nameBytes = new List<byte>();
        nameBytes.AddRange("Mu"u8.ToArray());
        nameBytes.Add(0xE4);
        nameBytes.AddRange("noz /Garc"u8.ToArray());
        nameBytes.Add(0xE2);
        nameBytes.AddRange("ia/"u8.ToArray());
        var trailer = "\n0 TRLR\n"u8.ToArray();

        var bytes = header.Concat(nameBytes).Concat(trailer).ToArray();

        var result = CreateAdapter().Parse(new MemoryStream(bytes));

        var name = Assert.Single(Assert.Single(result.Individuals).Names);
        Assert.Equal("Muñoz", name.GivenName);
        Assert.Equal("García", name.Surname);
    }

    [Fact]
    public void ParseDeclaredAnsiDecodesWindows1252Correctly()
    {
        var gedcom = "0 HEAD\n1 CHAR ANSI\n0 @I1@ INDI\n1 NAME François /Müller/\n0 TRLR\n";
        var bytes = Encoding.GetEncoding(1252).GetBytes(gedcom);

        var result = CreateAdapter().Parse(new MemoryStream(bytes));

        var name = Assert.Single(Assert.Single(result.Individuals).Names);
        Assert.Equal("François", name.GivenName);
        Assert.Equal("Müller", name.Surname);
    }

    [Fact]
    public void ParseNoCharTagDeclaredStillDefaultsToUtf8BackwardCompatibly()
    {
        var gedcom = "0 HEAD\n0 @I1@ INDI\n1 NAME John /Doe/\n0 TRLR\n";
        var bytes = Encoding.UTF8.GetBytes(gedcom);

        var result = CreateAdapter().Parse(new MemoryStream(bytes));

        var name = Assert.Single(Assert.Single(result.Individuals).Names);
        Assert.Equal("John", name.GivenName);
        Assert.Equal("Doe", name.Surname);
    }

    // A stream may return fewer bytes than asked for, so one short read must not decide the encoding.
    [Theory]
    [InlineData("ANSEL")]
    [InlineData("UTF-16LE")]
    [InlineData("UTF-16BE")]
    [InlineData("UTF-8")]
    [InlineData("UTF-8 BOM")]
    [InlineData("ANSI")]
    public void ParseOfAOneBytePerReadStreamMatchesTheMemoryStream(string encoding)
    {
        static string Text(string charset, string given) =>
            $"0 HEAD\r\n1 GEDC\r\n2 VERS 5.5.1\r\n1 CHAR {charset}\r\n0 @I1@ INDI\r\n1 NAME {given} /Baker/\r\n1 NOTE one\r\n2 CONT two\r\n0 TRLR\r\n";

        // In ANSEL, 0xE8 is a combining diaeresis before its letter.
        byte[] bytes = encoding switch
        {
            "ANSEL" => Encoding.Latin1.GetBytes(Text("ANSEL", "Zo\u00E8e")),
            "UTF-16LE" => [0xFF, 0xFE, .. Encoding.Unicode.GetBytes(Text("UNICODE", "Zo\u00EB"))],
            "UTF-16BE" => [0xFE, 0xFF, .. Encoding.BigEndianUnicode.GetBytes(Text("UNICODE", "Zo\u00EB"))],
            "UTF-8" => Encoding.UTF8.GetBytes(Text("UTF-8", "Zo\u00EB")),
            "UTF-8 BOM" => [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(Text("UTF-8", "Zo\u00EB"))],
            _ => Encoding.GetEncoding(1252).GetBytes(Text("ANSI", "Zo\u00EB")),
        };

        var expected = CreateAdapter().Parse(new MemoryStream(bytes));
        var actual = CreateAdapter().Parse(new OneBytePerReadStream(bytes));

        Assert.Equal("Zo\u00EB", Assert.Single(Assert.Single(expected.Individuals).Names).GivenName);
        Assert.Empty(GedcomDocumentComparer.Compare(expected, actual));
        Assert.Equal(expected.Diagnostics.Select(d => (d.Code, d.Line)), actual.Diagnostics.Select(d => (d.Code, d.Line)));
    }

    private sealed class OneBytePerReadStream(byte[] bytes) : MemoryStream(bytes)
    {
        // MemoryStream sends the span and async reads of a derived class here.
        public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(count, 1));
    }
}
