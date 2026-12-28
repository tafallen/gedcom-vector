using System.Text;
using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Tests.Conversion;
using Gedcom.Vector.Tests.Mapping;
using Gedcom.Vector.Tests.Writing;
using Xunit;

namespace Gedcom.Vector.Tests.Parsing;

/// <summary>
/// 5.5.1 allows spaces in an xref. A value with spaces between <c>@</c> signs is a pointer only when a record of the same
/// 5.5.1 file has exactly that xref; any other is text.
/// </summary>
public class SpacedXrefTests
{
    private const string Head551 = "0 HEAD\n1 SUBM @U1@\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n";
    private const string Out551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 SUBM @U1@\n1 CHAR UTF-8\n";
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n";
    private const string Tail = "0 @U1@ SUBM\n1 NAME N\n0 TRLR\n";

    // The record that makes the file one that is read twice.
    private const string SpacedNote = "0 @my note@ NOTE Text\n";

    private static GedcomReadResult ReadBytes(byte[] bytes, GedcomReadOptions? options = null, DiagnosticBag? collector = null)
    {
        using var stream = new MemoryStream(bytes);
        return GedcomDocumentReader.Read(stream, options ?? new GedcomReadOptions { RecordLineAccounting = true }, collector);
    }

    private static GedcomReadResult Read(string text) => ReadBytes(Encoding.UTF8.GetBytes(text));

    // What the document holds, what a 5.5.1 write gives and what a conversion to 7.0 gives, for text in pointer form.
    public static TheoryData<string, string, string> TextInPointerForm => new()
    {
        { "0 @I1@ INDI\n1 NOTE @some words@\n", "0 @I1@ INDI\n1 NOTE @@some words@\n", "0 @I1@ INDI\n1 NOTE @@some words@\n" },
        {
            "0 @I1@ INDI\n1 SOUR @the old book@\n2 TEXT @first line@\n3 CONT second\n",
            "0 @I1@ INDI\n1 SOUR @@the old book@\n2 TEXT @@first line@\n3 CONT second\n",
            "0 @I1@ INDI\n1 SOUR @S1@\n0 @S1@ SOUR\n1 TITL @@the old book@\n1 TEXT @@first line@\n2 CONT second\n"
        },
        { "0 @I1@ INDI\n1 _EMAIL @john at home@\n", "0 @I1@ INDI\n1 _EMAIL @@john at home@\n", "0 @I1@ INDI\n1 _EMAIL @@john at home@\n" },
        { "0 @I1@ INDI\n1 OCCU @a b@\n", "0 @I1@ INDI\n1 OCCU @@a b@\n", "0 @I1@ INDI\n1 OCCU @@a b@\n" },
        { "0 @I1@ INDI\n1 NAME @John /Smith/ x@\n", "0 @I1@ INDI\n1 NAME @@John /Smith/ x@\n", "0 @I1@ INDI\n1 NAME @@John /Smith/ x@\n" },
        {
            "0 @I1@ INDI\n1 SOUR @S1@\n2 PAGE @see p 4@\n0 @S1@ SOUR\n1 TITL T\n",
            "0 @I1@ INDI\n1 SOUR @S1@\n2 PAGE @@see p 4@\n0 @S1@ SOUR\n1 TITL T\n",
            "0 @I1@ INDI\n1 SOUR @S1@\n2 PAGE @@see p 4@\n0 @S1@ SOUR\n1 TITL T\n"
        },
        { "0 @N2@ NOTE @some words@\n1 CONT more\n", "0 @N2@ NOTE @@some words@\n1 CONT more\n", "0 @N2@ SNOTE @@some words@\n1 CONT more\n" },
        { "0 @I1@ INDI\n1 NOTE @some words@\n2 CONT more text\n", "0 @I1@ INDI\n1 NOTE @@some words@\n2 CONT more text\n", "0 @I1@ INDI\n1 NOTE @@some words@\n2 CONT more text\n" },
    };

    [Theory]
    [MemberData(nameof(TextInPointerForm))]
    public void TextInPointerFormIsText(string body, string written, string converted)
    {
        var document = WriterTestHelper.Read(Head551 + body + Tail);

        Assert.Empty(document.Diagnostics);
        Assert.Empty(document.ExtensionRecords);
        Assert.All(document.Individuals, i => Assert.True(i.Extensions.TrueForAll(e => e.Structure is { Tag: "_EMAIL", ValueIsPointer: false })));
        Assert.Equal(Ordered(Out551 + written + Tail), Ordered(WriterTestHelper.WriteAndReread(document).Text));
        var (output, result, _) = ConversionTestHelper.ConvertAndWrite(Head551 + body + Tail, GedcomSpecVersion.Gedcom70);
        Assert.Equal(Ordered(Head70 + converted + Tail), Ordered(output));
        Assert.Empty(result.Report.Diagnostics);
    }

    // The records of a file in text order: a conversion puts a new record last.
    private static string Ordered(string text) =>
        string.Join('\n', text.Split("\n0 ").Select(r => r.TrimEnd('\n')).Order(StringComparer.Ordinal));

    [Theory]
    [MemberData(nameof(TextInPointerForm))]
    public void TextInPointerFormIsTextBesideARecordWithSpacesToo(string body, string written, string converted)
    {
        // The same text in a file with a real xref with spaces, which is read twice.
        var document = WriterTestHelper.Read(Head551 + body + SpacedNote + Tail);

        Assert.Empty(document.Diagnostics);
        Assert.Empty(document.ExtensionRecords);
        Assert.Equal(Ordered(Out551 + written + SpacedNote + Tail), Ordered(WriterTestHelper.WriteAndReread(document).Text));
        var (output, _, _) = ConversionTestHelper.ConvertAndWrite(Head551 + body + SpacedNote + Tail, GedcomSpecVersion.Gedcom70);
        Assert.Equal(Ordered(Head70 + converted + "0 @MY_NOTE@ SNOTE Text\n" + Tail), Ordered(output));
    }

    [Theory]
    [InlineData("0 @I1@ INDI\n1 NOTE @my note@\n1 NOTE @my notes@\n2 CONT more\n0 @my note@ NOTE Text\n")]
    [InlineData("0 @my note@ NOTE Text\n0 @I1@ INDI\n1 NOTE @my note@\n1 NOTE @my notes@\n2 CONT more\n")]
    public void APointerMayComeBeforeOrAfterItsRecord(string body)
    {
        var (text, diagnostics, document) = WriterTestHelper.WriteAndReread(WriterTestHelper.Read(Out551 + body + Tail));

        Assert.Equal(Out551 + body.Replace("@my notes@", "@@my notes@", StringComparison.Ordinal) + Tail, text);
        Assert.Empty(diagnostics);
        Assert.Empty(document.Diagnostics);
        var notes = document.Individuals[0].Notes;
        Assert.Equal(["@my note@", null], notes.Select(n => n.SharedNoteXref));
        Assert.Equal([null, "@my notes@\nmore"], notes.Select(n => n.Text));
        Assert.Equal("@my note@", Assert.Single(document.SharedNotes).Xref);
    }

    [Fact]
    public void AHeaderPointerToAnXrefWithSpacesIsResolved()
    {
        var document = WriterTestHelper.Read("0 HEAD\n1 SUBM @sub one@\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n1 COPR @all rights@\n0 @sub one@ SUBM\n1 NAME N\n0 TRLR\n");

        Assert.Empty(document.Diagnostics);
        Assert.Equal("@sub one@", document.Header.SubmitterXref);
        Assert.Equal("@all rights@", document.Header.Copyright);
    }

    [Fact]
    public void SevenHasNoPointerWithSpaces()
    {
        // The header and the first record are read before the version is known.
        const string Input = "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 COPR @all rights reserved@\n1 SUBM @U1@\n1 NOTE @some words@\n2 CONT more\n"
            + "0 @N1@ SNOTE @some words@\n1 CONT more\n0 @N2@ SNOTE @some words@\n" + Tail;

        var document = WriterTestHelper.Read(Input);

        Assert.Empty(document.Diagnostics);
        Assert.Empty(document.ExtensionRecords);
        Assert.Empty(document.Header.Extensions);
        Assert.Equal("@all rights reserved@", document.Header.Copyright);
        Assert.Equal("@some words@\nmore", document.Header.Note!.Text);
        Assert.Equal(["@some words@\nmore", "@some words@"], document.SharedNotes.Select(n => n.Text));
        Assert.Empty(WriterTestHelper.WriteAndReread(document).Diagnostics);
    }

    [Fact]
    public void SevenReadsAValueThatNamesARecordWithSpacesAsText()
    {
        var document = WriterTestHelper.Read(Head70 + "0 @my note@ SNOTE @my note@\n1 CONT more\n0 @I1@ INDI\n1 NOTE @my note@\n" + Tail);

        Assert.Equal("@my note@\nmore", Assert.Single(document.SharedNotes).Text);
        Assert.Equal("@my note@", Assert.Single(document.Individuals[0].Notes).Text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0 @my note@ NOTE T\xE8uext\n")]
    public void AnselTextInPointerFormIsDecoded(string record)
    {
        // 0xE8 is the umlaut, before its letter; 0xFF is not defined.
        var text = Head551.Replace("UTF-8", "ANSEL", StringComparison.Ordinal)
            + "0 @I1@ INDI\n1 OCCU @M\xE8uller K\xE8oln@\n1 NOTE @M\xE8uller K\xE8oln@\n1 NOTE @a b\xFF@\n" + record + Tail;

        var document = ReadBytes(Encoding.Latin1.GetBytes(text)).Document;

        Assert.Equal("@Müller Köln@", document.Individuals[0].Attributes[0].Value);
        Assert.Equal("@Müller Köln@", document.Individuals[0].Notes[0].Text);
        var diagnostic = Assert.Single(document.Diagnostics);
        Assert.Equal((GedcomDiagnosticCode.UndecodableText, 10), (diagnostic.Code, diagnostic.Line));
        if (record.Length > 0)
        {
            Assert.Equal("Tüext", Assert.Single(document.SharedNotes).Text);
        }
    }

    [Fact]
    public void AnAnselPointerMatchesItsXrefUndecoded()
    {
        var text = Head551.Replace("UTF-8", "ANSEL", StringComparison.Ordinal)
            + "0 @I1@ INDI\n1 NOTE @M\xE8uller K\xE8oln@\n1 OCCU M\xE8uller\n0 @M\xE8uller K\xE8oln@ NOTE Text\n" + Tail;

        var document = ReadBytes(Encoding.Latin1.GetBytes(text)).Document;

        Assert.Empty(document.Diagnostics);
        Assert.Equal("Müller", document.Individuals[0].Attributes[0].Value);
        Assert.Equal(document.SharedNotes[0].Xref, document.Individuals[0].Notes[0].SharedNoteXref);
    }

    // Nothing of the first read shows in the result of the second.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(100)]
    public void AFileReadTwiceReportsEachLineOnce(int maxDiagnostics)
    {
        const string Body = "0 @I1@ INDI\n1  SEX M\n\n1 NOTE @my note@\n2 CONT x\nstray\n1 B!D x\n";
        var options = new GedcomReadOptions { RecordLineAccounting = true, MaxDiagnostics = maxDiagnostics };
        var twice = ReadBytes(Encoding.UTF8.GetBytes(Head551 + Body + SpacedNote + Tail), options);
        var once = ReadBytes(Encoding.UTF8.GetBytes(Head551 + (Body + SpacedNote).Replace("my note", "my_note", StringComparison.Ordinal) + Tail), options);

        Assert.NotEmpty(once.Document.Diagnostics);
        Assert.Equal(once.Document.Diagnostics.Select(Fields), twice.Document.Diagnostics.Select(Fields));
        Assert.Equal(once.Accounting!.LineCount, twice.Accounting!.LineCount);
        ModelAssert.FullyAccounted(twice);
    }

    private static (GedcomDiagnosticCode Code, int? Line, string? Path, string Message) Fields(GedcomDiagnostic diagnostic) =>
        (diagnostic.Code, diagnostic.Line, diagnostic.TagPath, diagnostic.Message);

    [Theory]
    [InlineData(1, 0)]
    [InlineData(1, 3)]
    [InlineData(5, 1)]
    [InlineData(5, 5)]
    [InlineData(5, 9)]
    [InlineData(100, 2)]
    public void ACallersCollectorHoldsNothingOfTheFirstRead(int maxDiagnostics, int before)
    {
        const string Body = "0 @I1@ INDI\n1  SEX M\n1 NOTE @my note@\n1  SEX F\n1 B!D x\n";

        var twice = Collect(Body + SpacedNote);
        var once = Collect((Body + SpacedNote).Replace("my note", "my_note", StringComparison.Ordinal));

        Assert.Equal(once.Items.Select(Fields), twice.Items.Select(Fields));
        Assert.Equal(once.SuppressedCount, twice.SuppressedCount);

        DiagnosticBag Collect(string body)
        {
            var bag = new DiagnosticBag(maxDiagnostics, GedcomDiagnosticCode.InvalidTag);
            for (var i = 0; i < before; i++)
            {
                bag.Add(GedcomDiagnosticCode.ExtraDelimiter, 1000 + i);
            }

            // Reading the items puts the truncation entry at their end.
            _ = bag.Items;
            ReadBytes(Encoding.UTF8.GetBytes(Head551 + body + Tail), collector: bag);
            return bag;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BothPublicReadPathsReadFromTheStart(bool isAsync)
    {
        using var stream = new MemoryStream([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(Head551 + "0 @I1@ INDI\n1 NOTE @my note@\n1 NOTE @my notes@\n" + SpacedNote + Tail)]);
        stream.Position = 40;
        var adapter = new GedcomImportAdapter();

        var document = isAsync ? await adapter.ParseAsync(stream) : adapter.Parse(stream);

        Assert.Empty(document.Diagnostics);
        Assert.Equal(["@my note@", null], document.Individuals[0].Notes.Select(n => n.SharedNoteXref));
    }

    // A record of any tag has the xref, also one the library does not know.
    [Fact]
    public void AnExtensionRecordWithSpacesIsARecordToo()
    {
        var document = WriterTestHelper.AssertRoundTrip(Out551 + "0 @I1@ INDI\n1 _LOC @old town@\n0 @old town@ _LOC\n1 NAME X\n" + Tail);

        Assert.True(document.Individuals[0].Extensions[0].Structure.ValueIsPointer);
        Assert.Equal("@old town@", Assert.Single(document.ExtensionRecords).Structure.Xref);
    }

    [Fact]
    public void OnlyAFileWithAnXrefWithSpacesIsReadTwice()
    {
        Assert.Equal(2, Reads(Head551 + "0 @I1@ INDI\n1 NOTE @my note@\n" + SpacedNote + Tail));
        Assert.Equal(1, Reads(Head551 + "0 @I1@ INDI\n1 NOTE @my note@\n" + Tail));
        Assert.Equal(1, Reads(Head70 + "0 @my note@ SNOTE Text\n" + Tail));

        static int Reads(string text)
        {
            using var stream = new RewindCountingStream(Encoding.UTF8.GetBytes(text));
            _ = GedcomDocumentReader.Read(stream);
            return stream.Rewinds;
        }
    }

    // What the caller put in a pointer member is a pointer, whatever records there are: only a read of a file asks for one.
    [Fact]
    public void AConversionKeepsAPointerToNoRecord()
    {
        var document = WriterTestHelper.Read(Head551 + "0 @I1@ INDI\n1 NOTE @some words@\n" + Tail);
        document.Individuals[0].Notes.Add(new NoteStructure { SharedNoteXref = "@no record@" });

        var result = GedcomVersionConverter.Convert(document, GedcomSpecVersion.Gedcom551);

        Assert.Equal([null, "@no record@"], result.Document.Individuals[0].Notes.Select(n => n.SharedNoteXref));
        Assert.Equal(["@some words@", null], result.Document.Individuals[0].Notes.Select(n => n.Text));
    }

    // The writer refuses what would read back as another line.
    [Fact]
    public void AnXrefWithSpacesIsWrittenOnlyBeforeAWordThatIsClearlyATag()
    {
        Assert.Equal("0 @my note@ PLACE x\n", new GedcomStructure { Xref = "@my note@", Tag = "PLACE", Value = "x" }.ToGedcomText(GedcomSpecVersion.Gedcom551));
        Assert.Throws<InvalidOperationException>(() => new GedcomStructure { Xref = "@my note@", Tag = "said", Value = "x" }.ToGedcomText(GedcomSpecVersion.Gedcom551));
    }

    private sealed class RewindCountingStream(byte[] bytes) : MemoryStream(bytes)
    {
        public int Rewinds { get; private set; }

        public override long Position
        {
            get => base.Position;
            set
            {
                Rewinds += value == 0 ? 1 : 0;
                base.Position = value;
            }
        }
    }
}
