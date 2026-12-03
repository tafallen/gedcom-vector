using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;
using Xunit;
using static Gedcom.Vector.Tests.Writing.WriterTestHelper;

namespace Gedcom.Vector.Tests.Writing;

public class CommonWriterTests
{
    private const string Head551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n";
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n";

    private static GedcomDiagnostic Single(IReadOnlyList<GedcomDiagnostic> diagnostics, GedcomDiagnosticCode code) =>
        Assert.Single(diagnostics, d => d.Code == code);

    [Fact]
    public void ChangeDateWithTimeRoundTrips()
    {
        var reread = AssertRoundTrip(Head551 + "0 @U1@ SUBM\n1 CHAN\n2 DATE 3 MAR 2002\n3 TIME 04:05:06.7\n0 TRLR\n");
        Assert.Equal("04:05:06.7", reread.Submitters[0].Change?.Date?.Time?.Raw);

        AssertRoundTrip(Head70 + "0 @U1@ SUBM\n1 CHAN\n2 DATE 4 MAR 2002\n1 CREA\n2 DATE 3 MAR 2002\n3 TIME 04:05:06Z\n0 TRLR\n");
    }

    [Fact]
    public void CreationDateIsNotWrittenIn551()
    {
        var document = Read(Head551 + "0 @U1@ SUBM\n0 TRLR\n");
        document.Submitters[0].Creation = new CreationDate { Date = new GedcomDate("1 JAN 2000") };

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain("CREA", text, StringComparison.Ordinal);
        Assert.Equal("SUBM.CREA", Single(result.Diagnostics, GedcomDiagnosticCode.NotWrittenInVersion).TagPath);
    }

    [Fact]
    public void PhraseOnAnExactDateIsReported()
    {
        var document = Read(Head70 + "0 @U1@ SUBM\n1 CHAN\n2 DATE 3 MAR 2002\n0 TRLR\n");
        document.Submitters[0].Change!.Date = new GedcomDate("3 MAR 2002") { Phrase = "p" };

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain("PHRASE", text, StringComparison.Ordinal);
        Assert.Equal("SUBM.CHAN.DATE.PHRASE", Single(result.Diagnostics, GedcomDiagnosticCode.NotWrittenInVersion).TagPath);
    }

    [Fact]
    public void AddressAndContactRoundTrip()
    {
        AssertRoundTrip(
            Head551 + "0 @R1@ REPO\n1 NAME Repo\n1 PHON 1\n1 PHON 2\n1 EMAIL e@x\n1 FAX 3\n1 WWW http://w\n"
            + "1 ADDR Line\n2 ADR1 a1\n2 ADR2 a2\n2 ADR3 a3\n2 CITY c\n2 STAE s\n2 POST p\n2 CTRY y\n"
            + "0 @U1@ SUBM\n1 NAME Sub\n1 LANG English\n1 LANG French\n1 ADDR\n2 CITY c\n0 TRLR\n");
        AssertRoundTrip(Head70 + "0 @U1@ SUBM\n1 NAME Sub\n1 PHON 1\n1 EMAIL e@x\n1 LANG en\n1 ADDR\n2 CTRY y\n0 TRLR\n");
    }

    [Fact]
    public void IdentifiersRoundTripPerVersion()
    {
        var r551 = AssertRoundTrip(
            Head551 + "0 @I1@ INDI\n1 REFN r1\n2 TYPE t\n1 RIN 5\n1 AFN a\n1 RFN f\n0 @R1@ REPO\n1 REFN r2\n1 RIN 6\n0 TRLR\n");
        Assert.Equal(4, r551.Individuals[0].Identifiers.Count);

        var r70 = AssertRoundTrip(
            Head70 + "0 @I1@ INDI\n1 REFN r1\n2 TYPE t\n1 UID 11111111-1111-1111-1111-111111111111\n1 EXID e1\n2 TYPE https://example.com/t\n0 TRLR\n");
        Assert.Equal(3, r70.Individuals[0].Identifiers.Count);
    }

    [Fact]
    public void IdentifierOfTheOtherVersionIsReported()
    {
        var document = Read(Head551 + "0 @I1@ INDI\n0 TRLR\n");
        document.Individuals[0].Identifiers.Add(new Identifier { Kind = IdentifierKind.Uid, Value = "u" });

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain("UID", text, StringComparison.Ordinal);
        Assert.Equal("INDI.UID", Single(result.Diagnostics, GedcomDiagnosticCode.NotWrittenInVersion).TagPath);
    }

    [Fact]
    public void SharedNoteRecordRoundTripsPerVersion()
    {
        var r551 = AssertRoundTrip(Head551 + "0 @N1@ NOTE first\n1 CONT second\n1 REFN r\n1 RIN 4\n1 CHAN\n2 DATE 1 JAN 2000\n0 TRLR\n");
        Assert.Equal("first\nsecond", r551.SharedNotes[0].Text);

        var r70 = AssertRoundTrip(
            Head70 + "0 @N1@ SNOTE text\n1 MIME text/plain\n1 LANG en\n1 TRAN tr\n1 UID 11111111-1111-1111-1111-111111111111\n1 CREA\n2 DATE 1 JAN 2000\n0 TRLR\n");
        Assert.Equal("text/plain", r70.SharedNotes[0].MimeType);
    }

    [Fact]
    public void SharedNoteMembersOf70AreReportedIn551()
    {
        const string Secret = "PRIVATE-SENTINEL-71c4";
        string[] expected = ["NOTE.MIME", "NOTE.LANG", "NOTE.TRAN", "NOTE.UID", "NOTE.EXID", "NOTE.CREA"];
        var document = Read(Head551 + "0 @N1@ NOTE text\n0 TRLR\n");
        var note = document.SharedNotes[0];
        note.MimeType = Secret;
        note.Language = Secret;
        note.Translations.Add(new NoteTranslation { Text = Secret });
        note.Identifiers.Add(new Identifier { Kind = IdentifierKind.Uid, Value = Secret });
        note.Identifiers.Add(new Identifier { Kind = IdentifierKind.Exid, Value = Secret });
        note.Creation = new CreationDate { Date = new GedcomDate("1 JAN 2000") };

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain(Secret, text, StringComparison.Ordinal);
        var raised = result.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.NotWrittenInVersion).ToList();
        Assert.Equal(expected.Order(StringComparer.Ordinal), raised.Select(d => d.TagPath!).Order(StringComparer.Ordinal));
        Assert.All(raised, d => Assert.DoesNotContain(Secret, d.ToString(), StringComparison.Ordinal));
        Assert.All(raised, d => Assert.Equal("@N1@", d.RecordXref));
    }

    [Fact]
    public void SharedNoteMembersOf551AreReportedIn70()
    {
        const string Secret = "PRIVATE-SENTINEL-71c4";
        var document = Read(Head70 + "0 @N1@ SNOTE text\n0 TRLR\n");
        document.SharedNotes[0].Identifiers.Add(new Identifier { Kind = IdentifierKind.Rin, Value = Secret });

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain(Secret, text, StringComparison.Ordinal);
        var diagnostic = Single(result.Diagnostics, GedcomDiagnosticCode.NotWrittenInVersion);
        Assert.Equal("SNOTE.RIN", diagnostic.TagPath);
        Assert.DoesNotContain(Secret, diagnostic.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void SharedNoteContentBothVersionsHoldRaisesNothing()
    {
        var document = Read(Head551 + "0 @N1@ NOTE text\n0 TRLR\n");
        document.SharedNotes[0].Identifiers.Add(new Identifier { Kind = IdentifierKind.Refn, Value = "r" });
        document.SharedNotes[0].Change = new ChangeDate { Date = new GedcomDate("1 JAN 2000") };

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.Contains("1 REFN r\n1 CHAN\n2 DATE 1 JAN 2000\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == GedcomDiagnosticCode.NotWrittenInVersion);
    }

    [Fact]
    public void SubmissionRecordRoundTrips()
    {
        AssertRoundTrip(
            Head551 + "0 @N1@ SUBN\n1 SUBM @U1@\n1 FAMF fam\n1 TEMP LOGAN\n1 ANCE 4\n1 DESC 5\n1 ORDI yes\n1 RIN 9\n0 @U1@ SUBM\n0 TRLR\n");
    }

    [Fact]
    public void ExtensionsOnTheHeaderKeepTheirRelativeOrder()
    {
        var input = Head551 + "1 SOUR APP\n1 _A 1\n1 NOTE n\n1 _B 2\n0 TRLR\n";

        var (text, _, _) = WriteAndReread(Read(input));

        Assert.Equal(input, text);
    }
}
