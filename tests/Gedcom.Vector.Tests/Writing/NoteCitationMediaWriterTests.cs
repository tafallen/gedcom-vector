using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;
using Xunit;
using static Gedcom.Vector.Tests.Writing.WriterTestHelper;

namespace Gedcom.Vector.Tests.Writing;

public class NoteCitationMediaWriterTests
{
    private const string Head551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n";
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n";

    private static GedcomDiagnostic Single(IReadOnlyList<GedcomDiagnostic> diagnostics, GedcomDiagnosticCode code) =>
        Assert.Single(diagnostics, d => d.Code == code);

    [Fact]
    public void InlineAndSharedNotesRoundTripPerVersion()
    {
        var r70 = AssertRoundTrip(
            Head70 + "0 @I1@ INDI\n1 NOTE inline\n2 MIME text/plain\n2 LANG en\n2 TRAN translated\n3 MIME text/html\n3 LANG de\n2 SOUR @S1@\n3 PAGE 4\n"
            + "1 SNOTE @N1@\n1 NOTE\n0 @N1@ SNOTE shared\n0 @S1@ SOUR\n0 TRLR\n");
        var notes70 = r70.Individuals[0].Notes;
        Assert.Equal(3, notes70.Count);
        Assert.Equal("inline", notes70[0].Text);
        Assert.Equal("text/plain", notes70[0].MimeType);
        Assert.Equal("de", notes70[0].Translations[0].Language);
        Assert.Single(notes70[0].Citations);
        Assert.True(notes70[1].IsShared);
        Assert.False(notes70[2].IsShared);

        var r551 = AssertRoundTrip(
            Head551 + "0 @I1@ INDI\n1 NOTE inline text\n2 CONT second line\n1 NOTE @N1@\n1 NOTE\n0 @N1@ NOTE shared text\n0 TRLR\n");
        var notes551 = r551.Individuals[0].Notes;
        Assert.Equal(3, notes551.Count);
        Assert.Equal("inline text\nsecond line", notes551[0].Text);
        Assert.True(notes551[1].IsShared);
        Assert.False(notes551[2].IsShared);
    }

    [Fact]
    public void SharedNoteRecordCitationsRoundTripPerVersion()
    {
        var r70 = AssertRoundTrip(Head70 + "0 @N1@ SNOTE shared\n1 SOUR @S1@\n2 PAGE 9\n0 @S1@ SOUR\n0 TRLR\n");
        Assert.Single(r70.SharedNotes[0].Citations);

        var r551 = AssertRoundTrip(Head551 + "0 @N1@ NOTE shared\n1 SOUR @S1@\n2 PAGE 9\n0 @S1@ SOUR\n0 TRLR\n");
        Assert.Single(r551.SharedNotes[0].Citations);
    }

    [Theory]
    [InlineData("a\n\nb\n")]
    [InlineData("\n")]
    [InlineData("  indented\n    more indented\n\ntail")]
    public void MultiLineNoteWithBlankLinesRoundTrips(string text)
    {
        foreach (var head in new[] { Head551, Head70 })
        {
            var document = Read(head + "0 @I1@ INDI\n1 NOTE x\n0 TRLR\n");
            document.Individuals[0].Notes[0].Text = text;

            var (output, diagnostics, reread) = WriteAndReread(document);

            Assert.Empty(diagnostics);
            Assert.Equal(text, reread.Individuals[0].Notes[0].Text);
            Assert.DoesNotContain("\n\n", output.Replace("\r", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void CitationWithInterleavedApidKeepsOrder()
    {
        var r551 = AssertRoundTrip(
            Head551 + "0 @I1@ INDI\n1 SOUR @S1@\n2 PAGE p1\n2 QUAY 3\n2 _APID 1,2::3\n2 DATA\n3 DATE 1 JAN 1900\n3 TEXT extract\n2 EVEN BIRT\n3 ROLE CHIL\n"
            + "2 NOTE after\n0 @S1@ SOUR\n0 TRLR\n");
        var citation = r551.Individuals[0].Citations[0];
        Assert.Equal("p1", citation.Page);
        Assert.Single(citation.Extensions);

        var r70 = AssertRoundTrip(
            Head70 + "1 SCHMA\n2 TAG _APID https://example.com/apid\n0 @I1@ INDI\n1 SOUR @S1@\n2 PAGE p1\n2 QUAY 3\n2 _APID 1,2::3\n2 DATA\n3 DATE 1 JAN 1900\n"
            + "4 PHRASE new year\n3 TEXT extract\n4 MIME text/plain\n4 LANG en\n2 EVEN BIRT\n3 PHRASE born\n3 ROLE OTHER\n4 PHRASE helper\n0 @S1@ SOUR\n0 TRLR\n");
        var citation70 = r70.Individuals[0].Citations[0];
        Assert.Single(citation70.Extensions);
        Assert.Equal("new year", citation70.Data?.Date?.Phrase);
        Assert.Equal("helper", citation70.EventCited?.RolePhrase);
    }

    [Fact]
    public void CitationInAncestryOrderKeepsApidAndIsStable()
    {
        var input = Head551 + "0 @I1@ INDI\n1 SOUR @S1@\n2 PAGE p1\n2 _APID 1,2::3\n2 QUAY 3\n2 DATA\n3 DATE 1 JAN 1900\n0 @S1@ SOUR\n0 TRLR\n";
        var (first, diagnostics, reread) = WriteAndReread(Read(input));

        Assert.Empty(diagnostics);
        var second = GedcomDocumentWriter.WriteToString(reread, Lf, out _);
        Assert.Equal(first, second);
        Assert.Contains("2 _APID 1,2::3\n", first, StringComparison.Ordinal);
        Assert.Single(reread.Individuals[0].Citations[0].Extensions);
    }

    [Fact]
    public void InlineSourceAndEmbeddedMediaRoundTripIn551()
    {
        var reread = AssertRoundTrip(
            Head551 + "0 @I1@ INDI\n1 SOUR inline description\n2 QUAY 2\n2 NOTE n\n2 TEXT the text\n2 OBJE\n3 FILE c.jpg\n4 FORM jpeg\n5 MEDI photo\n4 TITL ct\n"
            + "1 SOUR\n2 PAGE only a page\n1 OBJE\n2 TITL Emb\n2 FILE a.jpg\n3 FORM jpeg\n4 MEDI photo\n3 TITL ft\n2 FILE b.png\n3 FORM png\n1 OBJE @M1@\n"
            + "0 @M1@ OBJE\n1 FILE m.jpg\n2 FORM jpeg\n0 TRLR\n");
        var individual = reread.Individuals[0];
        Assert.Equal("inline description", individual.Citations[0].InlineDescription);
        Assert.Null(individual.Citations[0].SourceXref);
        Assert.Equal("the text", individual.Citations[0].InlineTexts[0].Text);
        Assert.Null(individual.Citations[1].InlineDescription);
        Assert.Equal(2, individual.Media[0].Embedded?.Files.Count);
        Assert.Equal("Emb", individual.Media[0].Embedded?.Title);
        Assert.NotNull(individual.Media[1].MultimediaXref);
        Assert.Equal("photo", individual.Media[0].Embedded?.Files[0].Medium?.Raw);
        Assert.Equal("photo", individual.Citations[0].Media[0].Embedded?.Files[0].Medium?.Raw);
    }

    [Fact]
    public void InlineFormsAreReportedIn70()
    {
        var document = Read(Head70 + "0 @I1@ INDI\n1 SOUR @S1@\n1 OBJE @M1@\n0 @S1@ SOUR\n0 @M1@ OBJE\n1 FILE a\n2 FORM x\n0 TRLR\n");
        document.Individuals[0].Citations.Add(new SourceCitation { InlineDescription = "x" });
        document.Individuals[0].Media.Add(new MultimediaLink { Embedded = new EmbeddedMultimedia() });

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.Equal(1, Count(text, "1 SOUR "));
        Assert.Equal(1, Count(text, "1 OBJE "));
        var paths = result.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.NotWrittenInVersion).Select(d => d.TagPath).Order().ToList();
        Assert.Equal(["INDI.OBJE", "INDI.SOUR"], paths);
    }

    [Fact]
    public void CropAndFileTranslationRoundTripIn70()
    {
        var reread = AssertRoundTrip(
            Head70 + "0 @I1@ INDI\n1 OBJE @M1@\n2 TITL t\n2 CROP\n3 TOP 1\n3 LEFT 2\n3 HEIGHT 3\n3 WIDTH 4\n"
            + "0 @M1@ OBJE\n1 FILE a.jpg\n2 FORM image/jpeg\n3 MEDI PHOTO\n4 PHRASE a photo\n2 TITL ti\n2 TRAN b.png\n3 FORM image/png\n2 TRAN c.gif\n0 TRLR\n");
        var link = reread.Individuals[0].Media[0];
        Assert.Equal(1, link.Crop?.Top);
        Assert.Equal(4, link.Crop?.Width);
        var file = reread.Multimedia[0].Files[0];
        Assert.Equal(2, file.Translations.Count);
        Assert.Equal("image/png", file.Translations[0].Format);
        Assert.Equal("a photo", file.MediumPhrase);
    }

    [Fact]
    public void CropIn551RaisesNotWrittenInVersion()
    {
        var document = Read(Head551 + "0 @I1@ INDI\n1 OBJE @M1@\n0 @M1@ OBJE\n1 FILE a.jpg\n2 FORM jpeg\n0 TRLR\n");
        document.Individuals[0].Media[0].Crop = new Crop { Top = 1, Height = 2 };
        document.Multimedia[0].Files[0].Translations.Add(new MultimediaFileTranslation { Path = "b.png" });
        document.Multimedia[0].Files[0].Medium = GedcomEnumValue.Parse<Medium>("photo");
        document.Multimedia[0].Files[0].MediumPhrase = "p";

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain("CROP", text, StringComparison.Ordinal);
        Assert.DoesNotContain("TRAN", text, StringComparison.Ordinal);
        Assert.DoesNotContain("PHRASE", text, StringComparison.Ordinal);
        var paths = result.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.NotWrittenInVersion).Select(d => d.TagPath).Order().ToList();
        Assert.Equal(["INDI.OBJE.CROP", "OBJE.FILE.FORM.TYPE.PHRASE", "OBJE.FILE.TRAN"], paths);
    }

    [Fact]
    public void NoteMembersOfTheOtherVersionAreReported()
    {
        var document = Read(Head551 + "0 @I1@ INDI\n1 NOTE n\n1 NOTE @N1@\n0 @N1@ NOTE shared\n0 TRLR\n");
        var note = document.Individuals[0].Notes[0];
        note.MimeType = "text/plain";
        note.Translations.Add(new NoteTranslation { Text = "t" });
        document.Individuals[0].Notes[1].Language = "en";

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain("MIME", text, StringComparison.Ordinal);
        Assert.DoesNotContain("TRAN", text, StringComparison.Ordinal);
        Assert.Contains("1 NOTE @N1@\n", text, StringComparison.Ordinal);
        var paths = result.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.NotWrittenInVersion).Select(d => d.TagPath).Order().ToList();
        Assert.Equal(["INDI.NOTE.LANG", "INDI.NOTE.MIME", "INDI.NOTE.TRAN"], paths);
    }

    [Fact]
    public void SourceRecordWithDataRepositoryCitationsAndCallNumbersRoundTrips()
    {
        var r70 = AssertRoundTrip(
            Head70 + "0 @S1@ SOUR\n1 AUTH author\n1 TITL title\n1 ABBR abbr\n1 PUBL publisher\n1 DATA\n2 AGNC agency\n2 EVEN BIRT, DEAT, MARR\n3 DATE FROM 1900 TO 1950\n"
            + "4 PHRASE mid century\n3 PLAC Town\n2 EVEN CENS\n2 NOTE data note\n1 TEXT extract\n2 MIME text/plain\n2 LANG en\n1 REPO @R1@\n2 CALN 123\n3 MEDI BOOK\n4 PHRASE a book\n"
            + "2 CALN 456\n2 NOTE repo note\n1 OBJE @M1@\n1 NOTE n\n1 REFN r\n0 @R1@ REPO\n1 NAME Archive\n0 @M1@ OBJE\n1 FILE f.jpg\n2 FORM image/jpeg\n0 TRLR\n");
        var source = r70.Sources[0];
        Assert.Equal(2, source.Data?.Events.Count);
        Assert.Equal(3, source.Data?.Events[0].Types.Count);
        Assert.Equal("mid century", source.Data?.Events[0].Date?.Phrase);
        Assert.Equal("Town", source.Data?.Events[0].Place?.Name);
        Assert.Equal("agency", source.Data?.Agency);
        Assert.Equal(2, source.RepositoryCitations[0].CallNumbers.Count);
        Assert.Equal("a book", source.RepositoryCitations[0].CallNumbers[0].MediumPhrase);

        var r551 = AssertRoundTrip(
            Head551 + "0 @S1@ SOUR\n1 AUTH author\n1 TITL title\n1 ABBR abbr\n1 PUBL publisher\n1 DATA\n2 AGNC agency\n2 EVEN BIRT, DEAT\n3 DATE FROM 1900 TO 1950\n3 PLAC Town\n"
            + "2 NOTE data note\n1 TEXT extract\n1 REPO @R1@\n2 CALN 123\n3 MEDI book\n2 NOTE repo note\n1 REPO\n2 CALN 456\n1 OBJE @M1@\n1 NOTE n\n1 REFN r\n1 RIN 5\n"
            + "0 @R1@ REPO\n1 NAME Archive\n0 @M1@ OBJE\n1 FILE f.jpg\n2 FORM jpeg\n0 TRLR\n");
        var source551 = r551.Sources[0];
        Assert.Equal(2, source551.RepositoryCitations.Count);
        Assert.Null(source551.RepositoryCitations[1].RepositoryXref);
        Assert.Equal(2, source551.Data?.Events[0].Types.Count);
    }

    [Fact]
    public void RepositoryCitationWithoutPointerIsReportedIn70()
    {
        var document = Read(Head70 + "0 @S1@ SOUR\n1 REPO @R1@\n0 @R1@ REPO\n0 TRLR\n");
        document.Sources[0].RepositoryCitations.Add(new RepositoryCitation());

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.Equal(1, Count(text, "1 REPO"));
        Assert.Equal("SOUR.REPO", Single(result.Diagnostics, GedcomDiagnosticCode.NotWrittenInVersion).TagPath);
    }

    [Fact]
    public void ProbedContentThatOnlyReportsItselfRaisesNotWrittenInVersion()
    {
        const string Secret = "PRIVATE-SENTINEL-5e0b";
        var document = Read(Head551 + "0 @I1@ INDI\n1 NOTE n\n0 TRLR\n");
        document.Individuals[0].Notes[0].Citations.Add(new SourceCitation { InlineDescription = Secret });

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain(Secret, text, StringComparison.Ordinal);
        var diagnostic = Single(result.Diagnostics, GedcomDiagnosticCode.NotWrittenInVersion);
        Assert.Equal("INDI.NOTE.SOUR", diagnostic.TagPath);
        Assert.DoesNotContain(Secret, diagnostic.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void MultimediaRecordRoundTrips()
    {
        var r70 = AssertRoundTrip(
            Head70 + "0 @M1@ OBJE\n1 RESN LOCKED\n1 FILE a.jpg\n2 FORM image/jpeg\n3 MEDI PHOTO\n2 TITL t\n1 SOUR @S1@\n2 PAGE p\n1 NOTE n\n1 REFN r\n2 TYPE kind\n"
            + "1 CHAN\n2 DATE 1 JAN 2000\n3 TIME 01:02:03\n0 @S1@ SOUR\n0 TRLR\n");
        var record70 = r70.Multimedia[0];
        Assert.Equal("LOCKED", record70.Restriction?.Raw);
        Assert.Single(record70.Files);
        Assert.Single(record70.Citations);

        var r551 = AssertRoundTrip(
            Head551 + "0 @M1@ OBJE\n1 FILE a.jpg\n2 FORM jpeg\n3 TYPE photo\n2 TITL t\n1 FILE b.png\n2 FORM png\n1 SOUR @S1@\n1 NOTE n\n1 REFN r\n1 RIN 7\n"
            + "1 CHAN\n2 DATE 1 JAN 2000\n3 TIME 01:02:03\n0 @S1@ SOUR\n0 TRLR\n");
        var record551 = r551.Multimedia[0];
        Assert.Equal(2, record551.Files.Count);
        Assert.Equal("photo", record551.Files[0].Medium?.Raw);
    }

    private static int Count(string text, string value)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }
}
