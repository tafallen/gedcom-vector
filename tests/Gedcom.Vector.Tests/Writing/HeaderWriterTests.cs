using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;
using Xunit;
using static Gedcom.Vector.Tests.Writing.WriterTestHelper;

namespace Gedcom.Vector.Tests.Writing;

public class HeaderWriterTests
{
    private const string Header551 =
        "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 DEST ANSTFILE\n1 DATE 1 JAN 2000\n2 TIME 10:20:30\n1 SUBM @U1@\n1 SUBN @N1@\n"
        + "1 FILE f.ged\n1 COPR (c) x\n1 CHAR UTF-8\n2 VERS 1.0\n1 LANG English\n1 PLAC\n2 FORM City, State\n"
        + "1 SOUR APP\n2 VERS 1.2\n2 NAME Name\n2 CORP Corp\n3 PHON 123\n3 EMAIL a@b.c\n3 FAX 456\n3 WWW http://x\n3 ADDR Street\n4 ADR1 one\n4 CITY Town\n"
        + "2 DATA Dat\n3 DATE 2 FEB 2001\n4 TIME 01:02:03\n3 COPR (c) d\n1 NOTE a header note\n"
        + "0 @U1@ SUBM\n1 NAME Sub\n0 @N1@ SUBN\n1 SUBM @U1@\n0 TRLR\n";

    private const string Header70 =
        "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SCHMA\n2 TAG _X https://example.com/x\n1 DEST d\n1 DATE 1 JAN 2000\n2 TIME 10:20:30\n1 SUBM @U1@\n1 COPR (c) x\n1 LANG en\n"
        + "1 PLAC\n2 FORM City, State\n1 SOUR APP\n2 VERS 1\n2 NAME N\n2 CORP C\n3 PHON 1\n3 ADDR Street\n4 POST 123\n"
        + "2 DATA D\n3 DATE 2 FEB 2001\n4 TIME 01:02:03\n3 COPR (c) d\n1 NOTE a header note\n0 @U1@ SUBM\n1 NAME Sub\n0 TRLR\n";

    private static GedcomDiagnostic Single(IReadOnlyList<GedcomDiagnostic> diagnostics, GedcomDiagnosticCode code) =>
        Assert.Single(diagnostics, d => d.Code == code);

    [Fact]
    public void HeaderRoundTrips551()
    {
        var reread = AssertRoundTrip(Header551);

        Assert.Equal("UTF-8", reread.Header.CharacterSet);
        Assert.Equal("1.0", reread.Header.CharacterSetVersion);
        Assert.Equal("City, State", reread.Header.PlaceForm);
        Assert.Equal("@N1@", reread.Header.SubmissionXref);
        Assert.Equal("10:20:30", reread.Header.TransmissionDate?.Time?.Raw);
    }

    [Fact]
    public void HeaderRoundTrips70()
    {
        var reread = AssertRoundTrip(Header70);

        Assert.Single(reread.Header.Schema);
        Assert.Equal("City, State", reread.Header.PlaceForm);
        Assert.Equal("a header note", reread.Header.Note?.Text);
    }

    [Fact]
    public void HeaderSharedNoteIsASharedNotePointerPerVersion()
    {
        var reread = AssertRoundTrip("0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SNOTE @N1@\n0 @N1@ SNOTE text\n0 TRLR\n");
        Assert.Equal("@N1@", reread.Header.Note?.SharedNoteXref);

        var document = Read("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n0 TRLR\n");
        document.Header.Note = new NoteStructure { SharedNoteXref = "@N1@" };
        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain("NOTE", text, StringComparison.Ordinal);
        Assert.Equal("HEAD.NOTE", Single(result.Diagnostics, GedcomDiagnosticCode.NotWrittenInVersion).TagPath);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70, "0 HEAD\n1 GEDC\n2 VERS 7.0\n0 TRLR\n", new[] { "HEAD.GEDC.VERS" })]
    [InlineData(GedcomSpecVersion.Gedcom551, "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n0 TRLR\n", new[] { "HEAD.GEDC.VERS", "HEAD.GEDC.FORM", "HEAD.CHAR" })]
    public void MissingFormatIsWrittenWithVersionAndRaises4001(GedcomSpecVersion version, string expected, string[] paths)
    {
        var document = new GedcomDocument { SourceVersion = version };

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.Equal(expected, text);
        var raised = result.Diagnostics.Where(d => d.Code == GedcomDiagnosticCode.HeaderValueRewritten).Select(d => d.TagPath).ToList();
        Assert.Equal(paths, raised);
        Assert.DoesNotContain(Read(text).Diagnostics, d => d.Severity == GedcomDiagnosticSeverity.Error);
    }

    [Fact]
    public void VersionOutsideTheTargetFamilyIsRewritten()
    {
        var document = Read("0 HEAD\n1 GEDC\n2 VERS 5.5\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n0 TRLR\n");

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.Equal("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n0 TRLR\n", text);
        Assert.Equal("HEAD.GEDC.VERS", Single(result.Diagnostics, GedcomDiagnosticCode.HeaderValueRewritten).TagPath);
    }

    [Fact]
    public void SevenDotZeroPatchVersionIsKept()
    {
        var (text, diagnostics, _) = WriteAndReread(Read("0 HEAD\n1 GEDC\n2 VERS 7.0.14\n0 TRLR\n"));

        Assert.Equal("0 HEAD\n1 GEDC\n2 VERS 7.0.14\n0 TRLR\n", text);
        Assert.Empty(diagnostics);
    }

    [Fact]
    public void CharacterSetNamesTheOutputEncoding()
    {
        const string Input = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR ANSEL\n2 VERS 1.0\n0 TRLR\n";

        var utf8 = GedcomDocumentWriter.WriteToString(Read(Input), Lf, out var utf8Result);
        Assert.Equal("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n0 TRLR\n", utf8);
        Assert.Equal("HEAD.CHAR", Single(utf8Result.Diagnostics, GedcomDiagnosticCode.HeaderValueRewritten).TagPath);

        var utf16 = GedcomDocumentWriter.WriteToString(
            Read(Input), new GedcomWriteOptions { LineEnding = GedcomLineEnding.Lf, Encoding = GedcomOutputEncoding.Utf16 }, out var utf16Result);
        Assert.Contains("\n1 CHAR UNICODE\n0 TRLR\n", utf16, StringComparison.Ordinal);
        Assert.DoesNotContain("VERS 1.0", utf16, StringComparison.Ordinal);
        Assert.Equal("HEAD.CHAR", Single(utf16Result.Diagnostics, GedcomDiagnosticCode.HeaderValueRewritten).TagPath);
    }

    [Fact]
    public void CharacterSetIsKeptWithItsVersionWhenUnchanged()
    {
        var (text, diagnostics, _) = WriteAndReread(Read("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n2 VERS 2.0\n0 TRLR\n"));

        Assert.Contains("1 CHAR UTF-8\n2 VERS 2.0\n", text, StringComparison.Ordinal);
        Assert.Empty(diagnostics);
    }

    [Fact]
    public void CharacterSetIn70RaisesNotWrittenInVersion()
    {
        var document = Read("0 HEAD\n1 GEDC\n2 VERS 7.0\n0 TRLR\n");
        document.Header.CharacterSet = "UTF-8";

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain("CHAR", text, StringComparison.Ordinal);
        Assert.Equal("HEAD.CHAR", Single(result.Diagnostics, GedcomDiagnosticCode.NotWrittenInVersion).TagPath);
    }

    [Fact]
    public void SchemaDeclaresUndeclaredExtensionUris()
    {
        var document = Read("0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SCHMA\n2 TAG _A https://example.com/a\n0 TRLR\n");
        document.Individuals.Add(new Individual { Xref = "@I1@" });
        document.Individuals[0].Extensions.Add(
            new GedcomExtension { Structure = new GedcomStructure { Tag = "_X", Value = "v", ExtensionUri = "https://example.com/x" } });
        document.Individuals[0].Extensions.Add(
            new GedcomExtension { Structure = new GedcomStructure { Tag = "_X", Value = "w", ExtensionUri = "https://example.com/other" } });
        document.Individuals[0].Extensions.Add(
            new GedcomExtension { Structure = new GedcomStructure { Tag = "_A", Value = "w", ExtensionUri = "https://example.com/a" } });

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out _);

        Assert.StartsWith(
            "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SCHMA\n2 TAG _A https://example.com/a\n2 TAG _X https://example.com/x\n0 @I1@ INDI\n", text, StringComparison.Ordinal);
        var reread = Read(text);
        Assert.Equal(2, reread.Header.Schema.Count);
        Assert.Equal("https://example.com/x", reread.Individuals[0].Extensions[0].Structure.ExtensionUri);
    }

    [Fact]
    public void SchemaIsWrittenWhenOnlyUndeclaredUrisExist()
    {
        var document = new GedcomDocument { SourceVersion = GedcomSpecVersion.Gedcom70 };
        document.Individuals.Add(new Individual { Xref = "@I1@" });
        document.Individuals[0].Extensions.Add(
            new GedcomExtension { Structure = new GedcomStructure { Tag = "_X", ExtensionUri = "https://example.com/x" } });

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out _);

        Assert.StartsWith("0 HEAD\n1 GEDC\n2 VERS 7.0\n1 SCHMA\n2 TAG _X https://example.com/x\n0 @I1@ INDI\n1 _X\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public void SchemaIsNotWrittenIn551()
    {
        var document = Read("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n0 TRLR\n");
        document.Header.Schema.Add(new SchemaTag("_X", "https://example.com/x"));

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain("SCHMA", text, StringComparison.Ordinal);
        Assert.Equal("HEAD.SCHMA", Single(result.Diagnostics, GedcomDiagnosticCode.NotWrittenInVersion).TagPath);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    public void CodeBuiltDocumentReadsBackWithoutErrors(GedcomSpecVersion version)
    {
        var document = new GedcomDocument { SourceVersion = version };
        document.Header.Language = "English";
        document.Header.TransmissionDate = new GedcomDate("1 JAN 2000") { Time = new GedcomTime("01:02:03") };
        document.Submitters.Add(new SubmitterRecord { Xref = "@U1@", Name = "Sub" });
        document.Header.SubmitterXref = "@U1@";
        document.Repositories.Add(new RepositoryRecord { Xref = "@R1@", Name = "Repo" });
        document.Individuals.Add(new Individual { Xref = "@I1@" });
        document.SharedNotes.Add(new SharedNoteRecord { Xref = "@N1@", Text = "note" });

        var (text, _, reread) = WriteAndReread(document);

        var expectedStart = version == GedcomSpecVersion.Gedcom70
            ? "0 HEAD\n1 GEDC\n2 VERS 7.0\n1 DATE 1 JAN 2000\n2 TIME 01:02:03\n1 SUBM @U1@\n1 LANG English\n0 "
            : "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 DATE 1 JAN 2000\n2 TIME 01:02:03\n1 SUBM @U1@\n1 CHAR UTF-8\n1 LANG English\n0 ";
        Assert.StartsWith(expectedStart, text, StringComparison.Ordinal);
        Assert.EndsWith("\n0 TRLR\n", text, StringComparison.Ordinal);
        var tags = text.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Where(line => line.StartsWith("0 ", StringComparison.Ordinal))
            .Select(line => line.Split(' ') is var parts && parts[1].StartsWith('@') ? parts[2] : parts[1])
            .ToList();
        Assert.Equal(
            version == GedcomSpecVersion.Gedcom70
                ? ["HEAD", "INDI", "REPO", "SNOTE", "SUBM", "TRLR"]
                : ["HEAD", "INDI", "REPO", "SUBM", "NOTE", "TRLR"],
            tags);
        Assert.DoesNotContain(reread.Diagnostics, d => d.Severity == GedcomDiagnosticSeverity.Error);
        Assert.Equal(version, reread.SourceVersion);
        Assert.Equal("@U1@", reread.Header.SubmitterXref);
        Assert.Equal("01:02:03", reread.Header.TransmissionDate?.Time?.Raw);
    }

    [Fact]
    public void CharacterSetVersionWithoutCharacterSetIsReportedIn70()
    {
        var document = Read("0 HEAD\n1 GEDC\n2 VERS 7.0\n0 TRLR\n");
        document.Header.CharacterSetVersion = "1.0";

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain("CHAR", text, StringComparison.Ordinal);
        Assert.Equal("HEAD.CHAR", Single(result.Diagnostics, GedcomDiagnosticCode.NotWrittenInVersion).TagPath);
    }

    [Fact]
    public void PlaceWithoutFormIsNotWrittenBack()
    {
        // The model holds only PlaceForm, so a bare "1 PLAC" has no trace and cannot be written back.
        var document = Read("0 HEAD\n1 GEDC\n2 VERS 7.0\n1 PLAC\n0 TRLR\n");
        Assert.Null(document.Header.PlaceForm);

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out _);

        Assert.Equal("0 HEAD\n1 GEDC\n2 VERS 7.0\n0 TRLR\n", text);
    }
}
