using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Tests.Writing;
using Gedcom.Vector.Writing;
using Xunit;

namespace Gedcom.Vector.Tests;

/// <summary>Behaviours that version 1.x fixed or pinned, checked through the public 2.0 adapter and writer.</summary>
public class OneDotXRegressionTests
{
    private static readonly GedcomWriteOptions Lf = new() { LineEnding = GedcomLineEnding.Lf };

    private static GedcomDocument Parse(string body) => new GedcomImportAdapter().Parse(GedcomTestData.ToStream(body));

    // Fixed in 1.2.1: birth and death were missing from the events.
    [Fact]
    public void BirthAndDeathAreEventsAndAreWrittenOnce()
    {
        const string body =
            "0 @I1@ INDI\n1 NAME John /Doe/\n1 BIRT\n2 DATE 1 JAN 1900\n2 PLAC New York, USA\n"
            + "1 DEAT\n2 DATE 15 DEC 1980\n2 PLAC Boston, USA\n";
        var document = Parse(body);

        Assert.Equal(
            [(IndividualEventKind.Birth, "1 JAN 1900", "New York, USA"), (IndividualEventKind.Death, "15 DEC 1980", "Boston, USA")],
            Assert.Single(document.Individuals).Events.Select(e => (e.Kind, e.Detail.Date?.Raw, e.Detail.Place?.Name)));
        Assert.Empty(document.Diagnostics);
        Assert.EndsWith("\n" + body + "0 TRLR\n", new GedcomExportWriter().WriteToString(document, Lf), StringComparison.Ordinal);
    }

    // Fixed in 1.2.1: BAPM was not read.
    [Fact]
    public void BapmMapsToABaptismEvent()
    {
        var document = Parse("0 @I1@ INDI\n1 BAPM\n2 DATE 10 JAN 1900\n2 PLAC Brooklyn, NY\n");

        var baptism = Assert.Single(Assert.Single(document.Individuals).Events);
        Assert.Equal(IndividualEventKind.Baptism, baptism.Kind);
        Assert.Equal("10 JAN 1900", baptism.Detail.Date?.Raw);
        Assert.Equal("Brooklyn, NY", baptism.Detail.Place?.Name);
        Assert.Contains("\n1 BAPM\n2 DATE 10 JAN 1900\n2 PLAC Brooklyn, NY\n", new GedcomExportWriter().WriteToString(document, Lf), StringComparison.Ordinal);
    }

    // Technical debt items 3 and 4 of 1.x: submitter and vendor records were lost.
    [Fact]
    public void SubmitterAndVendorRecordsRoundTrip()
    {
        const string body =
            "0 @SUBM1@ SUBM\n1 NAME Jane Submitter\n1 ADDR 123 Main St\n0 @I1@ INDI\n1 NAME John /Doe/\n"
            + "0 _CUSTOM Custom Vendor Record\n1 DATA Extra Information\n";
        var document = Parse(body);

        Assert.Equal("Jane Submitter", Assert.Single(document.Submitters).Name);
        var custom = Assert.Single(document.ExtensionRecords).Structure;
        Assert.Equal(("_CUSTOM", "Custom Vendor Record"), (custom.Tag, custom.Value));
        Assert.Equal("Extra Information", Assert.Single(custom.Children).Value);
        Assert.EndsWith("\n" + body + "0 TRLR\n", new GedcomExportWriter().WriteToString(document, Lf), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, false, false)]
    [InlineData(null, true, false)]
    [InlineData("UTF-8", false, false)]
    [InlineData("ANSI", false, true)]
    [InlineData("MACINTOSH", false, true)]
    public void OnlyANonUtf8SevenFileReportsItsEncoding(string? charset, bool byteOrderMark, bool reported)
    {
        var text = "0 HEAD\n1 GEDC\n2 VERS 7.0.0\n" + (charset is null ? "" : "1 CHAR " + charset + "\n")
            + "0 @I1@ INDI\n1 NAME Zo\u00EB /Baker/\n0 TRLR\n";
        var bytes = (reported ? Encoding.Latin1 : new UTF8Encoding(false)).GetBytes(text);

        var document = new GedcomImportAdapter().Parse(new MemoryStream(byteOrderMark ? [0xEF, 0xBB, 0xBF, .. bytes] : bytes));

        Assert.Equal(GedcomSpecVersion.Gedcom70, document.SourceVersion);
        Assert.Single(document.Individuals);
        Assert.Equal(reported, document.Diagnostics.Any(d => d.Code == GedcomDiagnosticCode.NonUtf8Encoding));
        Assert.Equal(reported, document.Diagnostics.Any(d => d.Severity == GedcomDiagnosticSeverity.Error));
    }

    [Fact]
    public void ContinuationsFoldIntoPlacesAndNames()
    {
        var document = Parse(
            "0 @I1@ INDI\n1 NAME Alexander\n2 CONC  /The Great/\n1 BIRT\n2 PLAC BirthCity\n3 CONC  Extended\n1 DEAT\n2 PLAC DeathCity\n3 CONC  Extended\n"
            + "0 @F1@ FAM\n1 HUSB @I1@\n1 MARR\n2 PLAC MarriageCity\n3 CONC  Extended\n");

        var individual = Assert.Single(document.Individuals);
        Assert.Equal(("Alexander", "The Great"), (individual.Names[0].GivenName, individual.Names[0].Surname));
        Assert.Equal(["BirthCity Extended", "DeathCity Extended"], individual.Events.Select(e => e.Detail.Place?.Name));
        Assert.Equal("MarriageCity Extended", Assert.Single(Assert.Single(document.Families).Events).Detail.Place?.Name);
    }

    [Theory]
    [InlineData("ansel-551.ged", GedcomSpecVersion.Gedcom551, 4)]
    [InlineData("ansi-551.ged", GedcomSpecVersion.Gedcom551, 4)]
    [InlineData("utf16le-551.ged", GedcomSpecVersion.Gedcom551, 4)]
    [InlineData("utf8bom-551.ged", GedcomSpecVersion.Gedcom551, 3)]
    [InlineData("utf8-70.ged", GedcomSpecVersion.Gedcom70, 3)]
    public void SmokeFilesHaveTheExpectedSummary(string fileName, GedcomSpecVersion version, int individuals)
    {
        using var stream = File.OpenRead(CorpusPaths.SmokeFile(fileName));

        var document = new GedcomImportAdapter().Parse(stream);

        Assert.Equal((version, individuals, 1), (document.SourceVersion, document.Individuals.Count, document.Families.Count));
        Assert.DoesNotContain(document.Diagnostics, d => d.Severity == GedcomDiagnosticSeverity.Error);
    }

    // 1.x added an error when it found no records. The release notes give the replacement check below.
    [Theory]
    [InlineData("")]
    [InlineData("<!DOCTYPE html>\n<html><body>Hello</body></html>\n")]
    [InlineData("Just some text.\n")]
    [InlineData("id,name\n1,Example\n")]
    public void InputThatIsNotGedcomHasNoErrorsAndNoRecords(string content)
    {
        var document = new GedcomImportAdapter().Parse(GedcomTestData.RawToStream(content));

        Assert.DoesNotContain(document.Diagnostics, d => d.Severity == GedcomDiagnosticSeverity.Error);
        Assert.Contains(document.Diagnostics, d => d.Severity == GedcomDiagnosticSeverity.Warning);
        bool rejected = document.Diagnostics.Any(d => d.Severity == GedcomDiagnosticSeverity.Error)
            || (document.Individuals.Count == 0 && document.Families.Count == 0 && document.Multimedia.Count == 0);
        Assert.True(rejected);
    }

    // 1.x kept the last name and birth; the first is the preferred one.
    [Fact]
    public void TheFirstOfSeveralNamesAndBirthsComesFirst()
    {
        var individual = Assert.Single(Parse(
            "0 @I1@ INDI\n1 NAME Ann /Lee/\n1 NAME Ann /Married/\n1 BIRT\n2 DATE 1900\n1 BIRT\n2 DATE 1901\n").Individuals);

        Assert.Equal(["Lee", "Married"], individual.Names.Select(name => name.Surname));
        Assert.Equal("1900", individual.Events.FirstOrDefault(e => e.Kind == IndividualEventKind.Birth)?.Detail.Date?.Raw);
    }

    // BAP is in neither specification. 1.x read it as a baptism; 2.0 keeps it as an extension.
    [Fact]
    public void BapIsKeptAsAnExtension()
    {
        const string body = "0 @I1@ INDI\n1 BAP\n2 DATE 12 JAN 1905\n";

        foreach (var document in ParseAndReread(body, body))
        {
            var individual = Assert.Single(document.Individuals);
            Assert.Empty(individual.Events);
            var bap = Assert.Single(individual.Extensions).Structure;
            Assert.Equal("BAP", bap.Tag);
            Assert.Equal(("DATE", "12 JAN 1905"), (bap.Children[0].Tag, bap.Children[0].Value));
            AssertDiagnostics(document, (GedcomDiagnosticCode.UnmodelledStandardTag, GedcomDiagnosticSeverity.Info, "INDI.BAP"));
        }
    }

    // GEDCOM 5.5 and the 1.x writer put TITL and FORM beside FILE; 5.5.1 puts them under it, and so does the 2.0 writer.
    [Fact]
    public void MediaTitleAndFormBesideTheFileAreReadAsTheFilesOwn()
    {
        const string body = "0 @M1@ OBJE\n1 TITL Photo\n2 CONC graph\n1 FILE photo.jpg\n1 FORM JPG\n";

        var documents = ParseAndReread(body, "0 @M1@ OBJE\n1 FILE photo.jpg\n2 FORM JPG\n2 TITL Photograph\n");
        foreach (var document in documents)
        {
            var media = Assert.Single(document.Multimedia);
            var file = Assert.Single(media.Files);
            Assert.Equal(("photo.jpg", "Photograph", "JPG"), (file.Path, file.Title, file.Format));
            Assert.Empty(media.Extensions);
        }

        AssertDiagnostics(
            documents[0],
            (GedcomDiagnosticCode.MisplacedMediaValue, GedcomDiagnosticSeverity.Info, "OBJE.TITL"),
            (GedcomDiagnosticCode.MisplacedMediaValue, GedcomDiagnosticSeverity.Info, "OBJE.FORM"));
        Assert.Empty(documents[1].Diagnostics);
    }

    // A continuation belongs one level below its line. 1.x joined one at the same level to the line before it ("Boston, USA");
    // 2.0 follows the levels, so the text joins the parent's value.
    [Fact]
    public void AContinuationAtTheLevelOfItsLineJoinsTheParent()
    {
        var invalidPayload = (GedcomDiagnosticCode.InvalidPayload, GedcomDiagnosticSeverity.Warning, "FAM.MARR");
        var documents = ParseAndReread("0 @F1@ FAM\n1 MARR\n2 PLAC Boston\n2 CONC , USA\n", "0 @F1@ FAM\n1 MARR , USA\n2 PLAC Boston\n");

        foreach (var document in documents)
        {
            var marriage = Assert.Single(Assert.Single(document.Families).Events);
            Assert.Equal(("Boston", ", USA"), (marriage.Detail.Place?.Name, marriage.Value));
        }

        AssertDiagnostics(documents[0], (GedcomDiagnosticCode.ContinuationAfterChildren, GedcomDiagnosticSeverity.Info, "FAM.MARR.CONC"), invalidPayload);
        AssertDiagnostics(documents[1], invalidPayload);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    public void MediaLinksOfACodeBuiltTreeAreWrittenOnBothOwners(GedcomSpecVersion version)
    {
        var document = TreeDocuments.Create(["@I1@"], TreeDocuments.NewFamily("@F1@", "@I1@", null));
        document.SourceVersion = version;
        document.Multimedia.Add(new MultimediaRecord { Xref = "@M1@" });
        document.Multimedia[0].Files.Add(new MultimediaFile { Path = "photo.jpg", Format = "image/jpeg" });
        document.Individuals[0].Media.Add(new MultimediaLink { MultimediaXref = "@M1@" });
        document.Families[0].Media.Add(new MultimediaLink { MultimediaXref = "@M1@" });

        var text = new GedcomExportWriter().WriteToString(document, Lf);

        Assert.Contains("\n0 @I1@ INDI\n1 FAMS @F1@\n1 OBJE @M1@\n", text, StringComparison.Ordinal);
        Assert.Contains("\n0 @F1@ FAM\n1 HUSB @I1@\n1 OBJE @M1@\n", text, StringComparison.Ordinal);
        Assert.Contains("\n0 @M1@ OBJE\n1 FILE photo.jpg\n2 FORM image/jpeg\n", text, StringComparison.Ordinal);
    }

    // The document, and the document read back from its own output, whose body must be writtenBody.
    private static GedcomDocument[] ParseAndReread(string body, string writtenBody)
    {
        var document = Parse(body);
        var text = new GedcomExportWriter().WriteToString(document, Lf);
        Assert.EndsWith("\n1 CHAR UTF-8\n" + writtenBody + "0 TRLR\n", text, StringComparison.Ordinal);
        var reread = new GedcomImportAdapter().Parse(GedcomTestData.RawToStream(text));
        Assert.Empty(GedcomDocumentComparer.Compare(document, reread));
        return [document, reread];
    }

    private static void AssertDiagnostics(GedcomDocument document, params (GedcomDiagnosticCode Code, GedcomDiagnosticSeverity Severity, string TagPath)[] expected) =>
        Assert.Equal(expected, document.Diagnostics.Select(d => (d.Code, d.Severity, d.TagPath!)));
}
