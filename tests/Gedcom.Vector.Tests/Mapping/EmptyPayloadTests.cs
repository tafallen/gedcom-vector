using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Parsing.Mapping;
using Xunit;

namespace Gedcom.Vector.Tests.Mapping;

/// <summary>
/// A structure the spec gives no payload, and a substructure with an xref, cannot be held by the model: each is kept
/// whole as an extension, so its payload or xref is not lost.
/// </summary>
public class EmptyPayloadTests
{
    private static GedcomDocument Read(string body, GedcomSpecVersion version) => MappingTestReader.Read(body, version).Document;

    // The one diagnostic of an empty-payload structure that has a payload: InvalidPayload at its path, without the text.
    private static void AssertKeptWithInvalidPayload(GedcomDocument document, string path)
    {
        var diagnostic = Assert.Single(document.Diagnostics);
        Assert.Equal(GedcomDiagnosticCode.InvalidPayload, diagnostic.Code);
        Assert.Equal(path, diagnostic.TagPath);
        Assert.DoesNotContain("secret", diagnostic.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void ChangeDateWithAPayloadIsKeptWhole(GedcomSpecVersion version)
    {
        var document = Read("0 @I1@ INDI\n1 CHAN secret\n2 DATE 1 JAN 2000\n", version);

        var individual = Assert.Single(document.Individuals);
        Assert.Null(individual.Change);
        Assert.Equal("CHAN", Assert.Single(individual.Extensions).Structure.Tag);
        AssertKeptWithInvalidPayload(document, "INDI.CHAN");
    }

    [Fact]
    public void CreationDateWithAPayloadIsKeptWhole()
    {
        var document = Read("0 @I1@ INDI\n1 CREA secret\n2 DATE 1 JAN 2000\n", GedcomSpecVersion.Gedcom70);

        var individual = Assert.Single(document.Individuals);
        Assert.Null(individual.Creation);
        Assert.Equal("CREA", Assert.Single(individual.Extensions).Structure.Tag);
        AssertKeptWithInvalidPayload(document, "INDI.CREA");
    }

    [Fact]
    public void CropWithAPayloadIsKeptWhole()
    {
        var document = Read(
            "0 @I1@ INDI\n1 OBJE @O1@\n2 CROP secret\n3 TOP 1\n0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM image/jpeg\n",
            GedcomSpecVersion.Gedcom70);

        var link = Assert.Single(Assert.Single(document.Individuals).Media);
        Assert.Null(link.Crop);
        Assert.Equal("CROP", Assert.Single(link.Extensions).Structure.Tag);
        AssertKeptWithInvalidPayload(document, "INDI.OBJE.CROP");
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void CitationDataWithAPayloadIsKeptWhole(GedcomSpecVersion version)
    {
        var document = Read("0 @I1@ INDI\n1 SOUR @S1@\n2 DATA secret\n3 DATE 1900\n0 @S1@ SOUR\n1 TITL T\n", version);

        var citation = Assert.Single(Assert.Single(document.Individuals).Citations);
        Assert.Null(citation.Data);
        Assert.Equal("DATA", Assert.Single(citation.Extensions).Structure.Tag);
        AssertKeptWithInvalidPayload(document, "INDI.SOUR.DATA");
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void SourceRecordDataWithAPayloadIsKeptWhole(GedcomSpecVersion version)
    {
        var document = Read("0 @S1@ SOUR\n1 DATA secret\n2 AGNC A\n", version);

        var source = Assert.Single(document.Sources);
        Assert.Null(source.Data);
        Assert.Equal("DATA", Assert.Single(source.Extensions).Structure.Tag);
        AssertKeptWithInvalidPayload(document, "SOUR.DATA");
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void MapWithAPayloadIsKeptWhole(GedcomSpecVersion version)
    {
        var document = Read("0 @I1@ INDI\n1 BIRT\n2 PLAC Town\n3 MAP secret\n4 LATI N1\n4 LONG E1\n", version);

        var place = Assert.Single(Assert.Single(document.Individuals).Events).Detail.Place!;
        Assert.Null(place.Coordinates);
        Assert.Equal("MAP", Assert.Single(place.Extensions).Structure.Tag);
        AssertKeptWithInvalidPayload(document, "INDI.BIRT.PLAC.MAP");
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70, "FAM")]
    [InlineData(GedcomSpecVersion.Gedcom70, "INDI")]
    [InlineData(GedcomSpecVersion.Gedcom70, "OBJE")]
    [InlineData(GedcomSpecVersion.Gedcom70, "REPO")]
    [InlineData(GedcomSpecVersion.Gedcom70, "SOUR")]
    [InlineData(GedcomSpecVersion.Gedcom70, "SUBM")]
    [InlineData(GedcomSpecVersion.Gedcom551, "FAM")]
    [InlineData(GedcomSpecVersion.Gedcom551, "INDI")]
    [InlineData(GedcomSpecVersion.Gedcom551, "OBJE")]
    [InlineData(GedcomSpecVersion.Gedcom551, "REPO")]
    [InlineData(GedcomSpecVersion.Gedcom551, "SOUR")]
    [InlineData(GedcomSpecVersion.Gedcom551, "SUBM")]
    [InlineData(GedcomSpecVersion.Gedcom551, "SUBN")]
    public void RecordWithAPayloadIsAnExtensionRecord(GedcomSpecVersion version, string tag)
    {
        var document = Read("0 @R1@ " + tag + " secret\n1 _X y\n", version);

        Assert.Empty(document.Families);
        Assert.Empty(document.Individuals);
        Assert.Empty(document.Multimedia);
        Assert.Empty(document.Repositories);
        Assert.Empty(document.Sources);
        Assert.Empty(document.Submitters);
        Assert.Null(document.Submission);
        var record = Assert.Single(document.ExtensionRecords);
        Assert.Equal(tag, record.Structure.Tag);
        Assert.Equal(1, record.SourceOrder);
        AssertKeptWithInvalidPayload(document, tag);
        Assert.Equal("@R1@", document.Diagnostics[0].RecordXref);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void XrefOnASubstructureKeepsItWhole(GedcomSpecVersion version)
    {
        var document = Read("0 @I1@ INDI\n1 @X1@ BIRT\n2 DATE 1900\n1 @X2@ SEX M\n1 NAME A /B/\n2 @X3@ GIVN A\n", version);

        var individual = Assert.Single(document.Individuals);
        Assert.Empty(individual.Events);
        Assert.Null(individual.Sex);
        Assert.Equal(["BIRT", "SEX"], individual.Extensions.Select(e => e.Structure.Tag));
        Assert.Equal([0, 1], individual.Extensions.Select(e => e.SourceOrder ?? -1));
        var name = Assert.Single(individual.Names);
        Assert.Empty(name.Pieces.Givens);
        Assert.Equal("GIVN", Assert.Single(name.Extensions).Structure.Tag);

        // The reader raised XrefOnSubstructure for each; the mapper adds nothing.
        Assert.Equal(Enumerable.Repeat(GedcomDiagnosticCode.XrefOnSubstructure, 3), document.Diagnostics.Select(d => d.Code));
    }

    [Fact]
    public void XrefOnASubLeafOfAScalarKeepsTheWholeScalar()
    {
        var document = Read("0 @I1@ INDI\n1 DEAT\n2 DATE 1900\n3 @X1@ TIME 12:00\n", GedcomSpecVersion.Gedcom70);

        var death = Assert.Single(Assert.Single(document.Individuals).Events);
        Assert.Null(death.Detail.Date);
        Assert.Equal("DATE", Assert.Single(death.Extensions).Structure.Tag);
        Assert.Equal(
            [GedcomDiagnosticCode.XrefOnSubstructure, GedcomDiagnosticCode.UnexpectedSubstructure],
            document.Diagnostics.Select(d => d.Code));
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void XrefOnAnOrdinanceStatusDateKeepsTheDateUnderTheStatus(GedcomSpecVersion version)
    {
        var document = Read("0 @I1@ INDI\n1 BAPL\n2 STAT COMPLETED\n3 @X1@ DATE 1 JAN 2000\n", version);

        var ordinance = Assert.Single(Assert.Single(document.Individuals).LdsOrdinances);
        Assert.Equal("COMPLETED", ordinance.Status?.Raw);
        Assert.Null(ordinance.StatusDate);
        Assert.Empty(ordinance.Extensions);
        Assert.Equal("DATE", Assert.Single(ordinance.StatusExtensions).Structure.Tag);
        Assert.Equal(GedcomDiagnosticCode.XrefOnSubstructure, Assert.Single(document.Diagnostics).Code);
    }

    [Fact]
    public void TrailerWithAnXrefIsKeptAsAnExtensionRecord()
    {
        var document = Read("0 @T1@ TRLR\n", GedcomSpecVersion.Gedcom70);

        // Rejected for the form of its line, it leaves the trailer slot free, so the test reader's own TRLR is modelled.
        Assert.Equal("TRLR", Assert.Single(document.ExtensionRecords).Structure.Tag);
        Assert.Equal(
            [GedcomDiagnosticCode.RecordAfterTrailer, GedcomDiagnosticCode.InvalidPayload],
            document.Diagnostics.Select(d => d.Code).Order());
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void AnEmptyStringPayloadIsNoPayload(GedcomSpecVersion version)
    {
        var record = GedcomStructure.ParseGedcomText("0 @I1@ INDI\n1 CHAN\n2 DATE 1 JAN 2000\n1 BAPL\n", version);
        record.Children[0].Value = "";
        record.Children[1].Value = "";
        var document = new GedcomDocument();
        var context = new MapContext(version, new DiagnosticBag(10), null);
        var mapper = new GedcomModelMapper(document, context);
        mapper.MapRecord(record, 0);
        mapper.Complete();

        var individual = Assert.Single(document.Individuals);
        Assert.NotNull(individual.Change);
        Assert.Single(individual.LdsOrdinances);
        Assert.Empty(individual.Extensions);
        Assert.Empty(context.Diagnostics.Items);
    }
}
