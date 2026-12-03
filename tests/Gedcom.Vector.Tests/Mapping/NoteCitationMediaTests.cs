using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Parsing.Mapping;
using Xunit;

namespace Gedcom.Vector.Tests.Mapping;

public class NoteCitationMediaTests
{
    // No 5.5.1 structure mapped so far holds a SOUR citation (it arrives with the records and events), so 5.5.1
    // citations are read through this probe owner, which has the shared citation rules and nothing else.
    private static readonly StructureMap<CitingProbe> CitingProbeMap = new StructureMap<CitingProbe>("_PROBE").AddCitations();

    private static readonly Action<CitingProbe, GedcomExtension> KeepOnProbe = static (probe, extension) => probe.Extensions.Add(extension);

    private static IEnumerable<GedcomDiagnosticCode> Codes(GedcomDocument document) => document.Diagnostics.Select(d => d.Code);

    private sealed class CitingProbe : GedcomElement, ICitationOwner
    {
        public List<SourceCitation> Citations { get; } = [];

        public List<SourceCitation>? CitationsOrNull => Citations;
    }

    // Maps the children of a level-0 probe structure with the citation rules, asserting full accounting.
    private static (CitingProbe Probe, MapContext Context) MapCitations(string text, GedcomSpecVersion version)
    {
        var structure = GedcomStructure.ParseGedcomText(text, version);
        var accounting = new MappingAccounting();
        var context = new MapContext(version, new DiagnosticBag(100), accounting);
        context.BeginRecord(structure);
        accounting.Record(structure, MappingDisposition.Modelled);
        var probe = new CitingProbe();
        CitingProbeMap.MapChildren(probe, structure, "_PROBE", context, KeepOnProbe);
        ModelAssert.FullyAccounted(structure, accounting);
        return (probe, context);
    }

    // The pointers one record queues, in order, mapped through the real document map. The SNOTE, SOUR and OBJE records
    // they name are not mapped before Task 13, so only the queued kinds are checked here, not their resolution.
    private static List<(string Xref, RecordKind Kind)> QueuedPointers(string record, GedcomSpecVersion version)
    {
        var context = new MapContext(version, new DiagnosticBag(100), null);
        var mapper = new GedcomModelMapper(new GedcomDocument(), context);
        mapper.MapRecord(GedcomStructure.ParseGedcomText(record, version), 0);
        return context.Pointers.Select(p => (p.Xref, p.Expected)).ToList();
    }

    [Fact]
    public void MapsInlineAndSharedNotes()
    {
        const string record551 =
            "0 @U1@ SUBM\n"
            + "1 NAME A\n"
            + "1 NOTE @N1@\n"
            + "1 NOTE First line\n"
            + "2 CONT second line\n"
            + "1 NOTE\n"
            + "1 CHAN\n"
            + "2 DATE 1 JAN 2000\n"
            + "2 NOTE @N2@\n"
            + "2 NOTE changed\n";
        var document551 = MappingTestReader.Read(record551, GedcomSpecVersion.Gedcom551).Document;
        var submitter = Assert.Single(document551.Submitters);
        Assert.Equal(3, submitter.Notes.Count);
        Assert.Equal("@N1@", submitter.Notes[0].SharedNoteXref);
        Assert.True(submitter.Notes[0].IsShared);
        Assert.Null(submitter.Notes[0].Text);
        Assert.Equal(1, submitter.Notes[0].SourceOrder);
        Assert.Equal("First line\nsecond line", submitter.Notes[1].Text);
        Assert.False(submitter.Notes[1].IsShared);
        Assert.Null(submitter.Notes[2].Text);
        Assert.False(submitter.Notes[2].IsShared);
        var change = Assert.IsType<ChangeDate>(submitter.Change);
        Assert.Equal("@N2@", change.Notes[0].SharedNoteXref);
        Assert.Equal("changed", change.Notes[1].Text);
        Assert.Equal(1, change.Notes[0].SourceOrder);

        // The shared-note records are not in the file: the only diagnostics are the two dangling pointers.
        Assert.All(Codes(document551), code => Assert.Equal(GedcomDiagnosticCode.DanglingPointer, code));
        Assert.Equal([("@N1@", RecordKind.SharedNote), ("@N2@", RecordKind.SharedNote)], QueuedPointers(record551, GedcomSpecVersion.Gedcom551));

        const string record70 =
            "0 @R1@ REPO\n"
            + "1 NAME Archive\n"
            + "1 SNOTE @N1@\n"
            + "1 NOTE Text\n"
            + "2 MIME text/html\n"
            + "2 LANG en\n"
            + "2 TRAN Texte\n"
            + "3 MIME text/plain\n"
            + "3 LANG fr\n"
            + "3 _X y\n"
            + "2 SOUR @S1@\n"
            + "3 PAGE 4\n"
            + "1 SNOTE @VOID@\n";
        var document70 = MappingTestReader.Read(record70, GedcomSpecVersion.Gedcom70).Document;
        var repository = Assert.Single(document70.Repositories);
        Assert.Equal(3, repository.Notes.Count);
        Assert.Equal("@N1@", repository.Notes[0].SharedNoteXref);
        Assert.True(repository.Notes[0].IsShared);
        var note = repository.Notes[1];
        Assert.Equal("Text", note.Text);
        Assert.Equal("text/html", note.MimeType);
        Assert.Equal("en", note.Language);
        var translation = Assert.Single(note.Translations);
        Assert.Equal("Texte", translation.Text);
        Assert.Equal("text/plain", translation.MimeType);
        Assert.Equal("fr", translation.Language);
        Assert.Equal(2, translation.SourceOrder);
        Assert.Equal("_X", Assert.Single(translation.Extensions).Structure.Tag);
        var citation = Assert.Single(note.Citations);
        Assert.Equal("@S1@", citation.SourceXref);
        Assert.Equal("4", citation.Page);
        Assert.Equal("@VOID@", repository.Notes[2].SharedNoteXref);
        Assert.All(Codes(document70), code => Assert.Equal(GedcomDiagnosticCode.DanglingPointer, code));
        Assert.Equal(
            [("@N1@", RecordKind.SharedNote), ("@S1@", RecordKind.Source), ("@VOID@", RecordKind.SharedNote)],
            QueuedPointers(record70, GedcomSpecVersion.Gedcom70));
    }

    [Fact]
    public void SevenNoteWithAPointerIsAnInvalidPayload()
    {
        var document = MappingTestReader.Read("0 @U1@ SUBM\n1 NAME A\n1 NOTE @N1@\n1 SNOTE text\n", GedcomSpecVersion.Gedcom70).Document;

        var submitter = Assert.Single(document.Submitters);
        Assert.Empty(submitter.Notes);
        Assert.Equal(["NOTE", "SNOTE"], submitter.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal([GedcomDiagnosticCode.InvalidPayload, GedcomDiagnosticCode.InvalidPayload], Codes(document));
    }

    [Fact]
    public void NotesFollowEachVersionsTables()
    {
        // 5.5.1 has no SNOTE, MIME, LANG, TRAN or SOUR under NOTE: each is an extension with UnmodelledStandardTag.
        var document = MappingTestReader.Read(
            "0 @U1@ SUBM\n1 NAME A\n1 SNOTE @N1@\n1 NOTE text\n2 LANG en\n",
            GedcomSpecVersion.Gedcom551).Document;

        var submitter = Assert.Single(document.Submitters);
        Assert.Equal("SNOTE", Assert.Single(submitter.Extensions).Structure.Tag);
        var note = Assert.Single(submitter.Notes);
        Assert.Null(note.Language);
        Assert.Equal("LANG", Assert.Single(note.Extensions).Structure.Tag);
        Assert.Equal([GedcomDiagnosticCode.UnmodelledStandardTag, GedcomDiagnosticCode.UnmodelledStandardTag], Codes(document));
    }

    [Fact]
    public void MapsCitationWithPageDataEventAndQuality()
    {
        const string record =
            "0 @U1@ SUBM\n"
            + "1 NAME A\n"
            + "1 NOTE n\n"
            + "2 SOUR @S1@\n"
            + "3 PAGE p. 4\n"
            + "3 DATA\n"
            + "4 DATE 1 JAN 1900\n"
            + "5 TIME 10:00\n"
            + "5 PHRASE New Year\n"
            + "4 TEXT the text\n"
            + "5 MIME text/plain\n"
            + "5 LANG en\n"
            + "4 TEXT more\n"
            + "3 EVEN BIRT\n"
            + "4 PHRASE birth\n"
            + "4 ROLE OTHER\n"
            + "5 PHRASE witness\n"
            + "3 QUAY 2\n"
            + "3 NOTE cited\n"
            + "3 SNOTE @N1@\n"
            + "3 OBJE @O1@\n"
            + "4 TITL t\n";
        var document = MappingTestReader.Read(record, GedcomSpecVersion.Gedcom70).Document;

        var citation = Assert.Single(Assert.Single(Assert.Single(document.Submitters).Notes).Citations);
        Assert.Equal("@S1@", citation.SourceXref);
        Assert.Null(citation.InlineDescription);
        Assert.Empty(citation.InlineTexts);
        Assert.Equal("p. 4", citation.Page);

        var data = Assert.IsType<CitationData>(citation.Data);
        Assert.Equal(1, data.SourceOrder);
        var date = Assert.IsType<GedcomDate>(data.Date);
        Assert.Equal("1 JAN 1900", date.Raw);
        Assert.Equal("10:00", date.Time?.Raw);
        Assert.Equal("New Year", date.Phrase);
        Assert.Equal(2, data.Texts.Count);
        Assert.Equal("the text", data.Texts[0].Text);
        Assert.Equal("text/plain", data.Texts[0].MimeType);
        Assert.Equal("en", data.Texts[0].Language);
        Assert.Equal("more", data.Texts[1].Text);

        var cited = Assert.IsType<CitedEvent>(citation.EventCited);
        Assert.Equal(EventAttributeType.Birth, cited.Type?.Known);
        Assert.Equal("birth", cited.TypePhrase);
        Assert.Equal(AssociationRole.Other, cited.Role?.Known);
        Assert.Equal("witness", cited.RolePhrase);

        Assert.Equal(DataQuality.Secondary, citation.Quality?.Known);
        Assert.Equal("2", citation.Quality?.Raw);
        Assert.Equal("cited", citation.Notes[0].Text);
        Assert.Equal("@N1@", citation.Notes[1].SharedNoteXref);
        var link = Assert.Single(citation.Media);
        Assert.Equal("@O1@", link.MultimediaXref);
        Assert.Equal("t", link.Title);
        Assert.Null(link.Embedded);

        Assert.All(Codes(document), code => Assert.Equal(GedcomDiagnosticCode.DanglingPointer, code));
        Assert.Equal(
            [("@S1@", RecordKind.Source), ("@N1@", RecordKind.SharedNote), ("@O1@", RecordKind.Multimedia)],
            QueuedPointers(record, GedcomSpecVersion.Gedcom70));
    }

    [Fact]
    public void MapsPointerCitation551()
    {
        var (probe, context) = MapCitations(
            "0 _P\n"
            + "1 SOUR @S1@\n"
            + "2 PAGE 12\n"
            + "2 EVEN MARR\n"
            + "3 ROLE (Best man)\n"
            + "2 DATA\n"
            + "3 DATE 1 JAN 1900\n"
            + "3 TEXT entry\n"
            + "2 QUAY 1\n"
            + "2 NOTE @N1@\n"
            + "2 OBJE @O1@\n",
            GedcomSpecVersion.Gedcom551);

        var citation = Assert.Single(probe.Citations);
        Assert.Equal("@S1@", citation.SourceXref);
        Assert.Equal("12", citation.Page);
        Assert.Equal(EventAttributeType.Marriage, citation.EventCited?.Type?.Known);
        Assert.Equal("(Best man)", citation.EventCited?.Role?.Raw);
        Assert.Equal("1 JAN 1900", citation.Data?.Date?.Raw);
        Assert.Equal("entry", Assert.Single(citation.Data!.Texts).Text);
        Assert.Equal(DataQuality.Questionable, citation.Quality?.Known);
        Assert.Equal("@N1@", Assert.Single(citation.Notes).SharedNoteXref);
        Assert.Equal("@O1@", Assert.Single(citation.Media).MultimediaXref);
        Assert.Empty(context.Diagnostics.Items);
        Assert.Equal(
            [("@S1@", RecordKind.Source), ("@N1@", RecordKind.SharedNote), ("@O1@", RecordKind.Multimedia)],
            context.Pointers.Select(p => (p.Xref, p.Expected)));
    }

    [Fact]
    public void CitationExtensionsKeepTheirSourceOrder()
    {
        var document = MappingTestReader.Read(
            "0 @U1@ SUBM\n1 NAME A\n1 NOTE n\n2 SOUR @S1@\n3 PAGE p\n3 _APID x\n3 DATA\n",
            GedcomSpecVersion.Gedcom70).Document;

        var citation = Assert.Single(Assert.Single(Assert.Single(document.Submitters).Notes).Citations);
        Assert.Equal("p", citation.Page);
        var extension = Assert.Single(citation.Extensions);
        Assert.Equal("_APID", extension.Structure.Tag);
        Assert.Equal(1, extension.SourceOrder);
        Assert.Equal(2, citation.Data?.SourceOrder);
    }

    [Fact]
    public void MapsInlineSource551()
    {
        var (probe, context) = MapCitations(
            "0 _P\n"
            + "1 SOUR Parish register\n"
            + "2 CONT of St Mary\n"
            + "2 TEXT First entry\n"
            + "3 CONC  continued\n"
            + "2 TEXT Second entry\n"
            + "2 NOTE about it\n"
            + "2 QUAY 3\n"
            + "2 OBJE\n"
            + "3 FILE register.jpg\n"
            + "4 FORM jpeg\n"
            + "2 _X y\n"
            + "1 SOUR\n",
            GedcomSpecVersion.Gedcom551);

        Assert.Equal(2, probe.Citations.Count);
        var citation = probe.Citations[0];
        Assert.Null(citation.SourceXref);
        Assert.Equal("Parish register\nof St Mary", citation.InlineDescription);
        Assert.Equal(2, citation.InlineTexts.Count);
        Assert.Equal("First entry continued", citation.InlineTexts[0].Text);
        Assert.Equal(0, citation.InlineTexts[0].SourceOrder);
        Assert.Equal("Second entry", citation.InlineTexts[1].Text);
        Assert.Equal("about it", Assert.Single(citation.Notes).Text);
        Assert.Equal(DataQuality.Direct, citation.Quality?.Known);
        var embedded = Assert.IsType<EmbeddedMultimedia>(Assert.Single(citation.Media).Embedded);
        Assert.Equal("register.jpg", Assert.Single(embedded.Files).Path);
        Assert.Equal("_X", Assert.Single(citation.Extensions).Structure.Tag);

        // An inline citation with no text at all is still a citation.
        Assert.Null(probe.Citations[1].SourceXref);
        Assert.Null(probe.Citations[1].InlineDescription);
        Assert.Empty(context.Diagnostics.Items);
        Assert.Empty(context.Pointers);
    }

    [Fact]
    public void MapsEmbeddedObje551()
    {
        const string record =
            "0 @U1@ SUBM\n"
            + "1 NAME A\n"
            + "1 OBJE\n"
            + "2 FILE photo.jpg\n"
            + "3 FORM jpeg\n"
            + "4 MEDI photo\n"
            + "2 TITL Family photo\n"
            + "2 FILE scan.tif\n"
            + "3 FORM tiff\n"
            + "4 TYPE book\n"
            + "3 TITL The scan\n"
            + "2 _X y\n"
            + "1 OBJE @O1@\n";
        var document = MappingTestReader.Read(record, GedcomSpecVersion.Gedcom551).Document;

        var submitter = Assert.Single(document.Submitters);
        Assert.Equal(2, submitter.Media.Count);
        var link = submitter.Media[0];
        Assert.Null(link.MultimediaXref);
        Assert.Null(link.Title);
        Assert.Equal(1, link.SourceOrder);
        Assert.Equal("_X", Assert.Single(link.Extensions).Structure.Tag);
        Assert.Equal(3, link.Extensions[0].SourceOrder);
        var embedded = Assert.IsType<EmbeddedMultimedia>(link.Embedded);
        Assert.Equal("Family photo", embedded.Title);
        Assert.Equal(2, embedded.Files.Count);
        Assert.Equal("photo.jpg", embedded.Files[0].Path);
        Assert.Equal("jpeg", embedded.Files[0].Format);
        Assert.Equal(Medium.Photo, embedded.Files[0].Medium?.Known);
        Assert.Equal(0, embedded.Files[0].SourceOrder);
        Assert.Equal("scan.tif", embedded.Files[1].Path);
        Assert.Equal(Medium.Book, embedded.Files[1].Medium?.Known);
        Assert.Equal("The scan", embedded.Files[1].Title);
        Assert.Equal(2, embedded.Files[1].SourceOrder);

        Assert.Equal("@O1@", submitter.Media[1].MultimediaXref);
        Assert.Null(submitter.Media[1].Embedded);
        Assert.Equal([GedcomDiagnosticCode.DanglingPointer], Codes(document));
        Assert.Equal([("@O1@", RecordKind.Multimedia)], QueuedPointers(record, GedcomSpecVersion.Gedcom551));
    }

    [Fact]
    public void EmbeddedMultimediaIsAPlainGroupingOfTheLink()
    {
        // It describes the link's own OBJE structure, so the link carries the order and the extensions.
        Assert.False(typeof(GedcomElement).IsAssignableFrom(typeof(EmbeddedMultimedia)));
    }

    [Theory]
    [InlineData("2 TITL T\n2 FILE a.jpg\n", true)]
    [InlineData("2 FILE a.jpg\n2 TITL T\n", true)]
    [InlineData("2 TITL T\n", false)]
    public void PointerLinkTitleFollowsTheFormNotTheLineOrder551(string children, bool embedded)
    {
        var document = MappingTestReader.Read("0 @U1@ SUBM\n1 NAME A\n1 OBJE @O1@\n" + children + "0 @O1@ OBJE\n1 FILE b.jpg\n", GedcomSpecVersion.Gedcom551).Document;

        var link = Assert.Single(Assert.Single(document.Submitters).Media);
        Assert.Equal("@O1@", link.MultimediaXref);
        if (embedded)
        {
            // A pointer link with FILE children carries the embedded form too, and the TITL belongs to it.
            Assert.Null(link.Title);
            Assert.Equal("T", link.Embedded?.Title);
            Assert.Equal("a.jpg", Assert.Single(link.Embedded!.Files).Path);
        }
        else
        {
            Assert.Equal("T", link.Title);
            Assert.Null(link.Embedded);
        }

        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void EmbeddedLinkTitleBeforeItsFilesIsTheEmbeddedTitle551()
    {
        var document = MappingTestReader.Read("0 @U1@ SUBM\n1 NAME A\n1 OBJE\n2 TITL T\n2 FILE a.jpg\n", GedcomSpecVersion.Gedcom551).Document;

        var link = Assert.Single(Assert.Single(document.Submitters).Media);
        Assert.Null(link.Title);
        Assert.Equal("T", link.Embedded?.Title);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void EmbeddedObjeWithAPayloadIsKeptWhole()
    {
        var document = MappingTestReader.Read("0 @U1@ SUBM\n1 NAME A\n1 OBJE photo.jpg\n2 FILE a.jpg\n", GedcomSpecVersion.Gedcom551).Document;

        var submitter = Assert.Single(document.Submitters);
        Assert.Empty(submitter.Media);
        Assert.Equal("OBJE", Assert.Single(submitter.Extensions).Structure.Tag);
        Assert.Equal([GedcomDiagnosticCode.InvalidPayload], Codes(document));
    }

    [Theory]
    [InlineData("4 TYPE book\n4 MEDI photo\n")]
    [InlineData("4 MEDI photo\n5 PHRASE x\n")]
    [InlineData("4 MEDI photo\n4 MEDI book\n")]
    [InlineData("4 _X y\n")]
    public void FormWithAnUnexpectedSubstructureIsKeptWhole(string formChildren)
    {
        var document = MappingTestReader.Read(
            "0 @U1@ SUBM\n1 NAME A\n1 OBJE\n2 FILE a.jpg\n3 FORM jpeg\n" + formChildren,
            GedcomSpecVersion.Gedcom551).Document;

        var file = Assert.Single(Assert.Single(document.Submitters).Media[0].Embedded!.Files);
        Assert.Null(file.Format);
        Assert.Null(file.Medium);
        Assert.Equal("FORM", Assert.Single(file.Extensions).Structure.Tag);
        Assert.Equal([GedcomDiagnosticCode.UnexpectedSubstructure], Codes(document));
    }

    [Fact]
    public void MapsCrop70()
    {
        var document = MappingTestReader.Read(
            "0 @U1@ SUBM\n"
            + "1 NAME A\n"
            + "1 OBJE @O1@\n"
            + "2 CROP\n"
            + "3 TOP 10\n"
            + "3 LEFT 20\n"
            + "3 HEIGHT 30\n"
            + "3 WIDTH 40\n"
            + "2 TITL Detail\n"
            + "1 OBJE @O2@\n"
            + "2 CROP\n"
            + "3 TOP x\n"
            + "3 LEFT -1\n"
            + "3 WIDTH 5\n",
            GedcomSpecVersion.Gedcom70).Document;

        var media = Assert.Single(document.Submitters).Media;
        var crop = Assert.IsType<Crop>(media[0].Crop);
        Assert.Equal(10, crop.Top);
        Assert.Equal(20, crop.Left);
        Assert.Equal(30, crop.Height);
        Assert.Equal(40, crop.Width);
        Assert.Equal(0, crop.SourceOrder);
        Assert.Equal("Detail", media[0].Title);

        // Ruling 4: an integer that does not parse keeps its whole structure as an extension, with InvalidPayload.
        var malformed = Assert.IsType<Crop>(media[1].Crop);
        Assert.Null(malformed.Top);
        Assert.Null(malformed.Left);
        Assert.Equal(5, malformed.Width);
        Assert.Equal(["TOP", "LEFT"], malformed.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal([0, 1], malformed.Extensions.Select(e => e.SourceOrder ?? -1));
        Assert.Equal(
            [GedcomDiagnosticCode.InvalidPayload, GedcomDiagnosticCode.InvalidPayload],
            Codes(document).Where(c => c != GedcomDiagnosticCode.DanglingPointer));
    }

    [Fact]
    public void MapsFileStructures70()
    {
        // 7.0 FILE belongs to the OBJE record (Task 13); the probe maps it directly with the shared FILE map.
        var structure = GedcomStructure.ParseGedcomText(
            "0 FILE media/a.mp3\n1 FORM audio/mpeg\n2 MEDI AUDIO\n3 PHRASE Interview\n1 TITL Interview\n1 TRAN media/a.ogg\n2 FORM audio/ogg\n",
            GedcomSpecVersion.Gedcom70);
        var accounting = new MappingAccounting();
        var context = new MapContext(GedcomSpecVersion.Gedcom70, new DiagnosticBag(100), accounting);
        context.BeginRecord(structure);
        var file = context.Element(structure, new MapScope(context, 0, "FILE"), new MultimediaFile { Path = structure.Value }, NoteCitationMediaMaps.FileMap);
        ModelAssert.FullyAccounted(structure, accounting);

        Assert.Equal("media/a.mp3", file.Path);
        Assert.Equal("audio/mpeg", file.Format);
        Assert.Equal(Medium.Audio, file.Medium?.Known);
        Assert.Equal("Interview", file.MediumPhrase);
        Assert.Equal("Interview", file.Title);
        var translation = Assert.Single(file.Translations);
        Assert.Equal("media/a.ogg", translation.Path);
        Assert.Equal("audio/ogg", translation.Format);
        Assert.Empty(context.Diagnostics.Items);
    }

    [Fact]
    public void UnknownQualityWarnsAndKeepsRaw()
    {
        var document = MappingTestReader.Read(
            "0 @U1@ SUBM\n1 NAME A\n1 NOTE n\n2 SOUR @S1@\n3 QUAY 7\n",
            GedcomSpecVersion.Gedcom70).Document;

        var citation = Assert.Single(Assert.Single(Assert.Single(document.Submitters).Notes).Citations);
        Assert.Equal("7", citation.Quality?.Raw);
        Assert.Null(citation.Quality?.Known);
        var warning = Assert.Single(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.UnknownEnumValue);
        Assert.Equal(GedcomDiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal("SUBM.NOTE.SOUR.QUAY", warning.TagPath);
    }

    [Fact]
    public void EmptyNoteWithOnlyContinuationsKeepsTheLeadingNewLine()
    {
        var document = MappingTestReader.Read(
            "0 @U1@ SUBM\n1 NAME A\n1 NOTE\n2 CONT only continuation\n2 CONT second\n",
            GedcomSpecVersion.Gedcom551).Document;

        var note = Assert.Single(Assert.Single(document.Submitters).Notes);
        Assert.Equal("\nonly continuation\nsecond", note.Text);
        Assert.False(note.IsShared);
        Assert.Empty(document.Diagnostics);
    }

    [Fact]
    public void SharedNotePointerKeepsItsChildrenAsExtensions()
    {
        var document = MappingTestReader.Read(
            "0 @U1@ SUBM\n1 NAME A\n1 NOTE @N1@\n2 _X y\n2 SOUR @S1@\n",
            GedcomSpecVersion.Gedcom551).Document;

        var note = Assert.Single(Assert.Single(document.Submitters).Notes);
        Assert.Equal("@N1@", note.SharedNoteXref);
        Assert.Equal(["_X", "SOUR"], note.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal([0, 1], note.Extensions.Select(e => e.SourceOrder ?? -1));

        // 5.5.1 NOTE has no SOUR, so the citation is an unmodelled standard tag and is not queued as a pointer.
        Assert.Equal(
            [GedcomDiagnosticCode.UnmodelledStandardTag, GedcomDiagnosticCode.DanglingPointer],
            Codes(document).Order());
    }

    [Fact]
    public void VoidSourceAndMediaPointersAreQueuedSilently()
    {
        const string record = "0 @U1@ SUBM\n1 NAME A\n1 NOTE n\n2 SOUR @VOID@\n3 OBJE @VOID@\n1 OBJE @VOID@\n";
        var document = MappingTestReader.Read(record, GedcomSpecVersion.Gedcom70).Document;

        var submitter = Assert.Single(document.Submitters);
        var citation = Assert.Single(Assert.Single(submitter.Notes).Citations);
        Assert.Equal("@VOID@", citation.SourceXref);
        Assert.Equal("@VOID@", Assert.Single(citation.Media).MultimediaXref);
        Assert.Equal("@VOID@", Assert.Single(submitter.Media).MultimediaXref);
        Assert.Empty(document.Diagnostics);
        Assert.Equal(
            [("@VOID@", RecordKind.Source), ("@VOID@", RecordKind.Multimedia), ("@VOID@", RecordKind.Multimedia)],
            QueuedPointers(record, GedcomSpecVersion.Gedcom70));
    }

    private sealed class NestedParts
    {
        public GedcomEnumValue<Sex>? Sex { get; set; }
    }

    private sealed class NestedOwner : GedcomElement
    {
    }

    // A scalar _A whose sub-leaf _B is itself a scalar whose sub-leaf SEX raises a diagnostic when its value is unknown.
    private static readonly StructureMap<NestedParts> NestedPartsMap = new StructureMap<NestedParts>("_A", "_B")
        .Add("_B", "_B", GedcomVersions.Both, static (_, _, _) => { }, single: true, under: ["_A"])
        .Add("SEX", "SEX", GedcomVersions.Both, static (parts, child, scope) => parts.Sex = scope.Context.Enum<Sex>(child), single: true, under: ["_B"]);

    [Fact]
    public void NestedScalarDiagnosticNamesTheIntermediateTag()
    {
        var root = GedcomStructure.ParseGedcomText("0 _R\n1 _A x\n2 _B y\n3 SEX bogus\n", GedcomSpecVersion.Gedcom70);
        var accounting = new MappingAccounting();
        var context = new MapContext(GedcomSpecVersion.Gedcom70, new DiagnosticBag(100), accounting);
        context.BeginRecord(root);
        accounting.Record(root, MappingDisposition.Modelled);
        Assert.True(context.Scalar(root.Children[0], new NestedOwner(), new MapScope(context, 0, "_A"), NestedPartsMap, out var parts));

        ModelAssert.FullyAccounted(root, accounting);
        Assert.Equal("bogus", parts?.Sex?.Raw);
        var diagnostic = Assert.Single(context.Diagnostics.Items);
        Assert.Equal(GedcomDiagnosticCode.UnknownEnumValue, diagnostic.Code);
        Assert.Equal("_A._B.SEX", diagnostic.TagPath);
    }

    [Fact]
    public void ScalarWithoutSubstructuresIsRecordedWithoutParts()
    {
        var root = GedcomStructure.ParseGedcomText("0 _R\n1 _A x\n", GedcomSpecVersion.Gedcom70);
        var accounting = new MappingAccounting();
        var context = new MapContext(GedcomSpecVersion.Gedcom70, new DiagnosticBag(100), accounting);
        context.BeginRecord(root);
        accounting.Record(root, MappingDisposition.Modelled);

        Assert.True(context.Scalar(root.Children[0], new NestedOwner(), new MapScope(context, 0, "_A"), NestedPartsMap, out var parts));

        Assert.Null(parts);
        ModelAssert.FullyAccounted(root, accounting);
        Assert.Empty(context.Diagnostics.Items);
    }

    [Fact]
    public void VersionWrongDateSubTagKeepsTheWholeDate()
    {
        var (probe, context) = MapCitations("0 _P\n1 SOUR @S1@\n2 DATA\n3 DATE 1900\n4 TIME 10:00\n", GedcomSpecVersion.Gedcom551);

        var data = Assert.IsType<CitationData>(Assert.Single(probe.Citations).Data);
        Assert.Null(data.Date);
        Assert.Equal("DATE", Assert.Single(data.Extensions).Structure.Tag);
        Assert.Equal([GedcomDiagnosticCode.UnexpectedSubstructure], context.Diagnostics.Items.Select(d => d.Code));
    }
}
