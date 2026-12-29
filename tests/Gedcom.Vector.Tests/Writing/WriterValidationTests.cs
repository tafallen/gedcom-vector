using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;
using Xunit;
using static Gedcom.Vector.Tests.Writing.WriterTestHelper;

namespace Gedcom.Vector.Tests.Writing;

/// <summary>
/// Content set in code that no rule of the version written can write as it stands is reported with
/// <see cref="GedcomDiagnosticCode.ContentNotWritable"/> at the element's tag path, with the member's model property name
/// as the argument, and is not written; nothing is lost silently.
/// </summary>
public class WriterValidationTests
{
    private const string Head551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n";
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n";
    private const string Secret = "PRIVATE-SENTINEL-4005";

    public static TheoryData<GedcomSpecVersion> Versions => new() { GedcomSpecVersion.Gedcom551, GedcomSpecVersion.Gedcom70 };

    private static string Head(GedcomSpecVersion version) => version == GedcomSpecVersion.Gedcom70 ? Head70 : Head551;

    // The (path, message) of each diagnostic of the code, in the order raised.
    private static List<string> Raised(IReadOnlyList<GedcomDiagnostic> diagnostics, GedcomDiagnosticCode code) =>
        [.. diagnostics.Where(d => d.Code == code).Select(d => d.TagPath + " " + d.Message)];

    private static string NotWritable(string path, string tag) =>
        path + " " + DiagnosticMessages.Format(DiagnosticMessages.For(GedcomDiagnosticCode.ContentNotWritable).Template, tag);

    [Theory]
    [MemberData(nameof(Versions))]
    public void AdoptedByWithoutFamilyIsReported(GedcomSpecVersion version)
    {
        var document = Read(Head(version) + "0 @I1@ INDI\n1 ADOP\n0 TRLR\n");
        var adoption = document.Individuals[0].Events[0];
        adoption.AdoptedBy = GedcomEnumValue.Parse<AdoptingParent>("BOTH");
        adoption.AdoptedByPhrase = Secret;

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.EndsWith("0 @I1@ INDI\n1 ADOP\n0 TRLR\n", text, StringComparison.Ordinal);
        Assert.Equal([NotWritable("INDI.ADOP", "IndividualEvent.AdoptedBy"), NotWritable("INDI.ADOP", "IndividualEvent.AdoptedByPhrase")], Raised(result.Diagnostics, GedcomDiagnosticCode.ContentNotWritable));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == GedcomDiagnosticCode.NotWrittenInVersion);
        Assert.DoesNotContain(result.Diagnostics, d => d.ToString().Contains(Secret, StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Versions))]
    public void FamilyOnAnEventWithoutAFamilyIsReported(GedcomSpecVersion version)
    {
        var document = Read(Head(version) + "0 @I1@ INDI\n1 DEAT\n1 BIRT\n0 @F1@ FAM\n0 TRLR\n");
        var death = document.Individuals[0].Events[0];
        death.FamilyXref = "@F1@";
        death.AdoptedBy = GedcomEnumValue.Parse<AdoptingParent>("HUSB");
        document.Individuals[0].Events[1].FamilyXref = "@F1@";
        document.Individuals[0].Events[1].AdoptedBy = GedcomEnumValue.Parse<AdoptingParent>("WIFE");

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.Contains("1 DEAT\n1 BIRT\n2 FAMC @F1@\n0 @F1@ FAM\n", text, StringComparison.Ordinal);
        Assert.Equal(
            [NotWritable("INDI.DEAT", "IndividualEvent.FamilyXref"), NotWritable("INDI.DEAT", "IndividualEvent.AdoptedBy"), NotWritable("INDI.BIRT", "IndividualEvent.AdoptedBy")],
            Raised(result.Diagnostics, GedcomDiagnosticCode.ContentNotWritable));
    }

    // A bare STAT is valid in neither version: 7.0 ord-STAT takes an Enum payload (payloads.tsv), and the 5.5.1 STAT
    // takes an LDS_*_DATE_STATUS word. So the status date alone has no form and is not written.
    [Theory]
    [MemberData(nameof(Versions))]
    public void StatusDateWithoutStatusIsReported(GedcomSpecVersion version)
    {
        var document = Read(Head(version) + "0 @I1@ INDI\n1 BAPL\n2 TEMP SLAKE\n0 TRLR\n");
        document.Individuals[0].LdsOrdinances[0].StatusDate = new GedcomDate("2 JAN 1990");

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain("STAT", text, StringComparison.Ordinal);
        Assert.Equal([NotWritable("INDI.BAPL", "LdsOrdinance.StatusDate")], Raised(result.Diagnostics, GedcomDiagnosticCode.ContentNotWritable));
    }

    [Theory]
    [MemberData(nameof(Versions))]
    public void StatusExtensionsAreWrittenUnderTheStatus(GedcomSpecVersion version)
    {
        var document = Read(Head(version) + "0 @I1@ INDI\n1 BAPL\n2 STAT BIC\n3 DATE 2 JAN 1990\n2 NOTE n\n0 TRLR\n");
        var ordinance = document.Individuals[0].LdsOrdinances[0];
        ordinance.StatusExtensions.Add(new GedcomExtension { Structure = new GedcomStructure { Tag = "_LAST" } });
        ordinance.StatusExtensions.Add(new GedcomExtension { Structure = new GedcomStructure { Tag = "_B" }, SourceOrder = 2 });
        ordinance.StatusExtensions.Add(new GedcomExtension { Structure = new GedcomStructure { Tag = "_A" }, SourceOrder = 1 });

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out _);

        Assert.Contains("1 BAPL\n2 STAT BIC\n3 DATE 2 JAN 1990\n3 _A\n3 _B\n3 _LAST\n2 NOTE n\n", text, StringComparison.Ordinal);

        ordinance.Status = null;
        ordinance.StatusDate = null;
        text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.Contains("1 BAPL\n2 NOTE n\n", text, StringComparison.Ordinal);
        Assert.Equal([NotWritable("INDI.BAPL", "LdsOrdinance.StatusExtensions")], Raised(result.Diagnostics, GedcomDiagnosticCode.ContentNotWritable));
    }

    [Theory]
    [MemberData(nameof(Versions))]
    public void MediumWithoutFormatIsReported(GedcomSpecVersion version)
    {
        var document = Read(Head(version) + "0 @M1@ OBJE\n1 FILE a.jpg\n0 TRLR\n");
        var file = document.Multimedia[0].Files[0];
        file.Format = null;
        file.Medium = GedcomEnumValue.Parse<Medium>("PHOTO");
        file.MediumPhrase = Secret;

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.EndsWith("0 @M1@ OBJE\n1 FILE a.jpg\n0 TRLR\n", text, StringComparison.Ordinal);
        Assert.Equal(
            [NotWritable("OBJE.FILE", "MultimediaFile.Medium"), NotWritable("OBJE.FILE", "MultimediaFile.MediumPhrase")],
            Raised(result.Diagnostics, GedcomDiagnosticCode.ContentNotWritable));
        Assert.DoesNotContain(result.Diagnostics, d => d.ToString().Contains(Secret, StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Versions))]
    public void MediumPhraseWithoutMediumIsReported(GedcomSpecVersion version)
    {
        var form = version == GedcomSpecVersion.Gedcom70 ? "image/jpeg" : "jpg";
        var document = Read(Head(version) + "0 @M1@ OBJE\n1 FILE a.jpg\n2 FORM " + form + "\n0 @S1@ SOUR\n1 REPO @R1@\n2 CALN 12\n0 @R1@ REPO\n0 TRLR\n");
        document.Multimedia[0].Files[0].MediumPhrase = Secret;
        document.Sources[0].RepositoryCitations[0].CallNumbers[0].MediumPhrase = Secret;

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain(Secret, text, StringComparison.Ordinal);
        Assert.Contains("1 FILE a.jpg\n2 FORM " + form + "\n", text, StringComparison.Ordinal);
        Assert.Contains("2 CALN 12\n", text, StringComparison.Ordinal);
        Assert.Equal(
            [NotWritable("OBJE.FILE", "MultimediaFile.MediumPhrase"), NotWritable("SOUR.REPO.CALN", "CallNumber.MediumPhrase")],
            Raised(result.Diagnostics, GedcomDiagnosticCode.ContentNotWritable));
    }

    [Theory]
    [MemberData(nameof(Versions))]
    public void NoteWithPointerAndTextIsReported(GedcomSpecVersion version)
    {
        var document = Read(Head(version) + "0 @I1@ INDI\n0 TRLR\n");
        document.Individuals[0].Notes.Add(new NoteStructure { SharedNoteXref = "@N1@", Text = Secret });

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain(Secret, text, StringComparison.Ordinal);
        var tag = version == GedcomSpecVersion.Gedcom70 ? "SNOTE" : "NOTE";
        Assert.Contains("1 " + tag + " @N1@\n", text, StringComparison.Ordinal);
        Assert.Equal([NotWritable("INDI." + tag, "NoteStructure.Text")], Raised(result.Diagnostics, GedcomDiagnosticCode.ContentNotWritable));
        Assert.DoesNotContain(result.Diagnostics, d => d.ToString().Contains(Secret, StringComparison.Ordinal));
    }

    // MIME, LANG, TRAN and SOUR are 7.0 note members only under an inline NOTE; a 7.0 SNOTE pointer has no substructures.
    [Fact]
    public void SharedNotePointerMembersAreReportedIn70()
    {
        var document = Read(Head70 + "0 @I1@ INDI\n1 SNOTE @N1@\n0 @N1@ SNOTE shared\n0 @S1@ SOUR\n0 TRLR\n");
        var note = document.Individuals[0].Notes[0];
        note.MimeType = "text/plain";
        note.Language = "en";
        note.Translations.Add(new NoteTranslation { Text = Secret });
        note.Citations.Add(new SourceCitation { SourceXref = "@S1@" });

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.Contains("1 SNOTE @N1@\n0 @N1@ SNOTE shared\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, text, StringComparison.Ordinal);
        var paths = result.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.NotWrittenInVersion).Select(d => d.TagPath).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(["INDI.SNOTE.LANG", "INDI.SNOTE.MIME", "INDI.SNOTE.SOUR", "INDI.SNOTE.TRAN"], paths);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == GedcomDiagnosticCode.ContentNotWritable);
    }

    [Fact]
    public void AnInlineNoteWithItsMembersIsNotReportedIn70()
    {
        var input = Head70 + "0 @I1@ INDI\n1 NOTE n\n2 MIME text/plain\n2 LANG en\n2 TRAN t\n3 LANG de\n2 SOUR @S1@\n1 SNOTE @N1@\n0 @N1@ SNOTE shared\n1 MIME text/plain\n0 @S1@ SOUR\n0 TRLR\n";
        var text = GedcomDocumentWriter.WriteToString(Read(input), Lf, out var result);

        Assert.Equal(input, text);
        Assert.Empty(result.Diagnostics);
    }
}
