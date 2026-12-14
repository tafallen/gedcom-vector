using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing.Mapping;
using Xunit;
using static Gedcom.Vector.Tests.Conversion.ConversionTestHelper;

namespace Gedcom.Vector.Tests.Conversion;

/// <summary>Notes, inline sources, embedded media and void pointers across the versions (Rulings 6, 7, 8, 15 and 16).</summary>
public class RecordCreationTests
{
    private const string Head551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n1 SUBM @U1@\n";
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @U1@\n";
    private const string Submitter = "0 @U1@ SUBM\n1 NAME N\n";

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551, GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom70, GedcomSpecVersion.Gedcom551)]
    public void AConvertedNotePointerStillResolves(GedcomSpecVersion from, GedcomSpecVersion to)
    {
        var input = from == GedcomSpecVersion.Gedcom551
            ? Head551 + Submitter + "0 @I1@ INDI\n1 NOTE @N1@\n0 @N1@ NOTE Shared text\n0 TRLR\n"
            : Head70 + Submitter + "0 @I1@ INDI\n1 SNOTE @N1@\n0 @N1@ SNOTE Shared text\n0 TRLR\n";

        var result = GedcomVersionConverter.Convert(Read(input), to);

        Assert.DoesNotContain(result.Report.Diagnostics, d => (int)d.Code is >= 3000 and < 4000);
        Assert.DoesNotContain(result.Document.Diagnostics, d => (int)d.Code is >= 3000 and < 4000);
        var note = Assert.Single(Assert.Single(result.Document.Individuals).Notes);
        Assert.Equal("@N1@", note.SharedNoteXref);
        Assert.Equal("@N1@", Assert.Single(result.Document.SharedNotes).Xref);
    }

    [Fact]
    public void CreatingManyRecordsTakesLinearTime()
    {
        // One person with 100,000 embedded media links, in a document that uses @O2@ already.
        const int count = 100_000;
        var person = new GedcomStructure { Tag = "INDI", Xref = "@I1@" };
        for (var i = 0; i < count; i++)
        {
            person.Children.Add(new GedcomStructure { Tag = "OBJE" });
        }

        var report = new ConversionReport(GedcomSpecVersion.Gedcom551, GedcomSpecVersion.Gedcom70);
        var session = new ConversionSession([person, new GedcomStructure { Tag = "OBJE", Xref = "@O2@" }], report.From, report.To, default, report);
        foreach (var link in person.Children)
        {
            NoteSourceMediaRows.EmbeddedMediaToRecord(new ConversionScope(session, link, person, [person], "OBJE", "record-INDI", "@I1@", "INDI.OBJE"), link);
        }

        Assert.Equal(["@O1@", "@O3@", "@O4@"], person.Children.Take(3).Select(c => c.Value));
        Assert.Equal($"@O{count + 1}@", person.Children[^1].Value);
        Assert.Equal(count + 1, session.XrefProbes);
        Assert.Equal(1, session.RestrictionSearches);
        Assert.Equal("@S1@", session.NewXref('S'));
    }

    [Fact]
    public void NestedInlineFormsCreateEachRecordOnce()
    {
        // The nesting 5.5.1 models: an embedded OBJE and an inline NOTE inside an inline SOUR inside a BIRT.
        const string input = Head551 + Submitter
            + "0 @I1@ INDI\n1 BIRT\n2 SOUR Parish register\n3 TEXT Baptism\n3 OBJE\n4 FILE a.jpg\n5 FORM jpg\n3 NOTE Citation note\n"
            + "1 SOUR Census\n0 @S1@ SOUR\n1 TITL Existing\n0 TRLR\n";

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70);

        Assert.Contains("0 @I1@ INDI\n1 BIRT\n2 SOUR @S2@\n3 OBJE @O1@\n3 NOTE Citation note\n1 SOUR @S3@\n", output, StringComparison.Ordinal);
        Assert.Contains("0 @S1@ SOUR\n1 TITL Existing\n", output, StringComparison.Ordinal);
        Assert.Contains("0 @S2@ SOUR\n1 TITL Parish register\n1 TEXT Baptism\n", output, StringComparison.Ordinal);
        Assert.Contains("0 @S3@ SOUR\n1 TITL Census\n", output, StringComparison.Ordinal);
        Assert.Contains("0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM image/jpeg\n", output, StringComparison.Ordinal);
        Assert.Equal(
            ["@I1@ INDI.BIRT.SOUR.OBJE.FILE.FORM ValueRewritten Transformed", "@O1@ OBJE RecordCreated Transformed", "@S2@ SOUR RecordCreated Transformed", "@S3@ SOUR RecordCreated Transformed"],
            DescribeLines(report));

        var document = Read(output);
        Assert.Equal(["@S1@", "@S2@", "@S3@"], document.Sources.Select(s => s.Xref).ToArray());
        Assert.Equal("@O1@", Assert.Single(document.Multimedia).Xref);
        Assert.DoesNotContain(document.Diagnostics, d => (int)d.Code is >= 3000 and < 4000);
    }

    // GEDCOM 5.5 has notes on an embedded object, and programs still write them in 5.5.1 files, where the object has none.
    // The 7.0 link has none either, but its record does.
    [Fact]
    public void TheNotesOfAnEmbeddedObjectMoveToItsRecord()
    {
        const string input = Head551 + Submitter + "0 @I1@ INDI\n1 OBJE\n2 FILE a.jpg\n3 FORM image/jpeg\n2 NOTE At the sea\n3 CONT in May\n2 NOTE @N1@\n0 @N1@ NOTE Shared\n0 TRLR\n";

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70);

        Assert.Contains("0 @I1@ INDI\n1 OBJE @O1@\n0 @", output, StringComparison.Ordinal);
        Assert.Contains("0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM image/jpeg\n1 NOTE At the sea\n2 CONT in May\n1 SNOTE @N1@\n0 ", output, StringComparison.Ordinal);
        Assert.Equal(
            ["@I1@ INDI.OBJE.NOTE TagRenamed Transformed", "@N1@ NOTE TagRenamed Transformed", "@O1@ OBJE RecordCreated Transformed"],
            report.Entries.Select(e => e.RecordXref + " " + e.TagPath + " " + e.Code + " " + e.Action).Order(StringComparer.Ordinal));
        Assert.Empty(report.Diagnostics);
    }

    [Fact]
    public void AnInlineSourceInsideAnInlineNoteIsNotModelledAndStaysAsWritten()
    {
        // Review Focus 2's literal nesting: 5.5.1 NOTE_STRUCTURE has no SOUR_CITATION, so the source rules do not model
        // a SOUR under an inline NOTE. The row walk does not enter it: no record is created and it stays as written.
        const string input = Head551 + Submitter
            + "0 @I1@ INDI\n1 BIRT\n2 NOTE Event note\n3 SOUR Parish register\n0 @S1@ SOUR\n1 TITL Existing\n0 TRLR\n";

        var (output, result, _) = ConvertAndWrite(input, GedcomSpecVersion.Gedcom70);

        Assert.Contains("0 @I1@ INDI\n1 BIRT\n2 NOTE Event note\n3 SOUR Parish register\n", output, StringComparison.Ordinal);
        Assert.DoesNotContain("@S2@", output, StringComparison.Ordinal);
        Assert.True(result.Report.Entries.Count == 0, Describe(result.Report.Entries));

        // 7.0 has a SOUR under a NOTE, but only as a pointer: mapping the text one reports it and keeps it as written.
        var diagnostic = Assert.Single(result.Report.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.InvalidPayload, diagnostic.Code);
        Assert.Equal("INDI.BIRT.NOTE.SOUR", diagnostic.TagPath);
    }

    [Fact]
    public void AnInlineSourceUnderANoteRecordBecomesARecord()
    {
        const string input = Head551 + Submitter + "0 @N1@ NOTE Text\n1 SOUR Parish register\n2 QUAY 1\n0 TRLR\n";

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70);

        Assert.Contains("0 @N1@ SNOTE Text\n1 SOUR @S1@\n2 QUAY 1\n", output, StringComparison.Ordinal);
        Assert.Contains("0 @S1@ SOUR\n1 TITL Parish register\n", output, StringComparison.Ordinal);
        Assert.Equal(["@S1@ SOUR RecordCreated Transformed", "@N1@ NOTE TagRenamed Transformed"], DescribeLines(report));
    }

    [Fact]
    public void NotesAndCitationsOfANameVariantAreLostNotConverted()
    {
        // 5.5.1 ROMN carries NOTE and SOUR; the 7.0 NAME-TRAN it corresponds to holds neither, so both are lost: no
        // record is created for the citation and nothing under ROMN is renamed. The sweep reports each lost structure
        // once, at its SOUR and NOTE under the renamed TRAN.
        const string input = Head551 + Submitter
            + "0 @I1@ INDI\n1 NAME Ann /Smith/\n2 ROMN x\n3 SOUR Inline\n3 NOTE @N1@\n0 @N1@ NOTE Text\n0 TRLR\n";

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70);

        Assert.DoesNotContain("Inline", output, StringComparison.Ordinal);
        Assert.DoesNotContain("@S1@", output, StringComparison.Ordinal);
        Assert.DoesNotContain(report.Entries, e => e.Code == GedcomDiagnosticCode.RecordCreated);
        var nameEntries = report.Entries
            .Where(e => e.TagPath.StartsWith("INDI.NAME", StringComparison.Ordinal) && e.Code != GedcomDiagnosticCode.TagRenamed)
            .ToList();
        Assert.Single(report.Entries, e => e.TagPath == "INDI.NAME.ROMN" && e.Code == GedcomDiagnosticCode.TagRenamed);
        Assert.All(nameEntries, e => Assert.Equal(GedcomDiagnosticCode.NotInTargetVersion, e.Code));
        foreach (var lost in new[] { "INDI.NAME.TRAN.SOUR", "INDI.NAME.TRAN.NOTE" })
        {
            Assert.Single(nameEntries, e => lost == e.TagPath || lost.StartsWith(e.TagPath + ".", StringComparison.Ordinal));
        }

        Assert.Equal(["@N1@ NOTE TagRenamed Transformed"], DescribeLines(report).Where(l => !l.Contains("INDI.NAME", StringComparison.Ordinal)).ToArray());
        var reread = Read(output);
        Assert.DoesNotContain(reread.Diagnostics, d => d.Code == GedcomDiagnosticCode.InvalidPayload);
        Assert.Empty(reread.Sources);
    }

    [Fact]
    public void ADanglingPointerXrefIsNotReusedForANewRecord()
    {
        const string input = Head551 + Submitter + "0 @I1@ INDI\n1 SOUR @S1@\n1 OBJE @O1@\n1 SOUR Inline\n1 OBJE\n2 FILE a.jpg\n3 FORM jpg\n0 TRLR\n";

        var (output, _) = Convert(input, GedcomSpecVersion.Gedcom70);

        Assert.Contains("0 @S2@ SOUR\n1 TITL Inline\n", output, StringComparison.Ordinal);
        Assert.Contains("0 @O2@ OBJE\n1 FILE a.jpg\n", output, StringComparison.Ordinal);
        Assert.DoesNotContain("0 @S1@ SOUR", output, StringComparison.Ordinal);
        Assert.DoesNotContain("0 @O1@ OBJE", output, StringComparison.Ordinal);
    }

    [Fact]
    public void InlineTextsAreJoinedIntoTheRecordText()
    {
        const string input = Head551 + Submitter + "0 @I1@ INDI\n1 SOUR\n2 TEXT First\n2 TEXT Second\n2 NOTE Kept\n0 TRLR\n";

        var (output, _) = Convert(input, GedcomSpecVersion.Gedcom70);

        Assert.Contains("0 @I1@ INDI\n1 SOUR @S1@\n2 NOTE Kept\n", output, StringComparison.Ordinal);
        Assert.Contains("0 @S1@ SOUR\n1 TEXT First\n2 CONT Second\n", output, StringComparison.Ordinal);
        Assert.DoesNotContain("TITL", output, StringComparison.Ordinal);
    }

    [Fact]
    public void TheMediaTitleGoesToEachFileThatHasNone()
    {
        const string input = Head551 + Submitter
            + "0 @I1@ INDI\n1 OBJE\n2 FILE a.jpg\n3 FORM jpg\n2 FILE b.jpg\n3 FORM jpg\n3 TITL Back\n2 TITL Portrait\n0 TRLR\n";

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom70);

        Assert.Contains("0 @I1@ INDI\n1 OBJE @O1@\n", output, StringComparison.Ordinal);
        Assert.Contains(
            "0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM image/jpeg\n2 TITL Portrait\n1 FILE b.jpg\n2 FORM image/jpeg\n2 TITL Back\n0 ",
            output,
            StringComparison.Ordinal);
        Assert.Single(report.Entries, e => e.Code == GedcomDiagnosticCode.RecordCreated);
    }

    [Fact]
    public void AVoidPointerIsDroppedBeforeItsSubstructuresAreConverted()
    {
        const string input = Head70 + Submitter
            + "0 @I1@ INDI\n1 FAMC @VOID@\n2 PEDI BIRTH\n2 SNOTE @N1@\n1 SOUR @VOID@\n2 OBJE @VOID@\n0 @N1@ SNOTE Text\n0 TRLR\n";

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom551);

        Assert.Contains("0 @I1@ INDI\n0 @N1@ NOTE Text\n", output, StringComparison.Ordinal);
        Assert.Equal(
            ["@I1@ INDI.FAMC VoidPointerDropped Dropped", "@I1@ INDI.SOUR VoidPointerDropped Dropped", "@N1@ SNOTE TagRenamed Transformed"],
            DescribeLines(report));
        Assert.All(report.Entries.Take(2), e => Assert.Contains(e.TagPath[5..], e.Message, StringComparison.Ordinal));
    }

    [Fact]
    public void AVoidPointerIsDroppedWhateverTheStrategy()
    {
        const string input = Head70 + Submitter + "0 @I1@ INDI\n1 ASSO @VOID@\n2 ROLE FRIEND\n0 TRLR\n";

        var (output, report) = Convert(input, GedcomSpecVersion.Gedcom551, DowngradeStrategy.ReportAndKeepAsExtension);

        Assert.Contains("0 @I1@ INDI\n0 TRLR\n", output, StringComparison.Ordinal);
        Assert.Equal(["@I1@ INDI.ASSO VoidPointerDropped Dropped"], DescribeLines(report));
    }

    [Fact]
    public void AVoidHeaderSubmitterIsReplacedByARealSubmitter()
    {
        var (created, createdReport) = Convert("0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @VOID@\n0 TRLR\n", GedcomSpecVersion.Gedcom551);

        Assert.Contains("\n1 SUBM @U1@\n", created, StringComparison.Ordinal);
        Assert.Contains("0 @U1@ SUBM\n1 NAME Unknown\n", created, StringComparison.Ordinal);
        Assert.DoesNotContain("VOID", created, StringComparison.Ordinal);
        Assert.Equal(["HEAD.SUBM VoidPointerDropped Dropped", "@U1@ SUBM RecordCreated Transformed"], DescribeLines(createdReport).Select(l => l.Trim()).ToArray());

        var (existing, existingReport) = Convert("0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SUBM @VOID@\n0 @A1@ SUBM\n1 NAME N\n0 TRLR\n", GedcomSpecVersion.Gedcom551);

        Assert.Contains("\n1 SUBM @A1@\n", existing, StringComparison.Ordinal);
        Assert.DoesNotContain("Unknown", existing, StringComparison.Ordinal);
        Assert.Equal(["HEAD.SUBM VoidPointerDropped Dropped", "HEAD.SUBM HeaderValueRewritten Transformed"], DescribeLines(existingReport).Select(l => l.Trim()).ToArray());
    }

    [Fact]
    public void TheVoidRowServesEveryRequiredPointerTypeOfSeventy()
    {
        var expected = MappingRegistry.Maps
            .SelectMany(m => m.Rules)
            .Where(r => r.Pointer == PointerShape.Required && (r.Versions & GedcomVersions.V70) != 0)
            .Select(r => r.TypeId)
            .ToHashSet(StringComparer.Ordinal);
        var row = Assert.Single(ConversionTable.Rows, r => r.Id == "void-pointer-551");

        Assert.True(row.BeforeChildren);
        Assert.Equal(expected.Order(StringComparer.Ordinal), row.SourceTypeIds.Order(StringComparer.Ordinal));
        foreach (var typeId in new[] { "INDI-FAMC", "ASSO", "SOUR", "OBJE", "SNOTE", "SUBM", "FAM-HUSB", "FAM-WIFE", "CHIL", "ALIA" })
        {
            Assert.Contains(typeId, row.SourceTypeIds);
        }
    }

    [Fact]
    public void ReportMessagesNameTheSourceTagWhateverTheOrderOfRenameAndReport()
    {
        var (_, upReport) = Convert(Head551 + Submitter + "0 @I1@ INDI\n1 AFN 1\n0 @N1@ NOTE Text\n0 TRLR\n", GedcomSpecVersion.Gedcom70);

        var afn = Assert.Single(upReport.Entries, e => e.TagPath == "INDI.AFN");
        Assert.Contains("AFN", afn.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("EXID", afn.Message, StringComparison.Ordinal);
        var note = Assert.Single(upReport.Entries, e => e.TagPath == "NOTE");
        Assert.DoesNotContain("SNOTE", note.Message, StringComparison.Ordinal);

        var (_, downReport) = Convert(Head70 + Submitter + "0 @N1@ SNOTE Text\n0 TRLR\n", GedcomSpecVersion.Gedcom551);

        var snote = Assert.Single(downReport.Entries);
        Assert.Contains("SNOTE", snote.Message, StringComparison.Ordinal);
    }

    private static string[] DescribeLines(ConversionReport report) =>
        report.Entries.Select(e => e.RecordXref + " " + e.TagPath + " " + e.Code + " " + e.Action).ToArray();
}
