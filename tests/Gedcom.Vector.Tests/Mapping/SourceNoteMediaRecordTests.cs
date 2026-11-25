using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Xunit;

namespace Gedcom.Vector.Tests.Mapping;

public class SourceNoteMediaRecordTests
{
    private static SourceRecord ReadSource(string body, GedcomSpecVersion version, out GedcomDocument document)
    {
        document = MappingTestReader.Read(body, version).Document;
        return Assert.Single(document.Sources);
    }

    [Fact]
    public void MapsSourceRecordWithDataAndRepository70()
    {
        const string body =
            "0 @S1@ SOUR\n"
            + "1 DATA\n"
            + "2 EVEN BIRT, DEAT\n"
            + "3 DATE FROM 1900 TO 1910\n"
            + "4 PHRASE the early years\n"
            + "3 PLAC Leeds, Yorkshire\n"
            + "4 FORM City, County\n"
            + "2 EVEN MARR\n"
            + "2 AGNC The Archive\n"
            + "2 NOTE data note\n"
            + "2 SNOTE @N1@\n"
            + "1 AUTH A. Writer\n"
            + "1 TITL The Book\n"
            + "1 ABBR Book\n"
            + "1 PUBL London 1900\n"
            + "1 TEXT extract\n"
            + "2 MIME text/plain\n"
            + "2 LANG en\n"
            + "1 REPO @R1@\n"
            + "2 CALN QA 123\n"
            + "3 MEDI BOOK\n"
            + "4 PHRASE hardback\n"
            + "2 CALN second\n"
            + "2 NOTE repository note\n"
            + "2 SNOTE @N1@\n"
            + "1 REPO @R1@\n"
            + "1 OBJE @M1@\n"
            + "1 NOTE source note\n"
            + "1 REFN 17\n"
            + "1 UID 6a1fdb6e-0000-4000-8000-000000000001\n"
            + "0 @R1@ REPO\n1 NAME Archive\n"
            + "0 @N1@ SNOTE shared\n"
            + "0 @M1@ OBJE\n1 FILE a.jpg\n2 FORM image/jpeg\n";
        var source = ReadSource(body, GedcomSpecVersion.Gedcom70, out var document);

        Assert.Equal("@S1@", source.Xref);
        Assert.Equal(1, source.SourceOrder);
        Assert.Equal("A. Writer", source.Author);
        Assert.Equal("The Book", source.Title);
        Assert.Equal("Book", source.Abbreviation);
        Assert.Equal("London 1900", source.Publication);
        Assert.Equal("extract", source.Text?.Text);
        Assert.Equal("text/plain", source.Text?.MimeType);
        Assert.Equal("en", source.Text?.Language);

        var data = Assert.IsType<SourceData>(source.Data);
        Assert.Equal("The Archive", data.Agency);
        Assert.Equal(0, data.SourceOrder);
        Assert.Equal(["data note", null], data.Notes.Select(n => n.Text));
        Assert.Equal("@N1@", data.Notes[1].SharedNoteXref);
        Assert.Equal(2, data.Events.Count);
        var first = data.Events[0];
        Assert.Equal(["BIRT", "DEAT"], first.Types.Select(t => t.Raw));
        Assert.Equal([EventAttributeType.Birth, EventAttributeType.Death], first.Types.Select(t => t.Known!.Value));
        Assert.Equal("FROM 1900 TO 1910", first.Date?.Raw);
        Assert.Equal("the early years", first.Date?.Phrase);
        Assert.Equal("Leeds, Yorkshire", first.Place?.Name);
        Assert.Equal("City, County", first.Place?.Form);
        Assert.Equal(["MARR"], data.Events[1].Types.Select(t => t.Raw));
        Assert.Null(data.Events[1].Date);

        Assert.Equal(2, source.RepositoryCitations.Count);
        var repository = source.RepositoryCitations[0];
        Assert.Equal("@R1@", repository.RepositoryXref);
        Assert.Equal(["QA 123", "second"], repository.CallNumbers.Select(c => c.Value));
        Assert.Equal([0, 1], repository.CallNumbers.Select(c => c.SourceOrder));
        Assert.Equal(Medium.Book, repository.CallNumbers[0].Medium?.Known);
        Assert.Equal("BOOK", repository.CallNumbers[0].Medium?.Raw);
        Assert.Equal("hardback", repository.CallNumbers[0].MediumPhrase);
        Assert.Null(repository.CallNumbers[1].Medium);
        Assert.Equal(["repository note", null], repository.Notes.Select(n => n.Text));
        Assert.Equal("@R1@", source.RepositoryCitations[1].RepositoryXref);
        Assert.Empty(source.RepositoryCitations[1].CallNumbers);

        Assert.Equal(["@M1@"], source.Media.Select(m => m.MultimediaXref));
        Assert.Equal(["source note"], source.Notes.Select(n => n.Text));
        Assert.Equal([IdentifierKind.Refn, IdentifierKind.Uid], source.Identifiers.Select(i => i.Kind));
        Assert.Empty(source.Extensions);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void MapsSourceRecordWithDataAndRepository551()
    {
        const string body =
            "0 @S1@ SOUR\n"
            + "1 DATA\n"
            + "2 EVEN BIRT, DEAT\n"
            + "3 DATE FROM 1900 TO 1910\n"
            + "3 PLAC Leeds\n"
            + "4 FORM City\n"
            + "2 AGNC The Archive\n"
            + "2 NOTE data note\n"
            + "3 CONT second line\n"
            + "1 AUTH A. Writer\n"
            + "1 TITL The Book\n"
            + "2 CONT part two\n"
            + "1 ABBR Book\n"
            + "1 PUBL London\n"
            + "2 CONC  1900\n"
            + "1 TEXT extract\n"
            + "2 CONC ed\n"
            + "2 CONT more\n"
            + "1 REPO @R1@\n"
            + "2 CALN QA 123\n"
            + "3 MEDI book\n"
            + "2 CALN second\n"
            + "2 NOTE repository note\n"
            + "1 REPO\n"
            + "2 CALN loose\n"
            + "1 OBJE @M1@\n"
            + "1 NOTE @N1@\n"
            + "1 REFN 17\n"
            + "1 RIN 5\n"
            + "1 CHAN\n"
            + "2 DATE 1 JAN 2000\n"
            + "0 @R1@ REPO\n1 NAME Archive\n"
            + "0 @N1@ NOTE shared\n"
            + "0 @M1@ OBJE\n1 FILE a.jpg\n2 FORM jpeg\n3 TYPE photo\n";
        var source = ReadSource(body, GedcomSpecVersion.Gedcom551, out var document);

        Assert.Equal("A. Writer", source.Author);
        Assert.Equal("The Book\npart two", source.Title);
        Assert.Equal("Book", source.Abbreviation);
        Assert.Equal("London 1900", source.Publication);
        Assert.Equal("extracted\nmore", source.Text?.Text);
        Assert.Null(source.Text?.MimeType);

        var data = Assert.IsType<SourceData>(source.Data);
        Assert.Equal("The Archive", data.Agency);
        Assert.Equal("data note\nsecond line", Assert.Single(data.Notes).Text);
        var recorded = Assert.Single(data.Events);
        Assert.Equal(["BIRT", "DEAT"], recorded.Types.Select(t => t.Raw));
        Assert.Equal("FROM 1900 TO 1910", recorded.Date?.Raw);
        Assert.Null(recorded.Date?.Phrase);
        Assert.Equal("Leeds", recorded.Place?.Name);
        Assert.Equal("City", recorded.Place?.Form);

        Assert.Equal(2, source.RepositoryCitations.Count);
        var repository = source.RepositoryCitations[0];
        Assert.Equal("@R1@", repository.RepositoryXref);
        Assert.Equal(["QA 123", "second"], repository.CallNumbers.Select(c => c.Value));
        Assert.Equal(Medium.Book, repository.CallNumbers[0].Medium?.Known);
        Assert.Equal("repository note", Assert.Single(repository.Notes).Text);
        Assert.Null(source.RepositoryCitations[1].RepositoryXref);
        Assert.Equal(["loose"], source.RepositoryCitations[1].CallNumbers.Select(c => c.Value));

        Assert.Equal(["@M1@"], source.Media.Select(m => m.MultimediaXref));
        Assert.Equal("@N1@", Assert.Single(source.Notes).SharedNoteXref);
        Assert.Equal([IdentifierKind.Refn, IdentifierKind.Rin], source.Identifiers.Select(i => i.Kind));
        Assert.Equal("1 JAN 2000", source.Change?.Date?.Raw);
        Assert.Empty(source.Extensions);
        Assert.Empty(document.Diagnostics);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void SourceRecordCardinalityAndExtensions(GedcomSpecVersion version)
    {
        const string body =
            "0 @S1@ SOUR\n"
            + "1 TITL one\n"
            + "1 TITL two\n"
            + "1 AUTH a\n"
            + "1 _X ext\n"
            + "1 DATA\n"
            + "2 _D d\n"
            + "1 DATA\n"
            + "1 TEXT t\n"
            + "1 TEXT u\n"
            + "1 REPO @R1@\n"
            + "2 _R r\n"
            + "0 @R1@ REPO\n";
        var source = ReadSource(body, version, out var document);

        Assert.Equal("one", source.Title);
        Assert.Equal("t", source.Text?.Text);
        Assert.Equal(["TITL", "_X", "DATA", "TEXT"], source.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(3, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.CardinalityExceeded));
        Assert.Equal("_D", Assert.Single(source.Data!.Extensions).Structure.Tag);
        Assert.Equal("_R", Assert.Single(source.RepositoryCitations[0].Extensions).Structure.Tag);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void DataEventTypesSplitAtCommas(GedcomSpecVersion version)
    {
        const string body =
            "0 @S1@ SOUR\n"
            + "1 DATA\n"
            + "2 EVEN  BIRT ,DEAT,  _MINE ,MARR, ,\n"
            + "2 EVEN\n"
            + "0 @S2@ SOUR\n"
            + "1 DATA\n"
            + "2 EVEN BIRT, FOO, _OTHER\n";
        var document = MappingTestReader.Read(body, version).Document;

        var types = document.Sources[0].Data!.Events[0].Types;
        Assert.Equal(["BIRT", "DEAT", "_MINE", "MARR"], types.Select(t => t.Raw));
        Assert.Equal([EventAttributeType.Birth, EventAttributeType.Death, null, EventAttributeType.Marriage], types.Select(t => t.Known));
        Assert.Empty(document.Sources[0].Data!.Events[1].Types);

        var unknown = Assert.Single(document.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.UnknownEnumValue, unknown.Code);
        Assert.Equal("SOUR.DATA.EVEN", unknown.TagPath);
        Assert.Equal("@S2@", unknown.RecordXref);
        Assert.Equal(["BIRT", "FOO", "_OTHER"], document.Sources[1].Data!.Events[0].Types.Select(t => t.Raw));
        Assert.DoesNotContain(document.Diagnostics, d => d.ToString().Contains("FOO", StringComparison.Ordinal));
    }

    [Fact]
    public void DataEventDateAndPlaceFollowEachVersionsTable()
    {
        // 7.0: the period has a PHRASE, and no TIME. 5.5.1: neither.
        var in70 = MappingTestReader.Read(
            "0 @S1@ SOUR\n1 DATA\n2 EVEN BIRT\n3 DATE FROM 1900\n4 PHRASE p\n3 DATE TO 1910\n3 PLAC x\n3 PLAC y\n"
            + "2 EVEN DEAT\n3 DATE TO 1900\n4 TIME 12:00\n",
            GedcomSpecVersion.Gedcom70).Document;
        var events70 = in70.Sources[0].Data!.Events;

        Assert.Equal("FROM 1900", events70[0].Date?.Raw);
        Assert.Equal("p", events70[0].Date?.Phrase);
        Assert.Equal("x", events70[0].Place?.Name);
        Assert.Equal(["DATE", "PLAC"], events70[0].Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(2, in70.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.CardinalityExceeded));
        Assert.Null(events70[1].Date);
        Assert.Equal("DATE", Assert.Single(events70[1].Extensions).Structure.Tag);
        Assert.Equal(GedcomDiagnosticCode.UnexpectedSubstructure, Assert.Single(in70.Diagnostics, d => d.Code == GedcomDiagnosticCode.UnexpectedSubstructure).Code);

        var in551 = MappingTestReader.Read(
            "0 @S1@ SOUR\n1 DATA\n2 EVEN BIRT\n3 DATE FROM 1900\n4 PHRASE nope\n",
            GedcomSpecVersion.Gedcom551).Document;
        var recorded551 = in551.Sources[0].Data!.Events[0];

        Assert.Null(recorded551.Date);
        Assert.Equal("DATE", Assert.Single(recorded551.Extensions).Structure.Tag);
        Assert.Contains(in551.Diagnostics, d => d.Code == GedcomDiagnosticCode.UnexpectedSubstructure);
    }

    [Fact]
    public void CallNumberMediumGoesThroughTheMediumParts()
    {
        var document = MappingTestReader.Read(
            "0 @S1@ SOUR\n"
            + "1 REPO @R1@\n"
            + "2 CALN a\n3 MEDI TOMBSTONE\n"
            + "2 CALN b\n3 MEDI nonsense\n"
            + "2 CALN c\n3 MEDI _MINE\n"
            + "2 CALN d\n3 MEDI BOOK\n3 MEDI CARD\n"
            + "2 CALN e\n3 _X x\n"
            + "2 CALN f\n3 MEDI BOOK\n4 _Y y\n"
            + "0 @R1@ REPO\n",
            GedcomSpecVersion.Gedcom70).Document;
        var citation = Assert.Single(Assert.Single(document.Sources).RepositoryCitations);

        // Every call number stays typed; what the model cannot hold under it stays on the call number.
        Assert.Equal(["a", "b", "c", "d", "e", "f"], citation.CallNumbers.Select(c => c.Value));
        Assert.Equal([0, 1, 2, 3, 4, 5], citation.CallNumbers.Select(c => c.SourceOrder));
        Assert.Equal([Medium.Tombstone, null, null, Medium.Book, null, null], citation.CallNumbers.Select(c => c.Medium?.Known));
        Assert.Equal(["TOMBSTONE", "nonsense", "_MINE", "BOOK", null, null], citation.CallNumbers.Select(c => c.Medium?.Raw));
        Assert.Empty(citation.Extensions);
        Assert.Equal(["MEDI"], citation.CallNumbers[3].Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(["CARD"], citation.CallNumbers[3].Extensions.Select(e => e.Structure.Value));
        Assert.Equal(["_X"], citation.CallNumbers[4].Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(["MEDI"], citation.CallNumbers[5].Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(1, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.CardinalityExceeded));
        Assert.Equal(1, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.UnexpectedSubstructure));

        var phrased = MappingTestReader.Read(
            "0 @S1@ SOUR\n1 REPO @R1@\n2 CALN p\n3 MEDI BOOK\n4 PHRASE hard\n0 @R1@ REPO\n",
            GedcomSpecVersion.Gedcom70).Document.Sources[0].RepositoryCitations[0].CallNumbers[0];
        Assert.Equal("hard", phrased.MediumPhrase);
        Assert.Equal(Medium.Book, phrased.Medium?.Known);

        var unknown = Assert.Single(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.UnknownEnumValue);
        Assert.Equal("SOUR.REPO.CALN.MEDI", unknown.TagPath);
    }

    [Fact]
    public void FiveFiveOneCallNumberMedium()
    {
        var document = MappingTestReader.Read(
            "0 @S1@ SOUR\n1 REPO @R1@\n2 CALN a\n3 MEDI Film\n4 PHRASE no\n0 @R1@ REPO\n",
            GedcomSpecVersion.Gedcom551).Document;
        var citation = Assert.Single(Assert.Single(document.Sources).RepositoryCitations);

        // A 7.0-only PHRASE is not a 5.5.1 child of MEDI: the MEDI is kept whole on the call number, whose value stays typed.
        var callNumber = Assert.Single(citation.CallNumbers);
        Assert.Equal("a", callNumber.Value);
        Assert.Null(callNumber.Medium);
        Assert.Equal("MEDI", Assert.Single(callNumber.Extensions).Structure.Tag);
        Assert.Empty(citation.Extensions);

        var plain = MappingTestReader.Read(
            "0 @S1@ SOUR\n1 REPO @R1@\n2 CALN a\n3 MEDI Film\n0 @R1@ REPO\n",
            GedcomSpecVersion.Gedcom551).Document;
        Assert.Equal(Medium.Film, plain.Sources[0].RepositoryCitations[0].CallNumbers[0].Medium?.Known);
        Assert.Empty(plain.Diagnostics);
    }

    [Fact]
    public void RepositoryCitationPayloadFollowsEachVersion()
    {
        // 7.0 REPO is a required pointer; 5.5.1 REPO is a pointer or empty, and text is an extension with 3005.
        var in551 = MappingTestReader.Read("0 @S1@ SOUR\n1 REPO Some archive\n2 CALN x\n1 REPO\n", GedcomSpecVersion.Gedcom551).Document;
        var source = Assert.Single(in551.Sources);

        Assert.Single(source.RepositoryCitations);
        Assert.Null(source.RepositoryCitations[0].RepositoryXref);
        Assert.Equal("REPO", Assert.Single(source.Extensions).Structure.Tag);
        var invalid = Assert.Single(in551.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.InvalidPayload, invalid.Code);
        Assert.Equal("SOUR.REPO", invalid.TagPath);
        Assert.DoesNotContain(in551.Diagnostics, d => d.ToString().Contains("archive", StringComparison.Ordinal));

        var in70 = MappingTestReader.Read("0 @S1@ SOUR\n1 REPO Some archive\n1 REPO\n1 REPO @VOID@\n", GedcomSpecVersion.Gedcom70).Document;
        var source70 = Assert.Single(in70.Sources);

        Assert.Equal(["@VOID@"], source70.RepositoryCitations.Select(r => r.RepositoryXref));
        Assert.Equal(["REPO", "REPO"], source70.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(2, in70.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.InvalidPayload));
    }

    [Fact]
    public void MapsSharedNoteRecord70()
    {
        const string body =
            "0 @N1@ SNOTE First line\n"
            + "1 CONT second line\n"
            + "1 MIME text/html\n"
            + "1 LANG en\n"
            + "1 TRAN Premiere ligne\n"
            + "2 LANG fr\n"
            + "2 MIME text/plain\n"
            + "1 TRAN other\n"
            + "1 SOUR @S1@\n"
            + "2 PAGE 5\n"
            + "1 REFN 9\n"
            + "1 UID 6a1fdb6e-0000-4000-8000-000000000002\n"
            + "1 EXID ex\n"
            + "2 TYPE http://example.com\n"
            + "1 CHAN\n"
            + "2 DATE 1 JAN 2000\n"
            + "1 CREA\n"
            + "2 DATE 2 JAN 2000\n"
            + "1 _X ext\n"
            + "0 @S1@ SOUR\n";
        var document = MappingTestReader.Read(body, GedcomSpecVersion.Gedcom70).Document;
        var note = Assert.Single(document.SharedNotes);

        Assert.Equal("@N1@", note.Xref);
        Assert.Equal(1, note.SourceOrder);
        Assert.Equal("First line\nsecond line", note.Text);
        Assert.Equal("text/html", note.MimeType);
        Assert.Equal("en", note.Language);
        Assert.Equal(["Premiere ligne", "other"], note.Translations.Select(t => t.Text));
        Assert.Equal("fr", note.Translations[0].Language);
        Assert.Equal("text/plain", note.Translations[0].MimeType);
        Assert.Equal("@S1@", Assert.Single(note.Citations).SourceXref);
        Assert.Equal("5", note.Citations[0].Page);
        Assert.Equal([IdentifierKind.Refn, IdentifierKind.Uid, IdentifierKind.Exid], note.Identifiers.Select(i => i.Kind));
        Assert.Equal("1 JAN 2000", note.Change?.Date?.Raw);
        Assert.Equal("2 JAN 2000", note.Creation?.Date?.Raw);
        Assert.Equal("_X", Assert.Single(note.Extensions).Structure.Tag);
        Assert.Empty(note.Notes);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void MapsSharedNoteRecord551()
    {
        const string body =
            "0 @N1@ NOTE First line\n"
            + "1 CONC  continued\n"
            + "1 CONT second line\n"
            + "1 SOUR @S1@\n"
            + "2 PAGE 5\n"
            + "1 SOUR inline description\n"
            + "2 TEXT quoted\n"
            + "1 REFN 9\n"
            + "1 RIN 4\n"
            + "1 CHAN\n"
            + "2 DATE 1 JAN 2000\n"
            + "1 _X ext\n"
            + "0 @S1@ SOUR\n";
        var document = MappingTestReader.Read(body, GedcomSpecVersion.Gedcom551).Document;
        var note = Assert.Single(document.SharedNotes);

        Assert.Equal("@N1@", note.Xref);
        Assert.Equal("First line continued\nsecond line", note.Text);
        Assert.Null(note.MimeType);
        Assert.Equal(2, note.Citations.Count);
        Assert.Equal("@S1@", note.Citations[0].SourceXref);
        Assert.Equal("inline description", note.Citations[1].InlineDescription);
        Assert.Equal([IdentifierKind.Refn, IdentifierKind.Rin], note.Identifiers.Select(i => i.Kind));
        Assert.Equal("1 JAN 2000", note.Change?.Date?.Raw);
        Assert.Equal("_X", Assert.Single(note.Extensions).Structure.Tag);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void SharedNoteChildrenFollowEachVersionsTable()
    {
        // 5.5.1 has no MIME, LANG, TRAN, UID, EXID or CREA on its NOTE record; 7.0 has no RIN.
        var in551 = MappingTestReader.Read(
            "0 @N1@ NOTE text\n1 MIME text/plain\n1 LANG en\n1 TRAN x\n1 UID u\n1 CREA\n2 DATE 1 JAN 2000\n1 NOTE n\n",
            GedcomSpecVersion.Gedcom551).Document;

        Assert.Equal(6, Assert.Single(in551.SharedNotes).Extensions.Count);
        Assert.Equal(6, in551.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.UnmodelledStandardTag));

        var in70 = MappingTestReader.Read("0 @N1@ SNOTE text\n1 RIN 3\n1 NOTE n\n", GedcomSpecVersion.Gedcom70).Document;

        Assert.Equal(["RIN", "NOTE"], Assert.Single(in70.SharedNotes).Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(2, in70.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.UnmodelledStandardTag));
    }

    [Fact]
    public void Note0In70IsExtensionRecord()
    {
        var document = MappingTestReader.Read("0 @N1@ NOTE text\n1 CONT more\n", GedcomSpecVersion.Gedcom70).Document;

        Assert.Empty(document.SharedNotes);
        var record = Assert.Single(document.ExtensionRecords);
        Assert.Equal("NOTE", record.Structure.Tag);
        var diagnostic = Assert.Single(document.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.UnmodelledStandardTag, diagnostic.Code);
        Assert.Equal("NOTE", diagnostic.TagPath);
    }

    [Fact]
    public void Snote0In551IsExtensionRecord()
    {
        var document = MappingTestReader.Read("0 @N1@ SNOTE text\n", GedcomSpecVersion.Gedcom551).Document;

        Assert.Empty(document.SharedNotes);
        Assert.Equal("SNOTE", Assert.Single(document.ExtensionRecords).Structure.Tag);
        Assert.Equal(GedcomDiagnosticCode.UnmodelledStandardTag, Assert.Single(document.Diagnostics).Code);
    }

    [Fact]
    public void MapsMultimediaRecordFiles70()
    {
        const string body =
            "0 @M1@ OBJE\n"
            + "1 RESN CONFIDENTIAL, PRIVACY\n"
            + "1 FILE photo.jpg\n"
            + "2 FORM image/jpeg\n"
            + "3 MEDI PHOTO\n"
            + "4 PHRASE a photograph\n"
            + "2 TITL Wedding\n"
            + "2 TRAN photo.png\n"
            + "3 FORM image/png\n"
            + "1 FILE doc.pdf\n"
            + "2 FORM application/pdf\n"
            + "1 SOUR @S1@\n"
            + "2 PAGE 3\n"
            + "1 NOTE a note\n"
            + "1 SNOTE @N1@\n"
            + "1 REFN 12\n"
            + "1 UID 6a1fdb6e-0000-4000-8000-000000000003\n"
            + "1 EXID e1\n"
            + "1 CHAN\n"
            + "2 DATE 1 JAN 2000\n"
            + "1 CREA\n"
            + "2 DATE 2 JAN 2000\n"
            + "0 @S1@ SOUR\n"
            + "0 @N1@ SNOTE x\n";
        var document = MappingTestReader.Read(body, GedcomSpecVersion.Gedcom70).Document;
        var media = Assert.Single(document.Multimedia);

        Assert.Equal("@M1@", media.Xref);
        Assert.Equal(1, media.SourceOrder);
        Assert.Equal(Restriction.Confidential | Restriction.Privacy, media.Restriction?.Known);
        Assert.Equal(["photo.jpg", "doc.pdf"], media.Files.Select(f => f.Path));
        var file = media.Files[0];
        Assert.Equal("image/jpeg", file.Format);
        Assert.Equal(Medium.Photo, file.Medium?.Known);
        Assert.Equal("a photograph", file.MediumPhrase);
        Assert.Equal("Wedding", file.Title);
        Assert.Equal("photo.png", Assert.Single(file.Translations).Path);
        Assert.Equal("image/png", file.Translations[0].Format);
        Assert.Equal("application/pdf", media.Files[1].Format);
        Assert.Equal("@S1@", Assert.Single(media.Citations).SourceXref);
        Assert.Equal(["a note", null], media.Notes.Select(n => n.Text));
        Assert.Equal("@N1@", media.Notes[1].SharedNoteXref);
        Assert.Equal(3, media.Identifiers.Count);
        Assert.Equal("1 JAN 2000", media.Change?.Date?.Raw);
        Assert.Equal("2 JAN 2000", media.Creation?.Date?.Raw);
        Assert.Empty(media.Extensions);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void MapsMultimediaRecordFiles551()
    {
        const string body =
            "0 @M1@ OBJE\n"
            + "1 FILE photo.jpg\n"
            + "2 FORM jpeg\n"
            + "3 TYPE photo\n"
            + "2 TITL Wedding\n"
            + "1 FILE second.jpg\n"
            + "2 FORM jpeg\n"
            + "1 SOUR @S1@\n"
            + "2 PAGE 3\n"
            + "1 NOTE @N1@\n"
            + "1 NOTE inline\n"
            + "1 REFN 12\n"
            + "1 RIN 8\n"
            + "1 CHAN\n"
            + "2 DATE 1 JAN 2000\n"
            + "1 RESN privacy\n"
            + "0 @S1@ SOUR\n"
            + "0 @N1@ NOTE x\n";
        var document = MappingTestReader.Read(body, GedcomSpecVersion.Gedcom551).Document;
        var media = Assert.Single(document.Multimedia);

        Assert.Equal(["photo.jpg", "second.jpg"], media.Files.Select(f => f.Path));
        Assert.Equal("jpeg", media.Files[0].Format);
        Assert.Equal(Medium.Photo, media.Files[0].Medium?.Known);
        Assert.Equal("Wedding", media.Files[0].Title);
        Assert.Equal("@S1@", Assert.Single(media.Citations).SourceXref);
        Assert.Equal(["@N1@", null], media.Notes.Select(n => n.SharedNoteXref));
        Assert.Equal([IdentifierKind.Refn, IdentifierKind.Rin], media.Identifiers.Select(i => i.Kind));
        Assert.Equal("1 JAN 2000", media.Change?.Date?.Raw);

        // RESN is not on the 5.5.1 multimedia record.
        Assert.Null(media.Restriction);
        Assert.Equal("RESN", Assert.Single(media.Extensions).Structure.Tag);
        Assert.Equal(GedcomDiagnosticCode.UnmodelledStandardTag, Assert.Single(document.Diagnostics).Code);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void MultimediaRecordFileCardinalityAndExtensions(GedcomSpecVersion version)
    {
        var document = MappingTestReader.Read(
            "0 @M1@ OBJE\n1 FILE a\n2 FORM x\n2 FORM y\n2 TITL t\n3 _Q q\n1 _X ext\n",
            version).Document;
        var media = Assert.Single(document.Multimedia);

        Assert.Equal(["x"], media.Files.Select(f => f.Format));
        Assert.Null(media.Files[0].Title);
        Assert.Equal(["FORM", "TITL"], media.Files[0].Extensions.Select(e => e.Structure.Tag));
        Assert.Equal(["_X"], media.Extensions.Select(e => e.Structure.Tag));
    }

    [Fact]
    public void ListsStartEmptyAndRecordsCreateOptionalObjectsOnlyWhenPresent()
    {
        var document = MappingTestReader.Read("0 @S1@ SOUR\n0 @N1@ SNOTE\n0 @M1@ OBJE\n", GedcomSpecVersion.Gedcom70).Document;

        var source = Assert.Single(document.Sources);
        Assert.Null(source.Data);
        Assert.Null(source.Text);
        Assert.Empty(source.RepositoryCitations);
        Assert.Empty(source.Media);
        var note = Assert.Single(document.SharedNotes);
        Assert.Null(note.Text);
        Assert.Empty(note.Translations);
        Assert.Empty(note.Citations);
        Assert.Empty(Assert.Single(document.Multimedia).Files);
        Assert.Empty(document.Diagnostics);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void RecordWithoutXrefWarns(GedcomSpecVersion version)
    {
        var body = version == GedcomSpecVersion.Gedcom70
            ? "0 SOUR\n0 SNOTE x\n0 OBJE\n"
            : "0 SOUR\n0 NOTE x\n0 OBJE\n";
        var document = MappingTestReader.Read(body, version).Document;

        Assert.Equal(3, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.MissingRecordXref));
        Assert.Single(document.Sources);
        Assert.Single(document.SharedNotes);
        Assert.Single(document.Multimedia);
        Assert.Empty(document.ExtensionRecords);
    }

    [Fact]
    public void SourceNotePointersResolve70()
    {
        // The carry from Tasks 7 and 8: pointers to SOUR, SNOTE, OBJE and REPO records name typed records, so no 3007.
        const string body =
            "0 @I1@ INDI\n"
            + "1 SOUR @S1@\n"
            + "2 NOTE text\n"
            + "3 SOUR @S1@\n"
            + "2 SNOTE @N1@\n"
            + "2 OBJE @M1@\n"
            + "1 SNOTE @N1@\n"
            + "1 OBJE @M1@\n"
            + "1 BIRT\n"
            + "2 SOUR @S1@\n"
            + "2 SNOTE @N1@\n"
            + "2 OBJE @M1@\n"
            + "0 @S1@ SOUR\n"
            + "1 REPO @R1@\n"
            + "2 SNOTE @N1@\n"
            + "1 SNOTE @N1@\n"
            + "1 OBJE @M1@\n"
            + "1 DATA\n"
            + "2 SNOTE @N1@\n"
            + "0 @R1@ REPO\n"
            + "1 SNOTE @N1@\n"
            + "0 @N1@ SNOTE shared\n"
            + "1 SOUR @S1@\n"
            + "0 @M1@ OBJE\n"
            + "1 FILE a.jpg\n"
            + "2 FORM image/jpeg\n"
            + "1 SOUR @S1@\n"
            + "1 SNOTE @N1@\n";
        var document = MappingTestReader.Read(body, GedcomSpecVersion.Gedcom70).Document;

        Assert.Empty(document.Diagnostics);
        Assert.Single(document.Sources);
        Assert.Single(document.SharedNotes);
        Assert.Single(document.Multimedia);
    }

    [Fact]
    public void SourceNotePointersResolve551()
    {
        const string body =
            "0 @I1@ INDI\n"
            + "1 SOUR @S1@\n"
            + "2 NOTE @N1@\n"
            + "2 OBJE @M1@\n"
            + "1 NOTE @N1@\n"
            + "1 OBJE @M1@\n"
            + "1 BIRT\n"
            + "2 SOUR @S1@\n"
            + "2 NOTE @N1@\n"
            + "0 @S1@ SOUR\n"
            + "1 REPO @R1@\n"
            + "2 NOTE @N1@\n"
            + "1 NOTE @N1@\n"
            + "1 OBJE @M1@\n"
            + "0 @R1@ REPO\n"
            + "1 NOTE @N1@\n"
            + "0 @N1@ NOTE shared\n"
            + "1 SOUR @S1@\n"
            + "0 @M1@ OBJE\n"
            + "1 FILE a.jpg\n"
            + "2 FORM jpeg\n"
            + "1 SOUR @S1@\n"
            + "1 NOTE @N1@\n";
        var document = MappingTestReader.Read(body, GedcomSpecVersion.Gedcom551).Document;

        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void HeaderLevelSharedNotePointerResolves70()
    {
        // The header's own SNOTE pointer (the carry from Task 9) names a typed shared note record.
        var document = ReadWithHeaderChildren("1 SNOTE @N1@\n", "0 @N1@ SNOTE shared\n");

        Assert.Empty(document.Diagnostics);
        Assert.Equal("@N1@", document.Header.Note?.SharedNoteXref);
        Assert.Single(document.SharedNotes);
    }

    [Fact]
    public void PointersToTheWrongRecordKindAreMismatches()
    {
        var document = MappingTestReader.Read(
            "0 @I1@ INDI\n1 SOUR @N1@\n1 SNOTE @S1@\n1 OBJE @S1@\n"
            + "0 @S1@ SOUR\n1 REPO @N1@\n1 OBJE @N1@\n"
            + "0 @N1@ SNOTE x\n",
            GedcomSpecVersion.Gedcom70).Document;

        Assert.Equal(5, document.Diagnostics.Count(d => d.Code == GedcomDiagnosticCode.PointerTargetMismatch));
        Assert.Equal(["INDI.SOUR", "INDI.SNOTE", "INDI.OBJE", "SOUR.REPO", "SOUR.OBJE"], document.Diagnostics.Select(d => d.TagPath));
        Assert.Equal(5, document.Diagnostics.Count);
    }

    [Fact]
    public void ExtensionRecordsStayExtensionRecordsAmongTheTypedOnes()
    {
        var document = MappingTestReader.Read(
            "0 @S1@ SOUR\n0 _X a\n0 @Y1@ FOO\n0 @M1@ OBJE\n",
            GedcomSpecVersion.Gedcom70).Document;

        Assert.Equal(["_X", "FOO"], document.ExtensionRecords.Select(r => r.Structure.Tag));
        Assert.Equal([2, 3], document.ExtensionRecords.Select(r => r.SourceOrder));
        Assert.Single(document.Sources);
        Assert.Single(document.Multimedia);
    }

    private static GedcomDocument ReadWithHeaderChildren(string headerChildren, string records)
    {
        // MappingTestReader writes the header itself, so this builds the 7.0 file by hand and checks the accounting.
        var text = "0 HEAD\n1 GEDC\n2 VERS 7.0\n" + headerChildren + records + "0 TRLR\n";
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text), writable: false);
        var result = GedcomDocumentReader.Read(stream, new GedcomReadOptions { RecordLineAccounting = true });
        ModelAssert.FullyAccounted(result);
        return result.Document;
    }
}
