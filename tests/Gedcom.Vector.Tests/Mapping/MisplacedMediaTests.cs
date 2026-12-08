using System.IO.Compression;
using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Gedzip;
using Gedcom.Vector.Model;
using Gedcom.Vector.Tests.Conversion;
using Xunit;

namespace Gedcom.Vector.Tests.Mapping;

/// <summary>
/// <c>FORM</c> and <c>TITL</c> beside the one <c>FILE</c> of an <c>OBJE</c>, as GEDCOM 5.5 and the 1.x writer wrote them
/// (Plan 6b, Ruling 3). Every read here also proves the model accounting.
/// </summary>
public class MisplacedMediaTests
{
    private const GedcomSpecVersion V551 = GedcomSpecVersion.Gedcom551;
    private const GedcomSpecVersion V70 = GedcomSpecVersion.Gedcom70;
    private const GedcomDiagnosticCode Misplaced = GedcomDiagnosticCode.MisplacedMediaValue;
    private const GedcomDiagnosticCode Unmodelled = GedcomDiagnosticCode.UnmodelledStandardTag;

    [Theory]
    [InlineData(V551, "1 FORM jpg\n1 TITL Photo\n1 FILE a.jpg\n", 1, 2)]
    [InlineData(V70, "1 FORM jpg\n1 TITL Photo\n1 FILE a.jpg\n", 1, 2)]
    [InlineData(V551, "1 FILE a.jpg\n1 FORM jpg\n1 TITL Photo\n", 2, 3)]
    [InlineData(V70, "1 FILE a.jpg\n1 FORM jpg\n1 TITL Photo\n", 2, 3)]
    public void MediaRecordWrittenByOneDotXKeepsTitleAndFormat(GedcomSpecVersion version, string children, int formLine, int titleLine)
    {
        var document = MappingTestReader.Read("0 @M1@ OBJE\n" + children, version).Document;

        var media = Assert.Single(document.Multimedia);
        var file = Assert.Single(media.Files);
        var format = version == V70 ? "image/jpeg" : "jpg";
        Assert.Equal(("a.jpg", format, "Photo"), (file.Path, file.Format, file.Title));
        Assert.Empty(media.Extensions);
        Assert.Empty(file.Extensions);
        var record = MappingTestReader.HeaderLines(version) + 1;
        Assert.Equal(
            [(Misplaced, record + formLine, "@M1@", "OBJE.FORM"), (Misplaced, record + titleLine, "@M1@", "OBJE.TITL")],
            document.Diagnostics.Select(d => (d.Code, d.Line ?? 0, d.RecordXref!, d.TagPath!)));
        Assert.All(document.Diagnostics, d => Assert.Equal(GedcomDiagnosticSeverity.Info, d.Severity));

        var text = ConversionTestHelper.Write(document, version, out _);
        Assert.Contains("0 @M1@ OBJE\n1 FILE a.jpg\n2 FORM " + format + "\n2 TITL Photo\n0 TRLR\n", text, StringComparison.Ordinal);
        Assert.Empty(ConversionTestHelper.Read(text).Diagnostics);
    }

    [Theory]
    [InlineData("", "2 FORM jpg\n2 FILE a.jpg\n2 TITL Photo\n")]
    [InlineData("", "2 TITL Photo\n2 FILE a.jpg\n2 FORM jpg\n")]
    [InlineData(" @M1@", "2 FORM jpg\n2 FILE a.jpg\n2 TITL Photo\n")]
    public void EmbeddedLinkTakesItsSiblingFormat(string payload, string children)
    {
        var document = MappingTestReader.Read("0 @I1@ INDI\n1 OBJE" + payload + "\n" + children + "0 @M1@ OBJE\n1 FILE b.jpg\n", V551).Document;

        var link = Assert.Single(Assert.Single(document.Individuals).Media);
        var file = Assert.Single(link.Embedded!.Files);
        Assert.Equal(("jpg", null, "Photo"), (file.Format, file.Title, link.Embedded.Title));
        Assert.Empty(link.Extensions);
        Assert.Equal((Misplaced, "INDI.OBJE.FORM"), Assert.Single(document.Diagnostics.Select(d => (d.Code, d.TagPath!))));
    }

    // Several files, no file, a file that is itself kept, and a repeated sibling: nothing is guessed.
    [Theory]
    [InlineData("1 FORM jpg\n1 TITL Photo\n1 FILE a.jpg\n1 FILE b.jpg\n", "FORM TITL")]
    [InlineData("1 FORM jpg\n1 _X x\n1 TITL Photo\n", "FORM _X TITL")]
    [InlineData("1 FORM jpg\n1 TITL Photo\n1 FILE a.jpg\n2 FORM png\n2 TITL Own\n", "FORM TITL")]
    [InlineData("1 FORM jpg\n1 TITL Photo\n1 FILE a.jpg\n2 FORM\n2 TITL\n", "FORM TITL")]
    [InlineData("1 TITL One\n1 FILE a.jpg\n1 TITL Two\n", "TITL TITL")]
    [InlineData("1 FORM jpg\n1 FORM png\n1 FILE a.jpg\n1 FORM gif\n", "FORM FORM FORM")]
    [InlineData("1 FORM @M1@\n1 TITL @M1@\n1 FILE a.jpg\n", "FORM TITL")]
    [InlineData("1 FORM jpg\n1 FILE a.jpg\n1 FILE @M1@\n", "FORM FILE")]
    [InlineData("1 FORM jpg\n1 FILE @M1@\n", "FORM FILE")]
    [InlineData("1 FORM jpg\n1 @X1@ FILE a.jpg\n", "FORM FILE")]
    [InlineData("1 @X1@ FORM jpg\n1 FILE a.jpg\n", "FORM")]
    public void SiblingIsKeptWhenAFileHasItsOwnValueOrThereAreSeveralFiles(string children, string kept)
    {
        foreach (var version in new[] { V551, V70 })
        {
            var document = MappingTestReader.Read("0 @M1@ OBJE\n" + children, version).Document;

            Assert.Equal(kept, string.Join(' ', Assert.Single(document.Multimedia).Extensions.Select(e => e.Structure.Tag)));
            Assert.DoesNotContain(document.Diagnostics, d => d.Code == Misplaced);
            Assert.Equal(
                kept.Split(' ').Count(tag => tag is "FORM" or "TITL"),
                document.Diagnostics.Count(d => d.Code == Unmodelled));
        }
    }

    [Fact]
    public void EmbeddedSiblingIsKeptWhenThereAreSeveralFiles()
    {
        var document = MappingTestReader.Read("0 @I1@ INDI\n1 OBJE\n2 FORM jpg\n2 FILE a.jpg\n2 FILE b.jpg\n", V551).Document;

        var link = Assert.Single(Assert.Single(document.Individuals).Media);
        Assert.All(link.Embedded!.Files, file => Assert.Null(file.Format));
        Assert.Equal("FORM", Assert.Single(link.Extensions).Structure.Tag);
        Assert.Equal(Unmodelled, Assert.Single(document.Diagnostics).Code);
    }

    [Theory]
    [InlineData("1 FORM jpg\n1 TITL Photo\n1 FILE a.jpg\n2 FORM png\n", "png", "Photo", "FORM")]
    [InlineData("1 FORM jpg\n1 TITL Photo\n1 FILE a.jpg\n2 TITL Own\n", "jpg", "Own", "TITL")]
    [InlineData("1 FORM jpg\n1 TITL One\n1 TITL Two\n1 FILE a.jpg\n", "jpg", null, "TITL TITL")]
    public void FormatAndTitleAreJudgedSeparately(string children, string format, string? title, string kept)
    {
        var document = MappingTestReader.Read("0 @M1@ OBJE\n" + children, V551).Document;

        var media = Assert.Single(document.Multimedia);
        Assert.Equal((format, title), (media.Files[0].Format, media.Files[0].Title));
        Assert.Equal(kept, string.Join(' ', media.Extensions.Select(e => e.Structure.Tag)));
        Assert.Single(document.Diagnostics, d => d.Code == Misplaced);
    }

    [Theory]
    [InlineData(V551, "1 FORM jpg\n2 TYPE photo\n", true)]
    [InlineData(V551, "1 FORM jpg\n2 MEDI photo\n", true)]
    [InlineData(V70, "1 FORM jpg\n2 MEDI PHOTO\n3 PHRASE print\n", true)]
    [InlineData(V70, "1 FORM jpg\n2 TYPE photo\n", false)]
    [InlineData(V551, "1 FORM jpg\n2 TYPE photo\n2 MEDI photo\n", false)]
    [InlineData(V551, "1 FORM jpg\n2 _X x\n", false)]
    [InlineData(V551, "1 TITL Photo\n2 _X x\n", false)]
    public void MisplacedFormatWithSubstructuresKeepsThem(GedcomSpecVersion version, string sibling, bool moved)
    {
        var document = MappingTestReader.Read("0 @M1@ OBJE\n" + sibling + "1 FILE a.jpg\n", version).Document;

        var media = Assert.Single(document.Multimedia);
        var file = Assert.Single(media.Files);
        Assert.Equal(moved ? Misplaced : Unmodelled, Assert.Single(document.Diagnostics).Code);
        if (moved)
        {
            Assert.Equal((version == V70 ? "image/jpeg" : "jpg", Medium.Photo, version == V70 ? "print" : null), (file.Format, file.Medium?.Known, file.MediumPhrase));
            Assert.Empty(media.Extensions);
        }
        else
        {
            Assert.Equal((null, null, null), (file.Format, file.Medium, file.Title));
            Assert.Contains(sibling, ConversionTestHelper.Write(document, version, out _), StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("0 @I1@ INDI\n1 OBJE @O1@\n0 @O1@ OBJE\n1 FORM jpg\n1 TITL Photo\n1 FILE a.jpg\n")]
    [InlineData("0 @I1@ INDI\n1 OBJE\n2 FORM jpg\n2 FILE a.jpg\n2 TITL Photo\n")]
    public void ConvertedMediaHasItsRequiredFormat(string body)
    {
        var source = MappingTestReader.Read(body, V551).Document;

        AssertConverted(GedcomVersionConverter.Convert(source, V70));
    }

    // A document that still holds the siblings as extensions (built in code) converts as its own text would read.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ConverterReadsMisplacedExtensionsAsTheReaderDoes(bool embedded)
    {
        var source = MappingTestReader.Read(
            embedded ? "0 @I1@ INDI\n1 OBJE\n2 FILE a.jpg\n2 TITL Photo\n" : "0 @I1@ INDI\n1 OBJE @O1@\n0 @O1@ OBJE\n1 FILE a.jpg\n",
            V551).Document;
        var form = new GedcomStructure { Tag = "FORM", Value = "jpg" };
        var title = new GedcomStructure { Tag = "TITL", Value = "Photo" };
        GedcomElement owner = embedded ? source.Individuals[0].Media[0] : source.Multimedia[0];
        owner.Extensions.Add(new GedcomExtension { Structure = form });
        if (!embedded)
        {
            owner.Extensions.Add(new GedcomExtension { Structure = title });
        }

        var result = GedcomVersionConverter.Convert(source, V70);

        AssertConverted(result);
        Assert.Equal(
            embedded ? ["INDI.OBJE.FORM"] : ["OBJE.FORM", "OBJE.TITL"],
            result.Report.Diagnostics.Where(d => d.Code == Misplaced).Select(d => d.TagPath!));

        // The caller's structures are as they were, so converting again gives the same.
        Assert.Contains(form, owner.Extensions.Select(e => e.Structure));
        Assert.Equal(("FORM", "jpg"), (form.Tag, form.Value));
        AssertConverted(GedcomVersionConverter.Convert(source, V70));
        var copy = GedcomVersionConverter.Convert(source, V551);
        Assert.Contains(copy.Report.Diagnostics, d => d.Code == Misplaced);
        Assert.Contains("FILE a.jpg\n" + (embedded ? "3" : "2") + " FORM jpg\n", ConversionTestHelper.Write(copy.Document, V551, out _), StringComparison.Ordinal);
    }

    // The file 1.3.2 put in a GEDZIP archive. Written again, its format is a 7.0 media type, and nothing is left to report.
    [Fact]
    public void SevenWrittenByOneDotXIsWrittenBackAsValidSeven()
    {
        var document = ConversionTestHelper.Read(
            "0 HEAD\n1 GEDC\n2 VERS 7.0.0\n1 CHAR UTF-8\n0 @I1@ INDI\n1 OBJE @M1@\n"
            + "0 @M1@ OBJE\n1 FORM jpg\n1 TITL Photo\n1 FILE a.jpg\n1 _LINK @I1@\n0 TRLR");
        const string expected = "0 @M1@ OBJE\n1 FILE a.jpg\n2 FORM image/jpeg\n2 TITL Photo\n1 _LINK @I1@\n0 TRLR\n";

        var written = ConversionTestHelper.Write(document, V70, out _);
        using var zip = new MemoryStream();
        GedzipAdapter.CreateGedzip(document, new GedcomExportWriter(), zip);
        using var archive = new ZipArchive(zip, ZipArchiveMode.Read);
        using var reader = new StreamReader(Assert.Single(archive.Entries).Open());
        var zipped = reader.ReadToEnd().ReplaceLineEndings("\n");

        foreach (var text in new[] { written, zipped })
        {
            Assert.EndsWith(expected, text, StringComparison.Ordinal);
            Assert.DoesNotContain(ConversionTestHelper.Read(text).Diagnostics, d => d.TagPath is { } path && path.StartsWith("OBJE", StringComparison.Ordinal));
        }
    }

    // The converter's mapping: an unknown word is kept in a private media type (in lower case, as media types ignore
    // case), and what is not one word stays as written.
    [Theory]
    [InlineData(" JPG", "image/jpeg")]
    [InlineData(" Mp4", "application/x-mp4")]
    [InlineData(" Image/JPEG", "Image/JPEG")]
    [InlineData(" two words", "two words")]
    [InlineData(" .jpg", ".jpg")]
    [InlineData("", "")]
    public void MisplacedFormatBecomesAMediaTypeInSeven(string payload, string format)
    {
        var document = MappingTestReader.Read("0 @M1@ OBJE\n1 FORM" + payload + "\n1 FILE a.jpg\n", V70).Document;

        Assert.Equal(format, Assert.Single(document.Multimedia).Files[0].Format);
        Assert.Equal(Misplaced, Assert.Single(document.Diagnostics).Code);
        var old = MappingTestReader.Read("0 @M1@ OBJE\n1 FORM" + payload + "\n1 FILE a.jpg\n", V551).Document;
        Assert.Equal(payload.TrimStart(), Assert.Single(old.Multimedia).Files[0].Format);
    }

    [Fact]
    public void FormatUnderTheFileStaysAsWrittenInSeven()
    {
        var document = MappingTestReader.Read("0 @M1@ OBJE\n1 FILE a.jpg\n2 FORM jpg\n", V70).Document;

        Assert.Equal("jpg", Assert.Single(document.Multimedia).Files[0].Format);
        Assert.Empty(document.Diagnostics);
    }

    // 5.5.1 has no PHRASE, so the reader keeps the FORM whole; 7.0 holds it, so it converts like a FORM under the file.
    [Theory]
    [InlineData("0 @O1@ OBJE\n1 FORM jpg\n2 MEDI photo\n3 PHRASE print\n1 FILE a.jpg\n", "OBJE")]
    [InlineData("0 @I1@ INDI\n1 OBJE\n2 FORM jpg\n3 MEDI photo\n4 PHRASE print\n2 FILE a.jpg\n", "INDI.OBJE")]
    public void FormatOnlyTheTargetHoldsIsMovedBeforeItIsConverted(string body, string path)
    {
        var source = MappingTestReader.Read(body, V551).Document;
        Assert.DoesNotContain(source.Diagnostics, d => d.Code == Misplaced);

        var result = GedcomVersionConverter.Convert(source, V70);

        Assert.Equal(
            [path + ".FILE.FORM.MEDI", path + ".FILE.FORM"],
            result.Report.Entries.Where(e => e.Code == GedcomDiagnosticCode.ValueRewritten).Select(e => e.TagPath));
        Assert.Equal((Misplaced, path + ".FORM"), Assert.Single(result.Report.Diagnostics.Select(d => (d.Code, d.TagPath!))));
        var text = ConversionTestHelper.Write(result.Document, V70, out _);
        Assert.Contains("0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM image/jpeg\n3 MEDI PHOTO\n4 PHRASE print\n0 TRLR\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\n2 FORM jpg", text, StringComparison.Ordinal);
        Assert.Empty(ConversionTestHelper.Read(text).Diagnostics);
    }

    // The other way: 7.0 has no FORM.TYPE, 5.5.1 does.
    [Fact]
    public void FormatOnlyFiveFiveOneHoldsIsMovedOnTheWayDown()
    {
        var source = MappingTestReader.Read("0 @O1@ OBJE\n1 FORM image/jpeg\n2 TYPE photo\n1 FILE a.jpg\n", V70).Document;

        var text = ConversionTestHelper.Write(GedcomVersionConverter.Convert(source, V551).Document, V551, out _);

        Assert.Contains("0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM jpg\n3 TYPE photo\n0 @U1@ SUBM\n", text, StringComparison.Ordinal);
    }

    private static void AssertConverted(ConversionResult result)
    {
        var text = ConversionTestHelper.Write(result.Document, V70, out _);
        Assert.Contains("0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM image/jpeg\n2 TITL Photo\n0 TRLR\n", text, StringComparison.Ordinal);
        Assert.Empty(ConversionTestHelper.Read(text).Diagnostics);
    }
}
