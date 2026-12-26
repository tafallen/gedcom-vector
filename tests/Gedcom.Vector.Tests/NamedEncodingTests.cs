using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Tests.Writing;
using Gedcom.Vector.Writing;
using Xunit;

namespace Gedcom.Vector.Tests;

/// <summary>A read with a named encoding, which wins over the header's <c>CHAR</c>.</summary>
public class NamedEncodingTests
{
    private const string Person = "0 @I1@ INDI\n1 NAME Živa /Černič Šuštar/\n";
    private const string Trailer = "0 TRLR\n";

    // The test makes Windows-1250 bytes before the library, which registers this too, is used.
    static NamedEncodingTests() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    [Theory]
    [InlineData("windows-1250", 1250)]
    [InlineData("WINDOWS-1250", 1250)]
    [InlineData(" windows-1250 ", 1250)]
    [InlineData("x-cp1250", 1250)]
    [InlineData("iso-8859-2", 28592)]
    [InlineData("ibm852", 852)]
    [InlineData("x-mac-ce", 10029)]
    [InlineData("windows-1252", 1252)]
    [InlineData("windows-1253", 1253)]
    [InlineData("iso-8859-1", 28591)]
    [InlineData("utf-8", 65001)]
    [InlineData("UTF-8", 65001)]
    public void AcceptsTheName(string name, int codePage)
    {
        Assert.True(GedcomEncodingDetector.TryResolve(name, out var named));

        Assert.Equal(codePage, named!.Value.Encoding!.CodePage);
        Assert.Equal((false, 0, false), (named.Value.IsAnsel, named.Value.PreambleLength, named.Value.DeclaredNonUtf8));
    }

    [Theory]
    [InlineData("ANSEL")]
    [InlineData(" ansel ")]
    public void AcceptsAnsel(string name)
    {
        Assert.True(GedcomEncodingDetector.TryResolve(name, out var named));

        Assert.True(named!.Value.IsAnsel);
    }

    [Theory]
    [InlineData("utf-16")]
    [InlineData("utf-32")]
    [InlineData("utf-7")]
    [InlineData("shift_jis")]
    [InlineData("gb18030")]
    [InlineData("ibm037")]
    [InlineData("us-ascii")]
    [InlineData("1250")]
    [InlineData("cp1250")]
    [InlineData("ANSI")]
    [InlineData("nonsense")]
    public void RefusesTheName(string name)
    {
        Assert.False(GedcomEncodingDetector.TryResolve(name, out var named));

        Assert.Null(named);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void ABlankNameIsNotSet(string? name)
    {
        Assert.True(GedcomEncodingDetector.TryResolve(name, out var named));

        Assert.Null(named);
    }

    [Theory]
    [InlineData("ANSI")]
    [InlineData("UTF-8")]
    [InlineData("ANSEL")]
    [InlineData("UNICODE")]
    [InlineData(null)]
    public void TheNameWinsOverTheHeader(string? declared)
    {
        var document = Read(Windows1250(Head("5.5.1", declared) + Person + Trailer), "windows-1250");

        AssertRightName(document);
        Assert.DoesNotContain(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.UndecodableText);
        Assert.Equal(declared, document.Header.CharacterSet);
    }

    [Fact]
    public void Utf8NamedForAFileThatDeclaresAnsi() =>
        AssertRightName(Read(Encoding.UTF8.GetBytes(Head("5.5.1", "ANSI") + Person + Trailer), "UTF-8"));

    [Fact]
    public void AnselNamedForAFileThatDeclaresAnsi()
    {
        // In ANSEL, 0xE4 (tilde) and 0xE2 (acute) come before the letter they are on.
        var bytes = Encoding.Latin1.GetBytes(Head("5.5.1", "ANSI") + "0 @I1@ INDI\n1 NAME Mu\u00E4noz /Garc\u00E2ia/\n" + Trailer);

        AssertName(Read(bytes, "ANSEL"), "Muñoz", "García");
    }

    [Theory]
    [InlineData("utf-8", true)]
    [InlineData("utf-16", true)]
    [InlineData("utf-16", false)]
    [InlineData("utf-16BE", true)]
    [InlineData("utf-16BE", false)]
    public void UnicodeFilesWinOverTheName(string encodingName, bool withByteOrderMark)
    {
        var encoding = Encoding.GetEncoding(encodingName);
        byte[] bytes = [.. withByteOrderMark ? encoding.GetPreamble() : [], .. encoding.GetBytes(Head("5.5.1", "ANSI") + Person + Trailer)];

        AssertRightName(Read(bytes, "windows-1250"));
    }

    [Fact]
    public void TheNameDecidesTheVersion7Warning()
    {
        var text = Head("7.0", null) + Person + Trailer;

        var legacy = Read(Windows1250(text), "windows-1250");
        var utf8 = Read(Encoding.UTF8.GetBytes(text), "UTF-8");

        AssertRightName(legacy);
        AssertRightName(utf8);
        Assert.Contains(legacy.Diagnostics, d => d.Code == GedcomDiagnosticCode.NonUtf8Encoding);
        Assert.DoesNotContain(utf8.Diagnostics, d => d.Code == GedcomDiagnosticCode.NonUtf8Encoding);
    }

    // An xref with a space makes the reader read the file a second time.
    [Fact]
    public void SpacedXrefsAreReadWithTheName()
    {
        var text = Head("5.5.1", "ANSI") + Person + "1 NOTE @N 1@\n0 @N 1@ NOTE Černič\n" + Trailer;

        var document = Read(Windows1250(text), "windows-1250");

        AssertRightName(document);
        var note = Assert.Single(document.SharedNotes);
        Assert.Equal("Černič", note.Text);
        Assert.Equal(note.Xref, Assert.Single(document.Individuals[0].Notes).SharedNoteXref);
    }

    [Fact]
    public void AccentedXrefsResolve()
    {
        var text = Head("5.5.1", "ANSI") + "0 @Č1@ INDI\n1 NAME Živa /Černič Šuštar/\n1 FAMS @F1@\n0 @F1@ FAM\n1 HUSB @Č1@\n" + Trailer;

        var document = Read(Windows1250(text), "windows-1250");

        AssertRightName(document);
        Assert.Equal("@Č1@", document.Individuals[0].Xref);
        Assert.DoesNotContain(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.DanglingPointer);
        Assert.Contains("\n1 HUSB @Č1@\n", Write(document), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0 @I1@ INDI\n1 NAME John /Doe/\n")]
    public void AnEmptyOrHeadlessFileReadsAsBefore(string text)
    {
        var bytes = Encoding.ASCII.GetBytes(text);

        var expected = Read(bytes, null);
        var actual = Read(bytes, "windows-1250");

        Assert.Empty(GedcomDocumentComparer.Compare(expected, actual));
        Assert.Equal(expected.Diagnostics.Select(d => (d.Code, d.Line)), actual.Diagnostics.Select(d => (d.Code, d.Line)));
    }

    [Theory]
    [InlineData("windows-1250")]
    [InlineData("UTF-8")]
    public void ReadsInParallelWithTheName(string name)
    {
        var text = new StringBuilder(Head("5.5.1", "ANSI"));
        for (var i = 1; i <= 800; i++)
        {
            text.Append("0 @I").Append(i).Append("@ INDI\n1 NAME Živa /Černič Šuštar/\n");
        }

        text.Append(Trailer);
        var bytes = Encoding.GetEncoding(name).GetBytes(text.ToString());

        var parallel = ReadResult(bytes, new GedcomReadOptions { NamedEncoding = Resolve(name), MaxDegreeOfParallelism = 4, ParallelThresholdBytes = 0 });
        var single = Read(bytes, name);

        Assert.True(parallel.ReadInParallel);
        Assert.Equal(800, parallel.Document.Individuals.Count);
        Assert.All(parallel.Document.Individuals, i => Assert.Equal("Černič Šuštar", i.Names[0].Surname));
        Assert.Equal(Write(single), Write(parallel.Document));
    }

    private static string Head(string version, string? declared) =>
        "0 HEAD\n1 GEDC\n2 VERS " + version + "\n" + (declared is null ? "" : "1 CHAR " + declared + "\n");

    private static byte[] Windows1250(string text) => Encoding.GetEncoding(1250).GetBytes(text);

    private static GedcomEncodingResult? Resolve(string? name)
    {
        Assert.True(GedcomEncodingDetector.TryResolve(name, out var named));
        return named;
    }

    private static GedcomDocument Read(byte[] bytes, string? name) => ReadResult(bytes, new GedcomReadOptions { NamedEncoding = Resolve(name) }).Document;

    private static GedcomReadResult ReadResult(byte[] bytes, GedcomReadOptions options)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        return GedcomDocumentReader.Read(stream, options);
    }

    private static string Write(GedcomDocument document) => GedcomDocumentWriter.WriteToString(document, WriterTestHelper.Lf, out _);

    private static void AssertRightName(GedcomDocument document) => AssertName(document, "Živa", "Černič Šuštar");

    private static void AssertName(GedcomDocument document, string given, string surname)
    {
        var name = Assert.Single(Assert.Single(document.Individuals).Names);
        Assert.Equal((given, surname), (name.GivenName, name.Surname));
    }
}
