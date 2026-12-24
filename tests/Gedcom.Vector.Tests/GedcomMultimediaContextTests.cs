using System;
using System.IO;
using System.Linq;
using System.Text;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Writing;
using Xunit;

namespace Gedcom.Vector.Tests;

public class GedcomMultimediaContextTests
{
    // The people @I1@ and @I2@ and the family @F1@, without media.
    private static GedcomTreeContext Tree() =>
        TreeDocuments.Create(["@I1@", "@I2@"], TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@")).ToContext();

    private static MultimediaRecord Photo(string xref = "@O1@", string path = "photo.jpg", string format = "image/jpeg")
    {
        var record = new MultimediaRecord { Xref = xref };
        record.Files.Add(new MultimediaFile { Path = path, Format = format });
        return record;
    }

    private static MultimediaLink Link(string xref = "@O1@") => new() { MultimediaXref = xref };

    private static string Text(GedcomTreeContext tree, GedcomSpecVersion version = GedcomSpecVersion.Gedcom70) =>
        GedcomDocumentWriter.WriteToString(tree.Document, new GedcomWriteOptions { TargetVersion = version }, out _);

    private static GedcomDocument Reopen(string text)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        return GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = true }).Document;
    }

    [Fact]
    public void AddMultimediaIsFoundAtOnce()
    {
        var tree = Tree();
        tree.AddMultimedia(Photo("@O7@"));
        var photo = Photo();
        tree.AddMultimedia(photo);

        Assert.Same(photo, tree.Document.Multimedia[^1]);
        Assert.Same(photo, tree.GetMultimedia("@O1@"));
        Assert.Equal(2, tree.Document.Multimedia.Count);
    }

    [Fact]
    public void AddMultimediaServesLinksInEitherOrder()
    {
        var tree = Tree();
        var photo = Photo();
        tree.GetIndividual("@I1@")!.Media.Add(Link());
        tree.AddMultimedia(photo);
        tree.GetFamily("@F1@")!.Media.Add(Link());

        Assert.Same(photo, Assert.Single(tree.MediaFor("@I1@")));
        Assert.Same(photo, Assert.Single(tree.MediaFor("@F1@")));
    }

    [Fact]
    public void AddMultimediaChangesNoOtherRecord()
    {
        var tree = Tree();
        tree.AddMultimedia(Photo());

        Assert.All(tree.Document.Individuals, individual => Assert.Null(individual.MediaOrNull));
        Assert.All(tree.Document.Families, family => Assert.Null(family.MediaOrNull));
    }

    [Fact]
    public void AddMultimediaCountsItsPointers()
    {
        var tree = Tree();
        Assert.Equal("@S1@", tree.NewXref<SourceRecord>());
        var photo = Photo();
        photo.Citations.Add(new SourceCitation { SourceXref = "@S5@" });
        tree.AddMultimedia(photo);

        Assert.Equal("@S6@", tree.NewXref<SourceRecord>());
        Assert.Equal("@O2@", tree.NewXref<MultimediaRecord>());
    }

    [Theory]
    [InlineData("@I1@")]
    [InlineData("@F1@")]
    [InlineData("@S1@")]
    [InlineData("@O1@")]
    public void AddMultimediaThrowsForAnXrefInUse(string xref)
    {
        var document = Tree().Document;
        document.Sources.Add(new SourceRecord { Xref = "@S1@" });
        document.Multimedia.Add(Photo());
        var tree = document.ToContext();

        Assert.Equal("multimedia", Assert.Throws<ArgumentException>(() => tree.AddMultimedia(Photo(xref))).ParamName);
        Assert.Single(document.Multimedia);
    }

    [Theory]
    [InlineData("")]
    [InlineData("@VOID@")]
    public void AddMultimediaThrowsForAnUnusableXref(string xref)
    {
        var tree = Tree();
        Assert.Equal("multimedia", Assert.Throws<ArgumentException>(() => tree.AddMultimedia(Photo(xref))).ParamName);
        Assert.Empty(tree.Document.Multimedia);
    }

    [Fact]
    public void AddMultimediaThrowsForNull() =>
        Assert.Equal("multimedia", Assert.Throws<ArgumentNullException>(() => Tree().AddMultimedia(null!)).ParamName);

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551, "jpg")]
    [InlineData(GedcomSpecVersion.Gedcom70, "image/jpeg")]
    public void AddMultimediaRoundTrips(GedcomSpecVersion version, string format)
    {
        var start = Reopen(Text(Tree(), version));
        var tree = start.ToContext();
        tree.AddMultimedia(Photo(format: format));
        var birth = new IndividualEvent { Kind = IndividualEventKind.Birth };
        birth.Detail.Media.Add(Link());
        tree.GetIndividual("@I1@")!.Media.Add(Link());
        tree.GetIndividual("@I1@")!.Events.Add(birth);
        var reopened = Reopen(Text(tree, version));

        Assert.Equal(start.Diagnostics.Select(d => d.Code), reopened.Diagnostics.Select(d => d.Code));
        var file = Assert.Single(Assert.Single(reopened.ToContext().MediaFor("@I1@")).Files);
        Assert.Equal(("photo.jpg", format), (file.Path, file.Format));
        Assert.Equal("@O1@", Assert.Single(Assert.Single(reopened.Individuals[0].Events).Detail.Media).MultimediaXref);
    }
}
