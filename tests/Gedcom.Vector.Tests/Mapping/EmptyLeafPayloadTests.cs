using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Xunit;

namespace Gedcom.Vector.Tests.Mapping;

/// <summary>A string leaf that is present with no payload is an empty string, so it reads apart from an absent one (null).</summary>
public class EmptyLeafPayloadTests
{
    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    public void BlankLeavesAreEmptyStrings(GedcomSpecVersion version)
    {
        var document = MappingTestReader.Read(
            "0 @I1@ INDI\n1 BIRT\n2 TYPE\n2 CAUS\n2 ADDR\n3 CITY\n2 SOUR @S1@\n3 PAGE\n3 EVEN BIRT\n"
            + "0 @S1@ SOUR\n1 AUTH\n1 TITL\n0 @R1@ REPO\n1 NAME\n",
            version).Document;

        var birth = Assert.Single(Assert.Single(document.Individuals).Events);
        Assert.Equal("", birth.Detail.Type);
        Assert.Equal("", birth.Detail.Cause);
        Assert.Equal("", birth.Detail.Address?.City);
        Assert.Null(birth.Detail.Address?.State);
        Assert.Null(birth.Detail.Agency);
        var citation = Assert.Single(birth.Detail.Citations);
        Assert.Equal("", citation.Page);
        var source = Assert.Single(document.Sources);
        Assert.Equal("", source.Author);
        Assert.Equal("", source.Title);
        Assert.Null(source.Abbreviation);
        Assert.Equal("", Assert.Single(document.Repositories).Name);
    }

    [Fact]
    public void BlankSevenLeavesAndScalarsAreEmptyStrings()
    {
        var document = MappingTestReader.Read(
            "0 @I1@ INDI\n1 SOUR @S1@\n2 EVEN BIRT\n3 PHRASE\n0 @S1@ SOUR\n0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM\n3 MEDI PHOTO\n2 TITL\n",
            GedcomSpecVersion.Gedcom70).Document;

        Assert.Equal("", Assert.Single(Assert.Single(document.Individuals).Citations).EventCited?.TypePhrase);
        var file = Assert.Single(Assert.Single(document.Multimedia).Files);
        Assert.Equal("", file.Format);
        Assert.Equal(Medium.Photo, file.Medium?.Known);
        Assert.Equal("", file.Title);
    }

    [Fact]
    public void BlankHeaderLeavesAreEmptyStrings551()
    {
        var text = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR\n1 DEST\n1 PLAC\n2 FORM\n0 TRLR\n";
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text));
        var header = GedcomDocumentReader.Read(stream).Document.Header;

        Assert.Equal("", header.CharacterSet);
        Assert.Equal("", header.Destination);
        Assert.Equal("", header.PlaceForm);
        Assert.Null(header.Copyright);
    }
}
