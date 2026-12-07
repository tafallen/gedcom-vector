using System.Text;
using Gedcom.Vector;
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
}

