using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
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

    private static IEnumerable<object> WriteCodes(GedcomDocument document, GedcomSpecVersion version)
    {
        GedcomDocumentWriter.WriteToString(document, new GedcomWriteOptions { TargetVersion = version }, out var result);
        return result.Diagnostics.Select(d => (object)d.Code);
    }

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
        var writeCodes = WriteCodes(start, version).ToList();
        var tree = start.ToContext();
        tree.AddMultimedia(Photo(format: format));
        var birth = new IndividualEvent { Kind = IndividualEventKind.Birth };
        birth.Detail.Media.Add(Link());
        tree.GetIndividual("@I1@")!.Media.Add(Link());
        tree.GetIndividual("@I1@")!.Events.Add(birth);
        var reopened = Reopen(Text(tree, version));

        Assert.Equal(writeCodes, WriteCodes(tree.Document, version));
        Assert.Equal(start.Diagnostics.Select(d => d.Code), reopened.Diagnostics.Select(d => d.Code));
        var file = Assert.Single(Assert.Single(reopened.ToContext().MediaFor("@I1@")).Files);
        Assert.Equal(("photo.jpg", format), (file.Path, file.Format));
        Assert.Equal("@O1@", Assert.Single(Assert.Single(reopened.Individuals[0].Events).Detail.Media).MultimediaXref);
    }

    [Fact]
    public void DeleteRemovesTheRecordAndItsLinks()
    {
        var tree = Tree();
        tree.AddMultimedia(Photo());
        tree.AddMultimedia(Photo("@O2@"));
        tree.GetIndividual("@I1@")!.Media.Add(Link());
        tree.GetFamily("@F1@")!.Media.Add(Link());

        Assert.True(tree.DeleteMultimedia("@O1@"));
        Assert.Null(tree.GetMultimedia("@O1@"));
        Assert.Equal("@O2@", Assert.Single(tree.Document.Multimedia).Xref);
        Assert.Empty(tree.GetIndividual("@I1@")!.Media);
        Assert.Empty(tree.GetFamily("@F1@")!.Media);
        Assert.False(tree.DeleteMultimedia("@O1@"));
    }

    // Walks the model by reflection, so that a place for a link added later fails here until the delete covers it.
    [Fact]
    public void DeleteRemovesTheLinkFromEveryPlaceInTheModel()
    {
        var visited = new List<string>();
        var missed = new List<string>();
        Visit([], typeof(GedcomDocument));

        Assert.Empty(missed);
        string[] expected =
        [
            "Individuals.Media", "Families.Media", "Sources.Media", "Submitters.Media",
            "Individuals.Events.Detail.Media", "Individuals.Attributes.Detail.Media",
            "Families.Events.Detail.Media", "Families.Attributes.Detail.Media",
            "Individuals.Citations.Media", "Individuals.Names.Citations.Media", "Individuals.Notes.Citations.Media",
            "Individuals.Associations.Citations.Media", "Individuals.LdsOrdinances.Citations.Media",
            "Multimedia.Citations.Media",
        ];
        Assert.Empty(expected.Except(visited));

        void Visit(List<PropertyInfo> path, Type type)
        {
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var element = ModelReflection.ElementType(property);
                if (element == typeof(MultimediaLink))
                {
                    Check(path, property);
                }
                else if (ModelReflection.IsModelClass(element) && property.Name != nameof(GedcomDocument.Diagnostics)
                    && path.Count(step => ModelReflection.ElementType(step) == element) < 2)
                {
                    Visit([.. path, property], element);
                }
            }
        }

        void Check(List<PropertyInfo> path, PropertyInfo property)
        {
            var name = string.Join('.', path.Append(property).Select(step => step.Name));
            visited.Add(name);
            var (document, owner) = ModelReflection.Build(path);
            var links = (List<MultimediaLink>)property.GetValue(owner)!;
            links.Add(Link());
            var tree = document.ToContext();
            tree.AddMultimedia(Photo());
            if (!tree.DeleteMultimedia("@O1@") || links.Count > 0)
            {
                missed.Add(name);
            }
        }
    }

    [Fact]
    public void DeleteKeepsTheOtherLinks()
    {
        var tree = Tree();
        foreach (var xref in new[] { "@O1@", "@O2@", "@O3@" })
        {
            tree.AddMultimedia(Photo(xref));
        }

        var second = new MultimediaLink { MultimediaXref = "@O2@", Title = "Wedding" };
        var third = new MultimediaLink { MultimediaXref = "@O3@", Crop = new Crop { Top = 5 } };
        var media = tree.GetIndividual("@I1@")!.Media;
        media.AddRange([Link(), second, Link(), third]);
        tree.DeleteMultimedia("@O1@");

        Assert.Equal([second, third], media);
        Assert.Equal(("@O2@", "Wedding"), (second.MultimediaXref, second.Title));
        Assert.Equal(("@O3@", 5), (third.MultimediaXref, third.Crop.Top));
    }

    [Fact]
    public void DeleteKeepsTheFilesOfALink()
    {
        var tree = Reopen(Text(Tree(), GedcomSpecVersion.Gedcom551)).ToContext();
        tree.AddMultimedia(Photo(format: "jpg"));
        var link = Link();
        link.Embedded = new EmbeddedMultimedia();
        link.Embedded.Files.Add(new MultimediaFile { Path = "own.jpg", Format = "jpg" });
        tree.GetIndividual("@I1@")!.Media.Add(link);
        tree.DeleteMultimedia("@O1@");

        Assert.Same(link, Assert.Single(tree.GetIndividual("@I1@")!.Media));
        Assert.Null(link.MultimediaXref);
        var reopened = Assert.Single(Reopen(Text(tree, GedcomSpecVersion.Gedcom551)).Individuals[0].Media);
        Assert.Null(reopened.MultimediaXref);
        Assert.Equal("own.jpg", Assert.Single(reopened.Embedded!.Files).Path);
    }

    [Fact]
    public void DeleteOfNoMultimediaRecordChangesNothing()
    {
        var tree = Tree();
        tree.AddMultimedia(Photo());
        tree.GetIndividual("@I1@")!.Media.AddRange([Link(), Link("@O9@"), Link("@I2@")]);
        var before = Text(tree);

        Assert.False(tree.DeleteMultimedia("@O9@"));
        Assert.False(tree.DeleteMultimedia("@I2@"));
        Assert.False(tree.DeleteMultimedia(""));
        Assert.Equal(before, Text(tree));
    }

    [Fact]
    public void DeleteLeavesPointersInExtensions()
    {
        var tree = Tree();
        tree.AddMultimedia(Photo());
        var structure = new GedcomStructure { Tag = "_PRIM", Value = "@O1@", ValueIsPointer = true };
        tree.GetIndividual("@I1@")!.Extensions.Add(new GedcomExtension { Structure = structure });
        tree.DeleteMultimedia("@O1@");

        Assert.Equal("@O1@", structure.Value);
        Assert.Single(tree.GetIndividual("@I1@")!.Extensions);
    }

    [Fact]
    public void DeleteWithADuplicateXref()
    {
        var document = Tree().Document;
        var second = Photo();
        document.Multimedia.AddRange([Photo(), second]);
        document.Individuals[0].Media.Add(Link());
        var tree = document.ToContext();
        tree.DeleteMultimedia("@O1@");

        Assert.Same(second, tree.GetMultimedia("@O1@"));
        Assert.Same(second, Assert.Single(document.Multimedia));
        Assert.Empty(document.Individuals[0].Media);
    }

    [Fact]
    public void DeletedRecordCanBeAddedAgain()
    {
        var tree = Tree();
        var photo = Photo();
        tree.AddMultimedia(photo);
        tree.GetIndividual("@I1@")!.Media.Add(Link());
        tree.DeleteMultimedia("@O1@");
        tree.AddMultimedia(photo);

        Assert.Same(photo, tree.GetMultimedia("@O1@"));
        Assert.Empty(tree.MediaFor("@I1@"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NewXrefDoesNotReuseADeletedXref(bool scanFirst)
    {
        var tree = Tree();
        tree.AddMultimedia(Photo("@O2@"));
        if (scanFirst)
        {
            Assert.Equal("@O3@", tree.NewXref<MultimediaRecord>());
        }

        tree.DeleteMultimedia("@O2@");
        Assert.Equal(scanFirst ? "@O4@" : "@O3@", tree.NewXref<MultimediaRecord>());
    }

    [Fact]
    public void DeleteWorksOnAHalfBuiltDocument()
    {
        var tree = Tree();
        tree.AddMultimedia(Photo());
        var person = tree.GetIndividual("@I1@")!;
        person.Media.AddRange([null!, Link()]);
        person.Events.Add(null!);
        person.Citations.Add(null!);

        Assert.True(tree.DeleteMultimedia("@O1@"));
        Assert.Null(Assert.Single(person.Media));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DeleteWorksWithANullRecordInTheList(bool before)
    {
        var tree = Tree();
        tree.AddMultimedia(Photo());
        tree.GetIndividual("@I1@")!.Media.Add(Link());
        tree.Document.Multimedia.Insert(before ? 0 : 1, null!);

        Assert.True(tree.DeleteMultimedia("@O1@"));
        Assert.Null(Assert.Single(tree.Document.Multimedia));
        Assert.Null(tree.GetMultimedia("@O1@"));
        Assert.Empty(tree.GetIndividual("@I1@")!.Media);
    }

    [Fact]
    public void DeleteCreatesNoLists()
    {
        var tree = Tree();
        tree.AddMultimedia(Photo());
        tree.DeleteMultimedia("@O1@");

        var person = tree.GetIndividual("@I1@")!;
        Assert.Null(person.MediaOrNull);
        Assert.Null(person.EventsOrNull);
        Assert.Null(person.CitationsOrNull);
    }

    [Fact]
    public void DeleteThrowsForNull() =>
        Assert.Equal("xref", Assert.Throws<ArgumentNullException>(() => Tree().DeleteMultimedia(null!)).ParamName);

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    public void DeleteRoundTrips(GedcomSpecVersion version)
    {
        var start = Reopen(Text(Tree(), version));
        var tree = start.ToContext();
        var before = Text(tree, version);
        var writeCodes = WriteCodes(tree.Document, version).ToList();
        tree.AddMultimedia(Photo());
        tree.GetIndividual("@I1@")!.Media.Add(Link());
        tree.DeleteMultimedia("@O1@");
        var after = Text(tree, version);

        Assert.Equal(before, after);
        Assert.Equal(writeCodes, WriteCodes(tree.Document, version));
        Assert.Equal(start.Diagnostics.Select(d => d.Code), Reopen(after).Diagnostics.Select(d => d.Code));
    }
}
