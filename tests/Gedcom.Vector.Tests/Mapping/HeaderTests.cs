using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Parsing.Mapping;
using Xunit;

namespace Gedcom.Vector.Tests.Mapping;

public class HeaderTests
{
    // Reads a whole file (the text holds its own HEAD), with line and model accounting on.
    private static GedcomReadResult Read(string text, bool assertAccounted = true)
    {
        GedcomReadResult result;
        using (var stream = new MemoryStream(new UTF8Encoding(false).GetBytes(text), writable: false))
        {
            result = GedcomDocumentReader.Read(stream, new GedcomReadOptions { RecordLineAccounting = true });
        }

        if (assertAccounted)
        {
            ModelAssert.FullyAccounted(result);
        }

        return result;
    }

    private static IEnumerable<GedcomDiagnosticCode> Codes(GedcomDocument document) => document.Diagnostics.Select(d => d.Code);

    // The pointers a record queues, in order, mapped through the real document map.
    private static List<(string Xref, RecordKind Kind)> QueuedPointers(string record, GedcomSpecVersion version)
    {
        var context = new MapContext(version, new DiagnosticBag(100), null);
        var mapper = new GedcomModelMapper(new GedcomDocument(), context);
        mapper.MapRecord(GedcomStructure.ParseGedcomText(record, version), 0);
        return context.Pointers.Select(p => (p.Xref, p.Expected)).ToList();
    }

    private const string Header551 =
        "0 HEAD\n"
        + "1 SOUR FAMAPP\n"
        + "2 VERS 3.1\n"
        + "2 NAME Family App\n"
        + "2 CORP Acme Inc\n"
        + "3 ADDR 1 Main Street\n"
        + "4 CITY Town\n"
        + "3 PHON 555-0100\n"
        + "3 PHON 555-0101\n"
        + "3 EMAIL info@example.com\n"
        + "3 FAX 555-0102\n"
        + "3 WWW https://example.com\n"
        + "2 DATA Source Data\n"
        + "3 DATE 1 JAN 2020\n"
        + "4 TIME 10:00:00\n"
        + "3 COPR (c) data owner\n"
        + "1 DEST ANSTFILE\n"
        + "1 _APP extension between standard tags\n"
        + "1 DATE 2 FEB 2021\n"
        + "2 TIME 11:12:13\n"
        + "1 SUBM @U1@\n"
        + "1 SUBN @N1@\n"
        + "1 FILE out.ged\n"
        + "1 COPR (c) 2021\n"
        + "1 GEDC\n"
        + "2 VERS 5.5.1\n"
        + "2 FORM LINEAGE-LINKED\n"
        + "1 CHAR UTF-8\n"
        + "2 VERS 1.0\n"
        + "1 LANG English\n"
        + "1 PLAC\n"
        + "2 FORM City, County, State, Country\n"
        + "1 NOTE a header note\n"
        + "2 CONT second line\n"
        + "0 @U1@ SUBM\n"
        + "1 NAME A\n"
        + "0 @N1@ SUBN\n"
        + "1 SUBM @U1@\n"
        + "0 TRLR\n";

    [Fact]
    public void MapsFullHeader551()
    {
        var document = Read(Header551).Document;

        var header = document.Header;
        Assert.Equal(0, header.SourceOrder);
        var source = Assert.IsType<HeaderSource>(header.SourceSystem);
        Assert.Equal("FAMAPP", source.Id);
        Assert.Equal("3.1", source.Version);
        Assert.Equal("Family App", source.Name);
        Assert.Equal(0, source.SourceOrder);
        var corporation = Assert.IsType<Corporation>(source.Corporation);
        Assert.Equal("Acme Inc", corporation.Name);
        Assert.Equal(2, corporation.SourceOrder);
        Assert.Equal("1 Main Street", corporation.Address!.Text);
        Assert.Equal("Town", corporation.Address.City);
        Assert.Equal(["555-0100", "555-0101"], corporation.Contact!.Phones);
        Assert.Equal(["info@example.com"], corporation.Contact.Emails);
        Assert.Equal(["555-0102"], corporation.Contact.Faxes);
        Assert.Equal(["https://example.com"], corporation.Contact.WebPages);
        var data = Assert.IsType<HeaderSourceData>(source.Data);
        Assert.Equal("Source Data", data.Name);
        Assert.Equal("1 JAN 2020", data.Date!.Raw);
        Assert.Equal("10:00:00", data.Date.Time!.Raw);
        Assert.Equal("(c) data owner", data.Copyright);
        Assert.Equal("ANSTFILE", header.Destination);
        Assert.Equal("2 FEB 2021", header.TransmissionDate!.Raw);
        Assert.Equal("11:12:13", header.TransmissionDate.Time!.Raw);
        Assert.Equal("@U1@", header.SubmitterXref);
        Assert.Equal("@N1@", header.SubmissionXref);
        Assert.Equal("out.ged", header.FileName);
        Assert.Equal("(c) 2021", header.Copyright);
        Assert.Equal("5.5.1", header.Format!.Version);
        Assert.Equal("LINEAGE-LINKED", header.Format.Form!.Name);
        Assert.Equal(8, header.Format.SourceOrder);
        Assert.Equal(1, header.Format.Form.SourceOrder);
        Assert.Equal("UTF-8", header.CharacterSet);
        Assert.Equal("1.0", header.CharacterSetVersion);
        Assert.Equal("English", header.Language);
        Assert.Equal("City, County, State, Country", header.PlaceForm);
        Assert.Equal("a header note\nsecond line", header.Note!.Text);
        Assert.Equal(12, header.Note.SourceOrder);
        Assert.Empty(header.Schema);
        var extension = Assert.Single(header.Extensions);
        Assert.Equal("_APP", extension.Structure.Tag);
        Assert.Equal(2, extension.SourceOrder);
        Assert.Equal(GedcomSpecVersion.Gedcom551, document.SourceVersion);
        Assert.Empty(document.ExtensionRecords);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void MapsFullHeader70WithSchema()
    {
        var document = Read(
            "0 HEAD\n"
            + "1 GEDC\n"
            + "2 VERS 7.0\n"
            + "1 SCHMA\n"
            + "2 TAG _SKYPEID http://xmlns.com/foaf/0.1/skypeID\n"
            + "2 TAG _JUST https://example.com/just\n"
            + "1 SOUR APP\n"
            + "2 VERS 1\n"
            + "2 NAME N\n"
            + "2 CORP Co\n"
            + "3 ADDR 2 Side Road\n"
            + "3 PHON 555-0100\n"
            + "2 DATA D\n"
            + "3 DATE 5 MAR 2022\n"
            + "4 TIME 01:02:03\n"
            + "3 COPR cd\n"
            + "1 DEST d\n"
            + "1 DATE 6 APR 2023\n"
            + "2 TIME 05:06:07Z\n"
            + "1 SUBM @U1@\n"
            + "1 COPR cc\n"
            + "1 LANG en\n"
            + "1 PLAC\n"
            + "2 FORM City, Country\n"
            + "1 NOTE n\n"
            + "2 MIME text/plain\n"
            + "2 LANG en\n"
            + "1 _SKYPEID abc\n"
            + "0 @U1@ SUBM\n"
            + "1 NAME A\n"
            + "0 TRLR\n").Document;

        var header = document.Header;
        Assert.Equal(GedcomSpecVersion.Gedcom70, document.SourceVersion);
        Assert.Equal("7.0", header.Format!.Version);
        Assert.Null(header.Format.Form);
        Assert.Null(header.CharacterSet);
        Assert.Equal([new SchemaTag("_SKYPEID", "http://xmlns.com/foaf/0.1/skypeID"), new SchemaTag("_JUST", "https://example.com/just")], header.Schema);
        var source = header.SourceSystem!;
        Assert.Equal("APP", source.Id);
        Assert.Equal("1", source.Version);
        Assert.Equal("N", source.Name);
        Assert.Equal("Co", source.Corporation!.Name);
        Assert.Equal("2 Side Road", source.Corporation.Address!.Text);
        Assert.Equal(["555-0100"], source.Corporation.Contact!.Phones);
        Assert.Equal("D", source.Data!.Name);
        Assert.Equal("5 MAR 2022", source.Data.Date!.Raw);
        Assert.Equal("01:02:03", source.Data.Date.Time!.Raw);
        Assert.Equal("cd", source.Data.Copyright);
        Assert.Equal("d", header.Destination);
        Assert.Equal("6 APR 2023", header.TransmissionDate!.Raw);
        Assert.Equal("05:06:07Z", header.TransmissionDate.Time!.Raw);
        Assert.Equal("@U1@", header.SubmitterXref);
        Assert.Null(header.SubmissionXref);
        Assert.Equal("cc", header.Copyright);
        Assert.Equal("en", header.Language);
        Assert.Equal("City, Country", header.PlaceForm);
        Assert.Equal("n", header.Note!.Text);
        Assert.Equal("text/plain", header.Note.MimeType);
        Assert.Equal("en", header.Note.Language);
        var extension = Assert.Single(header.Extensions);
        Assert.Equal("_SKYPEID", extension.Structure.Tag);
        Assert.Equal("http://xmlns.com/foaf/0.1/skypeID", extension.Structure.ExtensionUri);
        Assert.Equal(10, extension.SourceOrder);
        Assert.Empty(document.Diagnostics);
    }

    [Theory]
    [InlineData("2 TAG _NOSPACE\n")]
    [InlineData("2 TAG NOUNDERSCORE https://example.com/x\n")]
    [InlineData("2 TAG _ONLYSPACE \n")]
    [InlineData("2 TAG\n")]
    [InlineData("2 _EXT x\n")]
    [InlineData("2 TAG _GOOD https://example.com/good\n3 _SUB y\n")]
    [InlineData("2 NOTE standard but not allowed\n")]
    public void MalformedSchemaIsKeptWhole(string entry)
    {
        var document = Read(
            "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SCHMA\n2 TAG _FIRST https://example.com/first\n" + entry + "0 TRLR\n").Document;

        var header = document.Header;
        Assert.Empty(header.Schema);
        var kept = Assert.Single(header.Extensions);
        Assert.Equal("SCHMA", kept.Structure.Tag);
        Assert.Equal(1, kept.SourceOrder);
        var diagnostic = Assert.Single(document.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.UnexpectedSubstructure, diagnostic.Code);
        Assert.Equal("HEAD.SCHMA", diagnostic.TagPath);
    }

    [Fact]
    public void SecondSchemaIsKeptAsAnExtension()
    {
        var document = Read(
            "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SCHMA\n2 TAG _A https://example.com/a\n1 SCHMA\n2 TAG _B https://example.com/b\n0 TRLR\n").Document;

        Assert.Equal([new SchemaTag("_A", "https://example.com/a")], document.Header.Schema);
        Assert.Equal("SCHMA", Assert.Single(document.Header.Extensions).Structure.Tag);
        Assert.Equal(GedcomDiagnosticCode.CardinalityExceeded, Assert.Single(document.Diagnostics).Code);
    }

    [Fact]
    public void SecondHeaderIsExtensionRecord()
    {
        var document = Read("0 HEAD\n1 GEDC\n2 VERS 7.0\n1 DEST first\n0 HEAD\n1 DEST second\n0 TRLR\n").Document;

        Assert.Equal("first", document.Header.Destination);
        Assert.Equal(0, document.Header.SourceOrder);
        var extensionRecord = Assert.Single(document.ExtensionRecords);
        Assert.Equal("HEAD", extensionRecord.Structure.Tag);
        Assert.Equal(1, extensionRecord.SourceOrder);
        var diagnostic = Assert.Single(document.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.CardinalityExceeded, diagnostic.Code);
    }

    [Fact]
    public void HeaderWithAPayloadOrXrefIsKeptWhole()
    {
        var document = Read("0 @H1@ HEAD x\n1 GEDC\n2 VERS 7.0\n0 TRLR\n").Document;

        var extensionRecord = Assert.Single(document.ExtensionRecords);
        Assert.Equal("HEAD", extensionRecord.Structure.Tag);
        Assert.Equal(GedcomDiagnosticCode.InvalidPayload, Assert.Single(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.InvalidPayload).Code);
        Assert.Null(document.Header.SourceOrder);
    }

    [Fact]
    public void HeaderWithoutOptionalPartsLeavesThemNull()
    {
        var document = Read("0 HEAD\n1 GEDC\n2 VERS 7.0\n0 TRLR\n").Document;

        var header = document.Header;
        Assert.Null(header.SourceSystem);
        Assert.Null(header.TransmissionDate);
        Assert.Null(header.Note);
        Assert.Null(header.PlaceForm);
        Assert.Empty(header.Schema);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void HeaderPointersAreQueued()
    {
        Assert.Equal(
            [("@U1@", RecordKind.Submitter), ("@N1@", RecordKind.Submission)],
            QueuedPointers("0 HEAD\n1 SUBM @U1@\n1 SUBN @N1@\n", GedcomSpecVersion.Gedcom551));
        Assert.Equal(
            [("@U1@", RecordKind.Submitter), ("@S1@", RecordKind.SharedNote)],
            QueuedPointers("0 HEAD\n1 SUBM @U1@\n1 SNOTE @S1@\n", GedcomSpecVersion.Gedcom70));
        Assert.Equal(
            [("@VOID@", RecordKind.Submitter)],
            QueuedPointers("0 HEAD\n1 SUBM @VOID@\n", GedcomSpecVersion.Gedcom70));
    }

    [Fact]
    public void HeaderSubmitterPointerResolvesToTheSubmitterRecord()
    {
        var in70 = Read("0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n0 @U1@ SUBM\n1 NAME A\n0 TRLR\n").Document;
        Assert.Equal("@U1@", in70.Header.SubmitterXref);
        Assert.Empty(in70.Diagnostics);

        var in551 = Read(
            "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 SUBM @U1@\n1 SUBN @N1@\n"
            + "0 @U1@ SUBM\n1 NAME A\n0 @N1@ SUBN\n1 SUBM @U1@\n0 TRLR\n").Document;
        Assert.Empty(in551.Diagnostics);

        // The kinds are checked: a pointer to a repository, or a submitter named as the submission, is a mismatch.
        var wrong = Read(
            "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 SUBM @R1@\n1 SUBN @U1@\n"
            + "0 @R1@ REPO\n1 NAME R\n0 @U1@ SUBM\n1 NAME A\n0 TRLR\n").Document;
        Assert.Equal(
            [GedcomDiagnosticCode.PointerTargetMismatch, GedcomDiagnosticCode.PointerTargetMismatch],
            Codes(wrong));
        Assert.All(wrong.Diagnostics, d => Assert.StartsWith("HEAD.", d.TagPath, StringComparison.Ordinal));
    }

    [Fact]
    public void HeaderPointerWithTextIsKeptWhole()
    {
        var document = Read("0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM not a pointer\n0 TRLR\n").Document;

        Assert.Null(document.Header.SubmitterXref);
        Assert.Equal("SUBM", Assert.Single(document.Header.Extensions).Structure.Tag);
        Assert.Equal(GedcomDiagnosticCode.InvalidPayload, Assert.Single(document.Diagnostics).Code);
    }

    [Fact]
    public void Header551NoteIsPlainTextAndSingle()
    {
        var document = Read(
            "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 NOTE first\n1 NOTE second\n1 SUBM @VOID@\n0 TRLR\n").Document;

        Assert.Equal("first", document.Header.Note!.Text);
        Assert.Null(document.Header.Note.SharedNoteXref);
        Assert.Equal("second", Assert.Single(document.Header.Extensions).Structure.Value);
        Assert.Equal(GedcomDiagnosticCode.CardinalityExceeded, Assert.Single(document.Diagnostics).Code);

        // A 5.5.1 header note is not a pointer: the table has no pointer target for it.
        var pointer = Read("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 NOTE @N1@\n0 TRLR\n").Document;
        Assert.Null(pointer.Header.Note);
        Assert.Equal("NOTE", Assert.Single(pointer.Header.Extensions).Structure.Tag);
        Assert.Equal(GedcomDiagnosticCode.InvalidPayload, Assert.Single(pointer.Diagnostics).Code);
    }

    [Fact]
    public void Header70SharedNoteIsAPointer()
    {
        var document = Read("0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SNOTE @VOID@\n0 TRLR\n").Document;

        var note = Assert.IsType<NoteStructure>(document.Header.Note);
        Assert.Equal("@VOID@", note.SharedNoteXref);
        Assert.Null(note.Text);
        Assert.Equal(1, note.SourceOrder);
        Assert.Empty(document.Diagnostics);
    }

    [Theory]
    [InlineData("1 NOTE inline\n1 SNOTE @VOID@\n", "NOTE", "SNOTE")]
    [InlineData("1 SNOTE @VOID@\n1 NOTE inline\n", "SNOTE", "NOTE")]
    [InlineData("1 NOTE one\n1 NOTE two\n", "NOTE", "NOTE")]
    public void Header70NoteAndSharedNoteShareOneSlot(string notes, string keptTag, string extensionTag)
    {
        var document = Read("0 HEAD\n1 GEDC\n2 VERS 7.0\n" + notes + "0 TRLR\n").Document;

        var note = Assert.IsType<NoteStructure>(document.Header.Note);
        Assert.Equal(1, note.SourceOrder);
        Assert.Equal(keptTag == "SNOTE", note.IsShared);
        var extension = Assert.Single(document.Header.Extensions);
        Assert.Equal(extensionTag, extension.Structure.Tag);
        Assert.Equal(2, extension.SourceOrder);
        var diagnostic = Assert.Single(document.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.CardinalityExceeded, diagnostic.Code);
        Assert.Equal("HEAD." + extensionTag, diagnostic.TagPath);
    }

    [Fact]
    public void RepeatedSingleHeaderTagsKeepTheFirst()
    {
        var document = Read(
            "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 DEST a\n1 DEST b\n1 LANG en\n1 LANG de\n1 SOUR A\n1 SOUR B\n0 TRLR\n").Document;

        Assert.Equal("a", document.Header.Destination);
        Assert.Equal("en", document.Header.Language);
        Assert.Equal("A", document.Header.SourceSystem!.Id);
        Assert.Equal(["DEST", "LANG", "SOUR"], document.Header.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(3, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.CardinalityExceeded));
    }

    [Fact]
    public void ScalarHeaderValueWithASubstructureIsKeptWhole()
    {
        var document = Read("0 HEAD\n1 GEDC\n2 VERS 7.0\n1 DEST a\n2 _X y\n1 DATE 1 JAN 2000\n2 PHRASE nope\n0 TRLR\n").Document;

        Assert.Null(document.Header.Destination);
        Assert.Null(document.Header.TransmissionDate);
        Assert.Equal(["DEST", "DATE"], document.Header.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(2, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.UnexpectedSubstructure));
    }

    [Fact]
    public void TagsFromTheOtherVersionAreExtensions()
    {
        var in70 = Read(
            "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 CHAR UTF-8\n1 FILE out.ged\n1 SUBN @N1@\n0 TRLR\n").Document;
        Assert.Equal("7.0", in70.Header.Format!.Version);
        Assert.Null(in70.Header.CharacterSet);
        Assert.Null(in70.Header.FileName);
        Assert.Null(in70.Header.SubmissionXref);
        Assert.Equal(["CHAR", "FILE", "SUBN"], in70.Header.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(["HEAD.CHAR", "HEAD.FILE", "HEAD.SUBN"], in70.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.UnmodelledStandardTag).Select(d => d.TagPath));

        var in551 = Read(
            "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 SCHMA\n2 TAG _X https://example.com/x\n1 SNOTE @VOID@\n0 TRLR\n").Document;
        Assert.Empty(in551.Header.Schema);
        Assert.Null(in551.Header.Note);
        Assert.Equal(["SCHMA", "SNOTE"], in551.Header.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(["HEAD.SCHMA", "HEAD.SNOTE"], in551.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.UnmodelledStandardTag).Select(d => d.TagPath));
    }

    [Fact]
    public void FormVersionFrom555ExportersIsAnExtensionOfTheForm()
    {
        // 5.5.5 exporters write 3 VERS under FORM; the 5.5.1 table has none (Ruling 2), so it is the FORM's extension.
        var document = Read(
            "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n3 VERS 5.5.1\n0 TRLR\n").Document;

        Assert.Equal("5.5.1", document.Header.Format!.Version);
        var form = document.Header.Format.Form!;
        Assert.Equal("LINEAGE-LINKED", form.Name);
        var extension = Assert.Single(form.Extensions);
        Assert.Equal("VERS", extension.Structure.Tag);
        Assert.Equal(0, extension.SourceOrder);
        Assert.Empty(document.Header.Format.Extensions);
        Assert.Empty(document.Header.Extensions);
        var diagnostic = Assert.Single(document.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.UnmodelledStandardTag, diagnostic.Code);
        Assert.Equal("HEAD.GEDC.FORM.VERS", diagnostic.TagPath);
        Assert.Equal(GedcomSpecVersion.Gedcom551, document.SourceVersion);
    }

    [Fact]
    public void StrayGedcSubstructuresAreExtensionsOfTheFormat()
    {
        var document = Read("0 HEAD\n1 GEDC\n2 VERS 7.0\n2 FORM LINEAGE-LINKED\n2 _X y\n0 TRLR\n").Document;

        Assert.Equal("7.0", document.Header.Format!.Version);
        Assert.Null(document.Header.Format.Form);
        Assert.Equal(["FORM", "_X"], document.Header.Format.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal([1, 2], document.Header.Format.Extensions.Select(e => e.SourceOrder ?? -1));
        var diagnostic = Assert.Single(document.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.UnmodelledStandardTag, diagnostic.Code);
        Assert.Equal("HEAD.GEDC.FORM", diagnostic.TagPath);
    }

    [Fact]
    public void HeaderThatIsNotTheFirstRecordIsMappedWithTheDefaultVersion()
    {
        // The reader takes the first tagged record as the header slot: here the INDI, so the version is not detected
        // (5.5.1 default, MissingHeader) and the later HEAD is mapped as a 5.5.1 header, so its SCHMA is not read.
        var result = Read("0 @I1@ INDI\n0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SCHMA\n2 TAG _X https://example.com/x\n0 TRLR\n");
        var document = result.Document;

        Assert.Equal(GedcomSpecVersion.Gedcom551, document.SourceVersion);
        Assert.Equal(1, document.Header.SourceOrder);
        Assert.Equal("7.0", document.Header.Format!.Version);
        Assert.Empty(document.Header.Schema);
        Assert.Equal("SCHMA", Assert.Single(document.Header.Extensions).Structure.Tag);
        Assert.Contains(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.MissingHeader);
        Assert.Contains(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.UnmodelledStandardTag && d.TagPath == "HEAD.SCHMA");
    }

    [Fact]
    public void MappingDoesNotChangeTheSourceVersion()
    {
        Assert.Equal(GedcomSpecVersion.Gedcom70, Read("0 HEAD\n1 GEDC\n2 VERS 7.0.14\n0 TRLR\n").Document.SourceVersion);
        Assert.Equal("7.0.14", Read("0 HEAD\n1 GEDC\n2 VERS 7.0.14\n0 TRLR\n").Document.Header.Format!.Version);
    }

    [Fact]
    public void ContainerHeaderTagsWithAPayloadAreKeptWhole()
    {
        var document = Read(
            "0 HEAD\n1 GEDC stray\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 PLAC stray\n2 FORM City\n0 TRLR\n").Document;

        Assert.Null(document.Header.Format);
        Assert.Null(document.Header.PlaceForm);
        Assert.Equal(["GEDC", "PLAC"], document.Header.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(2, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.InvalidPayload));
    }

    [Fact]
    public void HeaderSourceKeepsUnknownChildrenOnTheSource()
    {
        var document = Read(
            "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SOUR APP\n2 _BUILD 42\n2 VERS 2\n2 CORP Co\n3 _SIZE big\n3 ADDR a\n2 DATA D\n3 _X y\n3 DATE 1 JAN 2000\n0 TRLR\n").Document;

        var source = document.Header.SourceSystem!;
        Assert.Equal("_BUILD", Assert.Single(source.Extensions).Structure.Tag);
        Assert.Equal(0, source.Extensions[0].SourceOrder);
        Assert.Equal("_SIZE", Assert.Single(source.Corporation!.Extensions).Structure.Tag);
        Assert.Equal("_X", Assert.Single(source.Data!.Extensions).Structure.Tag);
        Assert.Equal("2", source.Version);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void MapsSubmission551()
    {
        var document = Read(
            "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n"
            + "0 @U1@ SUBM\n1 NAME A\n"
            + "0 @N1@ SUBN\n"
            + "1 SUBM @U1@\n"
            + "1 FAMF Smith family file\n"
            + "1 TEMP SLAKE\n"
            + "1 ANCE 3\n"
            + "1 DESC 4\n"
            + "1 ORDI yes\n"
            + "1 RIN 77\n"
            + "1 _EXT x\n"
            + "1 NOTE a submission note\n"
            + "1 CHAN\n"
            + "2 DATE 1 JAN 2020\n"
            + "0 TRLR\n").Document;

        var submission = Assert.IsType<SubmissionRecord>(document.Submission);
        Assert.Equal("@N1@", submission.Xref);
        Assert.Equal(2, submission.SourceOrder);
        Assert.Equal("@U1@", submission.SubmitterXref);
        Assert.Equal("Smith family file", submission.FamilyFileName);
        Assert.Equal("SLAKE", submission.TempleCode);
        Assert.Equal(3, submission.AncestorGenerations);
        Assert.Equal(4, submission.DescendantGenerations);
        Assert.Equal("yes", submission.OrdinanceProcessFlag);
        var identifier = Assert.Single(submission.Identifiers);
        Assert.Equal((IdentifierKind.Rin, "77"), (identifier.Kind, identifier.Value));
        Assert.Equal("a submission note", Assert.Single(submission.Notes).Text);
        Assert.Equal("1 JAN 2020", submission.Change!.Date!.Raw);
        Assert.Equal("_EXT", Assert.Single(submission.Extensions).Structure.Tag);
        Assert.Empty(document.ExtensionRecords);
        Assert.Empty(document.Diagnostics);
    }

    [Theory]
    [InlineData("1 ANCE many\n", "ANCE")]
    [InlineData("1 DESC -2\n", "DESC")]
    [InlineData("1 ANCE\n", "ANCE")]
    public void UnparseableGenerationCountIsKeptWhole(string line, string tag)
    {
        var document = Read(
            "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n0 @N1@ SUBN\n" + line + "0 TRLR\n").Document;

        var submission = Assert.IsType<SubmissionRecord>(document.Submission);
        Assert.Null(submission.AncestorGenerations);
        Assert.Null(submission.DescendantGenerations);
        Assert.Equal(tag, Assert.Single(submission.Extensions).Structure.Tag);
        var diagnostic = Assert.Single(document.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.InvalidPayload, diagnostic.Code);
        Assert.Equal("SUBN." + tag, diagnostic.TagPath);
    }

    [Fact]
    public void SecondSubmissionIsExtensionRecord()
    {
        var document = Read(
            "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n0 @N1@ SUBN\n1 TEMP A\n0 @N2@ SUBN\n1 TEMP B\n0 TRLR\n").Document;

        Assert.Equal("A", document.Submission!.TempleCode);
        Assert.Equal("@N2@", Assert.Single(document.ExtensionRecords).Structure.Xref);
        Assert.Equal(GedcomDiagnosticCode.CardinalityExceeded, Assert.Single(document.Diagnostics).Code);
    }

    [Fact]
    public void SubmissionInA70FileIsAnExtensionRecord()
    {
        var document = Read("0 HEAD\n1 GEDC\n2 VERS 7.0\n0 @N1@ SUBN\n1 TEMP A\n0 TRLR\n").Document;

        Assert.Null(document.Submission);
        Assert.Equal("SUBN", Assert.Single(document.ExtensionRecords).Structure.Tag);
        var diagnostic = Assert.Single(document.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.UnmodelledStandardTag, diagnostic.Code);
    }

    [Fact]
    public void SubmissionPointerResolvesAndIsTyped()
    {
        // HEAD.SUBN resolves to a SUBN record (checked in HeaderSubmitterPointerResolvesToTheSubmitterRecord); SUBN.SUBM
        // names a submitter, and a pointer to a repository or to nothing is reported.
        var document = Read(
            "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n0 @N1@ SUBN\n1 SUBM @R1@\n0 @R1@ REPO\n1 NAME R\n0 TRLR\n").Document;

        Assert.Equal("@R1@", document.Submission!.SubmitterXref);
        var diagnostic = Assert.Single(document.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.PointerTargetMismatch, diagnostic.Code);
        Assert.Equal("SUBN.SUBM", diagnostic.TagPath);
        Assert.Equal(
            [("@U1@", RecordKind.Submitter)],
            QueuedPointers("0 @N1@ SUBN\n1 SUBM @U1@\n", GedcomSpecVersion.Gedcom551));
    }
}
