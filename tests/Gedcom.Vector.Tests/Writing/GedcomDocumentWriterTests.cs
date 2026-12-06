using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Writing;
using Xunit;

namespace Gedcom.Vector.Tests.Writing;

public class GedcomDocumentWriterTests
{
    private const string Secret = "PRIVATE-SENTINEL-93b2";

    private static readonly GedcomWriteOptions Lf = new() { LineEnding = GedcomLineEnding.Lf };

    private static string[] LevelZeroLines(string text) =>
        [.. text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Where(line => line.StartsWith("0 ", StringComparison.Ordinal))];

    // A document built in code has no header format, so every write of it raises the header's 4001s (Ruling 7).
    private static IEnumerable<GedcomDiagnostic> NotHeader(IReadOnlyList<GedcomDiagnostic> diagnostics) =>
        diagnostics.Where(d => d.Code != GedcomDiagnosticCode.HeaderValueRewritten);

    private static GedcomDocument Document(GedcomSpecVersion version) => new() { SourceVersion = version };

    // The tag of each level-0 line, past an xref if there is one.
    private static string[] LevelZeroTags(string text) =>
        [.. LevelZeroLines(text).Select(line => line.Split(' ') is var parts && parts[1].StartsWith('@') ? parts[2] : parts[1])];

    private static GedcomDocument Read(string text, bool mapModel = true)
    {
        using var stream = new MemoryStream(new UTF8Encoding(false).GetBytes(text));
        return GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = mapModel }).Document;
    }

    // Writes the document, re-reads the output and writes it again; asserts one HEAD first, one TRLR last and a stable
    // second write. Returns the first write and its diagnostics.
    private static (string Text, IReadOnlyList<GedcomDiagnostic> Diagnostics) WriteTwice(GedcomDocument document, bool mapModel = true)
    {
        var first = GedcomDocumentWriter.WriteToString(document, Lf, out var result);
        var second = GedcomDocumentWriter.WriteToString(Read(first, mapModel), Lf, out _);

        var tags = LevelZeroTags(first);
        Assert.Equal("HEAD", tags[0]);
        Assert.Equal("TRLR", tags[^1]);
        Assert.Equal(1, tags.Count(tag => tag == "HEAD"));
        Assert.Equal(1, tags.Count(tag => tag == "TRLR"));
        Assert.Equal(first, second);
        return (first, result.Diagnostics);
    }

    [Fact]
    public void TrailerWithSubstructureIsWrittenOnceAndLast()
    {
        var document = Read("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n0 TRLR\n1 _X y\n0 @I1@ INDI\n");
        document.Individuals.Add(new Individual { Xref = "@I2@" });

        var (text, _) = WriteTwice(document);

        Assert.EndsWith("\n0 @I1@ INDI\n0 @I2@ INDI\n0 TRLR\n1 _X y\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public void HeaderKeptAsExtensionRecordIsWrittenOnceAndFirst()
    {
        var document = Read("0 @H1@ HEAD\n1 GEDC\n2 VERS 5.5.1\n1 _Y z\n0 @I1@ INDI\n0 TRLR\n");
        Assert.Null(document.Header.SourceOrder);

        var (text, _) = WriteTwice(document);

        Assert.Equal("0 @H1@ HEAD\n1 GEDC\n2 VERS 5.5.1\n1 _Y z\n0 @I1@ INDI\n0 TRLR\n", text);
    }

    [Fact]
    public void RepeatedHeaderAndTrailerAreWrittenOnce()
    {
        var document = Read("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n0 @I1@ INDI\n0 HEAD\n1 _Z " + Secret + "\n0 TRLR\n0 TRLR\n1 _Q q\n");

        var (text, diagnostics) = WriteTwice(document);

        Assert.EndsWith("\n0 @I1@ INDI\n0 TRLR\n1 _Q q\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, text, StringComparison.Ordinal);
        var dropped = Assert.Single(diagnostics, d => d.Code == GedcomDiagnosticCode.RepeatedHeaderOrTrailer);
        Assert.Equal("HEAD", dropped.TagPath);
        Assert.DoesNotContain(Secret, dropped.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(diagnostics, d => d.Code == GedcomDiagnosticCode.NotWrittenInVersion);
    }

    [Fact]
    public void ARepeatedHeadOrTrailerHasItsOwnCode()
    {
        var document = Read("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n0 @I1@ INDI\n0 HEAD\n1 _Z " + Secret + "\n0 TRLR\n1 _Q q\n0 TRLR\n1 _R " + Secret + "\n");

        var (text, diagnostics) = WriteTwice(document);

        Assert.EndsWith("\n0 @I1@ INDI\n0 TRLR\n1 _Q q\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, text, StringComparison.Ordinal);
        var repeated = diagnostics.Where(d => d.Code == GedcomDiagnosticCode.RepeatedHeaderOrTrailer).ToList();
        Assert.Equal(["HEAD", "TRLR"], repeated.Select(d => d.TagPath).Order(StringComparer.Ordinal));
        Assert.All(repeated, d => Assert.Equal(GedcomDiagnosticSeverity.Warning, d.Severity));
        Assert.DoesNotContain(diagnostics, d => d.Code == GedcomDiagnosticCode.NotWrittenInVersion || d.ToString().Contains(Secret, StringComparison.Ordinal));
    }

    [Fact]
    public void APopulatedHeaderWinsOverAKeptHeadExtension()
    {
        var document = Document(GedcomSpecVersion.Gedcom70);
        document.Header.Copyright = "c";
        var kept = new GedcomStructure { Tag = "HEAD" };
        kept.Children.Add(new GedcomStructure { Tag = "_Z", Value = Secret });
        document.ExtensionRecords.Add(new ExtensionRecord { Structure = kept });

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.StartsWith("0 HEAD\n1 GEDC\n2 VERS 7.0\n1 COPR c\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, text, StringComparison.Ordinal);
        var dropped = Assert.Single(NotHeader(result.Diagnostics));
        Assert.Equal(GedcomDiagnosticCode.NotWrittenInVersion, dropped.Code);
        Assert.Equal("HEAD", dropped.TagPath);
    }

    [Fact]
    public void AnEmptyCodeBuiltHeaderGivesWayToAKeptHeadExtension()
    {
        var document = Document(GedcomSpecVersion.Gedcom70);
        var kept = new GedcomStructure { Tag = "HEAD" };
        kept.Children.Add(new GedcomStructure { Tag = "_Z", Value = "z" });
        document.ExtensionRecords.Add(new ExtensionRecord { Structure = kept });

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.Equal("0 HEAD\n1 _Z z\n0 TRLR\n", text);
        Assert.Empty(result.Diagnostics);
    }

    // IsPopulated compares every member with a new Header(); a member added to Header must be added there too.
    [Fact]
    public void IsPopulatedSeesEveryHeaderMember()
    {
        var members = typeof(Header).GetProperties().Select(p => p.Name).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(
            ["CharacterSet", "CharacterSetVersion", "Copyright", "Destination", "Extensions", "FileName", "Format", "Language", "Note", "PlaceForm",
                "Schema", "SourceOrder", "SourceSystem", "SubmissionXref", "SubmitterXref", "TransmissionDate"],
            members);

        Assert.False(GedcomDocumentWriter.IsPopulated(new Header()));
        Assert.False(GedcomDocumentWriter.IsPopulated(new Header { Schema = { }, Extensions = { } }));
        Header[] populated =
        [
            new() { CharacterSet = "" }, new() { CharacterSetVersion = "" }, new() { Copyright = "" }, new() { Destination = "" },
            new() { Extensions = { new GedcomExtension { Structure = new GedcomStructure { Tag = "_X" } } } }, new() { FileName = "" },
            new() { Format = new GedcomFormat() }, new() { Language = "" }, new() { Note = new NoteStructure() }, new() { PlaceForm = "" },
            new() { Schema = { new SchemaTag("_X", "https://example.com/x") } }, new() { SourceOrder = 0 }, new() { SourceSystem = new HeaderSource() },
            new() { SubmissionXref = "" }, new() { SubmitterXref = "" }, new() { TransmissionDate = new GedcomDate("") },
        ];
        Assert.All(populated, header => Assert.True(GedcomDocumentWriter.IsPopulated(header)));
    }

    [Fact]
    public void UnmappedDocumentRoundTripsExactly()
    {
        const string Text = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n0 @I1@ INDI\n1 NAME A /B/\n0 TRLR\n";

        var (text, _) = WriteTwice(Read(Text, mapModel: false), mapModel: false);

        Assert.Equal(Text, text);
    }

    [Fact]
    public void HeadFirstAndTrailerLast()
    {
        var document = Document(GedcomSpecVersion.Gedcom551);
        document.Header.SourceOrder = 2;
        document.ExtensionRecords.Add(new ExtensionRecord { Structure = new GedcomStructure { Tag = "_PLAC", Value = "x" }, SourceOrder = 0 });
        document.Families.Add(new Family { Xref = "@F1@", SourceOrder = 1 });
        document.Individuals.Add(new Individual { Xref = "@I1@", SourceOrder = 3 });
        document.Sources.Add(new SourceRecord { Xref = "@S1@" });

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.Equal(["0 HEAD", "0 _PLAC x", "0 @F1@ FAM", "0 @I1@ INDI", "0 @S1@ SOUR", "0 TRLR"], LevelZeroLines(text));
        Assert.StartsWith("0 HEAD\n", text, StringComparison.Ordinal);
        Assert.EndsWith("\n0 TRLR\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == GedcomDiagnosticCode.NotWrittenInVersion);
    }

    [Fact]
    public void CodeBuiltRecordsFollowInRuleOrder()
    {
        var document = Document(GedcomSpecVersion.Gedcom70);
        document.Submitters.Add(new SubmitterRecord { Xref = "@U1@" });
        document.Sources.Add(new SourceRecord { Xref = "@S1@" });
        document.SharedNotes.Add(new SharedNoteRecord { Xref = "@N1@", Text = "shared" });
        document.Repositories.Add(new RepositoryRecord { Xref = "@R1@" });
        document.Multimedia.Add(new MultimediaRecord { Xref = "@O1@" });
        document.Individuals.Add(new Individual { Xref = "@I1@" });
        document.Families.Add(new Family { Xref = "@F1@" });

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out _);

        Assert.Equal(
            ["0 HEAD", "0 @F1@ FAM", "0 @I1@ INDI", "0 @O1@ OBJE", "0 @R1@ REPO", "0 @N1@ SNOTE shared", "0 @S1@ SOUR", "0 @U1@ SUBM", "0 TRLR"],
            LevelZeroLines(text));
    }

    [Fact]
    public void SharedNoteRecordsUseTheVersionsTag()
    {
        var document = Document(GedcomSpecVersion.Gedcom551);
        document.SharedNotes.Add(new SharedNoteRecord { Xref = "@N1@", Text = "a\nb" });

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.Contains("\n0 @N1@ NOTE a\n1 CONT b\n", text, StringComparison.Ordinal);
        Assert.Empty(NotHeader(result.Diagnostics));
    }

    [Fact]
    public void SubmissionIn70RaisesNotWrittenInVersion()
    {
        var document = Document(GedcomSpecVersion.Gedcom70);
        document.Submission = new SubmissionRecord { Xref = "@B1@" };

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.DoesNotContain("SUBN", text, StringComparison.Ordinal);
        var diagnostic = Assert.Single(NotHeader(result.Diagnostics));
        Assert.Equal(GedcomDiagnosticCode.NotWrittenInVersion, diagnostic.Code);
        Assert.Equal("SUBN", diagnostic.TagPath);
    }

    [Fact]
    public void RecordWithoutXrefIsWrittenWithoutOne()
    {
        var document = Document(GedcomSpecVersion.Gedcom551);
        document.Individuals.Add(new Individual());

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out _);

        Assert.Contains("\n0 INDI\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public void DefaultsAreUtf8WithoutBomAndCrLf()
    {
        var document = Document(GedcomSpecVersion.Gedcom70);
        using var stream = new MemoryStream();

        GedcomDocumentWriter.Write(document, stream);

        var bytes = stream.ToArray();
        Assert.Equal((byte)'0', bytes[0]);
        Assert.Equal("0 HEAD\r\n", Encoding.UTF8.GetString(bytes)[..8]);
        Assert.EndsWith("0 TRLR\r\n", Encoding.UTF8.GetString(bytes), StringComparison.Ordinal);
    }

    [Fact]
    public void Utf16With70Throws()
    {
        var document = Document(GedcomSpecVersion.Gedcom70);
        using var stream = new MemoryStream();

        Assert.Throws<ArgumentException>(() =>
            GedcomDocumentWriter.Write(document, stream, new GedcomWriteOptions { Encoding = GedcomOutputEncoding.Utf16 }));
        Assert.Equal(0, stream.Length);
    }

    [Fact]
    public void Utf16Writes551WithBom()
    {
        var document = Document(GedcomSpecVersion.Gedcom551);
        document.Individuals.Add(new Individual { Xref = "@I1@" });
        var options = new GedcomWriteOptions { Encoding = GedcomOutputEncoding.Utf16 };
        using var stream = new MemoryStream();

        GedcomDocumentWriter.Write(document, stream, options);

        var bytes = stream.ToArray();
        Assert.Equal(0xFF, bytes[0]);
        Assert.Equal(0xFE, bytes[1]);
        Assert.Equal(GedcomDocumentWriter.WriteToString(document, options, out _), Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A551StreamMatchesTheStringAcrossManyChunks(bool utf16)
    {
        var encoding = utf16 ? GedcomOutputEncoding.Utf16 : GedcomOutputEncoding.Utf8;
        var document = Document(GedcomSpecVersion.Gedcom551);
        for (var i = 1; i <= 3000; i++)
        {
            var individual = new Individual { Xref = "@I" + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + "@" };
            individual.Extensions.Add(new GedcomExtension { Structure = new GedcomStructure { Tag = "_N", Value = "café 😀 " + i.ToString(System.Globalization.CultureInfo.InvariantCulture) } });
            document.Individuals.Add(individual);
        }

        var options = new GedcomWriteOptions { Encoding = encoding };
        using var stream = new MemoryStream();

        var result = GedcomDocumentWriter.Write(document, stream, options);

        var text = GedcomDocumentWriter.WriteToString(document, options, out var stringResult);
        Assert.True(text.Length > 10 * CharChunkPool.ChunkSize);
        var bytes = stream.ToArray();
        var decoded = encoding == GedcomOutputEncoding.Utf16 ? Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2) : Encoding.UTF8.GetString(bytes);
        Assert.Equal(text, decoded);
        Assert.Equal(stringResult.Diagnostics.Count, result.Diagnostics.Count);
    }

    [Fact]
    public void ExtensionPointerFlagOnTextRaises4003AndWritesText()
    {
        var document = Document(GedcomSpecVersion.Gedcom70);
        var individual = new Individual { Xref = "@I1@" };
        individual.Extensions.Add(new GedcomExtension { Structure = new GedcomStructure { Tag = "_X", Value = Secret, ValueIsPointer = true } });
        document.Individuals.Add(individual);

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.Contains("\n0 @I1@ INDI\n1 _X " + Secret + "\n", text, StringComparison.Ordinal);
        var diagnostic = Assert.Single(NotHeader(result.Diagnostics));
        Assert.Equal(GedcomDiagnosticCode.PointerFlagOnText, diagnostic.Code);
        Assert.Equal(GedcomDiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal("@I1@", diagnostic.RecordXref);
        Assert.Equal("INDI._X", diagnostic.TagPath);
        Assert.Null(diagnostic.Line);
        Assert.DoesNotContain(Secret, diagnostic.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void InvalidExtensionTagThrowsBeforeAnyByteIsWrittenIn70()
    {
        // 7.0 buffers the body for HEAD.SCHMA, so a throw leaves the stream untouched; 5.5.1 streams.
        var document = Document(GedcomSpecVersion.Gedcom70);
        var individual = new Individual { Xref = "@I1@" };
        individual.Extensions.Add(new GedcomExtension { Structure = new GedcomStructure { Tag = "_A B", Value = Secret } });
        document.Individuals.Add(individual);
        using var stream = new MemoryStream();

        var error = Assert.Throws<InvalidOperationException>(() => GedcomDocumentWriter.Write(document, stream));

        Assert.Equal(0, stream.Length);
        Assert.Contains("INDI", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void InvalidRecordXrefThrowsBeforeAnyByteIsWrittenIn70()
    {
        var document = Document(GedcomSpecVersion.Gedcom70);
        document.Individuals.Add(new Individual { Xref = "@I 1@" });
        using var stream = new MemoryStream();

        Assert.Throws<InvalidOperationException>(() => GedcomDocumentWriter.Write(document, stream));
        Assert.Equal(0, stream.Length);
    }

    [Fact]
    public void ExtensionRecordIsWrittenVerbatim()
    {
        var document = Document(GedcomSpecVersion.Gedcom551);
        var record = new GedcomStructure { Tag = "_PLAC", Xref = "@P1@", Value = "Here" };
        record.Children.Add(new GedcomStructure { Tag = "_X", Value = "@I1@", ValueIsPointer = true });
        document.ExtensionRecords.Add(new ExtensionRecord { Structure = record });

        var text = GedcomDocumentWriter.WriteToString(document, Lf, out var result);

        Assert.Contains("\n0 @P1@ _PLAC Here\n1 _X @I1@\n0 TRLR\n", text, StringComparison.Ordinal);
        Assert.Empty(NotHeader(result.Diagnostics));
    }

    [Fact]
    public void EverySmokeFileWritesWithHeadFirstAndTrailerLast()
    {
        foreach (var path in CorpusPaths.SmokeFiles())
        {
            using var input = File.OpenRead(path);
            var document = GedcomDocumentReader.Read(input).Document;

            var text = GedcomDocumentWriter.WriteToString(document, Lf, out _);

            var levelZero = LevelZeroLines(text);
            Assert.True(levelZero[0] == "0 HEAD", Path.GetFileName(path) + " does not start with HEAD.");
            Assert.True(levelZero[^1] == "0 TRLR", Path.GetFileName(path) + " does not end with TRLR.");
            Assert.True(levelZero.Count(line => line == "0 TRLR") == 1, Path.GetFileName(path) + " has more than one TRLR.");
        }
    }

    [Fact]
    public void WritingDoesNotChangeTheDocument()
    {
        var document = Document(GedcomSpecVersion.Gedcom551);

        GedcomDocumentWriter.WriteToString(document, Lf, out _);

        Assert.Null(document.IndividualsOrNull);
        Assert.Null(document.ExtensionRecordsOrNull);
        Assert.Null(document.DiagnosticsOrNull);
        Assert.Null(document.Header.ExtensionsOrNull);
    }
}
