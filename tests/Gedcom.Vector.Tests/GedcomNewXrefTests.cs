using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Gedcom.Vector.Builder;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Writing;
using Xunit;

namespace Gedcom.Vector.Tests;

public class GedcomNewXrefTests
{
    private static GedcomTreeContext Tree(params string[] individuals) => TreeDocuments.Create(individuals).ToContext();

    private static GedcomDocument WriteAndRead(GedcomDocument document)
    {
        var text = GedcomDocumentWriter.WriteToString(document, null, out _);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        return GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = true }).Document;
    }

    private static string NewXref(GedcomTreeContext tree, string type) => type switch
    {
        nameof(Individual) => tree.NewXref<Individual>(),
        nameof(Family) => tree.NewXref<Family>(),
        nameof(MultimediaRecord) => tree.NewXref<MultimediaRecord>(),
        nameof(SourceRecord) => tree.NewXref<SourceRecord>(),
        nameof(RepositoryRecord) => tree.NewXref<RepositoryRecord>(),
        nameof(SharedNoteRecord) => tree.NewXref<SharedNoteRecord>(),
        nameof(SubmitterRecord) => tree.NewXref<SubmitterRecord>(),
        nameof(SubmissionRecord) => tree.NewXref<SubmissionRecord>(),
        nameof(CustomRecord) => tree.NewXref<CustomRecord>(),
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

    [Fact]
    public void NewXrefIsOneAboveTheHighest()
    {
        var tree = Tree("@I1@", "@I9@", "@I2@");
        Assert.Equal("@I10@", tree.NewXref<Individual>());
        Assert.Equal("@I11@", tree.NewXref<Individual>());
    }

    [Theory]
    [InlineData(nameof(Individual), "@I1@")]
    [InlineData(nameof(Family), "@F1@")]
    [InlineData(nameof(MultimediaRecord), "@O1@")]
    [InlineData(nameof(SourceRecord), "@S1@")]
    [InlineData(nameof(RepositoryRecord), "@R1@")]
    [InlineData(nameof(SharedNoteRecord), "@N1@")]
    [InlineData(nameof(SubmitterRecord), "@U1@")]
    [InlineData(nameof(SubmissionRecord), "@S1@")]
    [InlineData(nameof(CustomRecord), "@X1@")]
    public void NewXrefStartsAtOneAndIsValidInBothVersions(string type, string expected)
    {
        var xref = NewXref(Tree(), type);
        Assert.Equal(expected, xref);
        Assert.True(GedcomValueCodec.IsRecordXref70(xref));
        new GedcomBuilder(GedcomSpecVersion.Gedcom551).AddIndividual(xref);
    }

    [Fact]
    public void NewXrefPassesOverALeftoverPointer()
    {
        var tree = Tree("@I1@", "@I2@");
        tree.GetIndividual("@I1@")!.Associations.Add(new Association { IndividualXref = "@I2@", Relationship = "Friend" });
        Assert.True(tree.DeleteIndividual("@I2@"));

        var reopened = WriteAndRead(tree.Document).ToContext();
        Assert.Null(reopened.GetIndividual("@I2@"));
        Assert.Equal("@I3@", reopened.NewXref<Individual>());
    }

    [Fact]
    public void NewXrefPassesOverARecordDeletedAfterTheFirstCall()
    {
        var tree = Tree();
        Assert.Equal("@I1@", tree.NewXref<Individual>());
        Assert.Equal("@F1@", tree.NewXref<Family>());
        tree.AddIndividual(new Individual { Xref = "@I2@" });
        tree.AddFamily(new Family { Xref = "@F2@" });
        Assert.True(tree.DeleteIndividual("@I2@"));
        Assert.True(tree.DeleteFamily("@F2@"));

        // Associations and other pointers to a deleted record stay, so its xref is not given to another one.
        Assert.Equal("@I3@", tree.NewXref<Individual>());
        Assert.Equal("@F3@", tree.NewXref<Family>());
    }

    [Theory]
    [InlineData("AddIndividual")]
    [InlineData("UpdateIndividual")]
    [InlineData("AddFamily")]
    [InlineData("UpdateFamily")]
    public void NewXrefPassesOverAPointerInARecordGivenToTheContext(string edit)
    {
        var tree = TreeDocuments.Create(["@I1@"], TreeDocuments.NewFamily("@F1@", null, null)).ToContext();
        Assert.Equal("@I2@", tree.NewXref<Individual>());

        // The association points ahead, to a person who is not in the document.
        var association = new Association { IndividualXref = "@I3@", Relationship = "Godfather" };
        switch (edit)
        {
            case "AddIndividual":
                tree.AddIndividual(new Individual { Xref = "@I2@", Associations = { association } });
                break;
            case "UpdateIndividual":
                tree.UpdateIndividual(new Individual { Xref = "@I1@", Associations = { association } });
                break;
            case "AddFamily":
                tree.AddFamily(new Family { Xref = "@F2@", Associations = { association } });
                break;
            default:
                tree.UpdateFamily(new Family { Xref = "@F1@", Associations = { association } });
                break;
        }

        Assert.Equal("@I4@", tree.NewXref<Individual>());
    }

    [Fact]
    public void NewXrefPassesOverALinkToAFamilyThatIsNotThere()
    {
        var tree = Tree();
        var person = new Individual { Xref = tree.NewXref<Individual>() };
        person.SpouseOfFamilies.Add(new SpouseFamilyLink { FamilyXref = "@F1@" });
        person.ChildOfFamilies.Add(new ChildFamilyLink { FamilyXref = "@F2@" });
        tree.AddIndividual(person);
        Assert.Equal("@F3@", tree.NewXref<Family>());
    }

    [Fact]
    public void NewXrefPassesOverARecordDeletedBeforeTheFirstCall()
    {
        var tree = TreeDocuments.Create(["@I1@"], TreeDocuments.NewFamily("@F1@", null, null)).ToContext();
        var family = tree.GetFamily("@F1@")!;
        var person = tree.GetIndividual("@I1@")!;
        Assert.True(tree.DeleteFamily("@F1@"));
        Assert.True(tree.DeleteIndividual("@I1@"));
        tree.Refresh();
        tree.AddFamily(new Family { Xref = tree.NewXref<Family>() });
        tree.AddIndividual(new Individual { Xref = tree.NewXref<Individual>() });

        // An undo can put the deleted records back.
        tree.AddFamily(family);
        tree.AddIndividual(person);
        Assert.Equal("@F3@", tree.NewXref<Family>());
        Assert.Equal("@I3@", tree.NewXref<Individual>());
    }

    [Fact]
    public void NewXrefIsNotGivenTwiceAfterRefresh()
    {
        var tree = Tree();
        Assert.Equal("@I1@", tree.NewXref<Individual>());
        tree.Refresh();
        Assert.Equal("@I2@", tree.NewXref<Individual>());
    }

    [Fact]
    public void NewXrefPassesOverARecordAddedThroughTheContext()
    {
        var tree = Tree();
        Assert.Equal("@I1@", tree.NewXref<Individual>());
        tree.AddIndividual(new Individual { Xref = "@I2@" });
        Assert.Equal("@I3@", tree.NewXref<Individual>());
    }

    [Fact]
    public void NewXrefPassesOverAMemberAFamilyNames()
    {
        var tree = Tree();
        Assert.Equal("@I1@", tree.NewXref<Individual>());
        tree.AddFamily(TreeDocuments.NewFamily("@F1@", null, null, "@I2@"));
        Assert.Equal("@I3@", tree.NewXref<Individual>());
    }

    [Fact]
    public void NewXrefSeesDirectAddsAfterRefresh()
    {
        var tree = Tree();
        Assert.Equal("@O1@", tree.NewXref<MultimediaRecord>());
        tree.Document.Multimedia.Add(new MultimediaRecord { Xref = "@O5@" });
        tree.Refresh();
        Assert.Equal("@O6@", tree.NewXref<MultimediaRecord>());
    }

    [Fact]
    public void NewXrefWorksOnAHalfBuiltDocument()
    {
        var document = new GedcomDocument();
        document.Individuals.Add(new Individual());
        var family = new Family { Xref = "@F1@" };
        family.Children.Add(null!);
        document.Families.Add(family);
        Assert.Equal("@I1@", document.ToContext().NewXref<Individual>());
    }

    [Fact]
    public void NewXrefStaysLinear()
    {
        const int Count = 60_000;
        var tree = Tree();
        var xrefs = new HashSet<string>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (var i = 0; i < Count; i++)
        {
            var individual = new Individual { Xref = tree.NewXref<Individual>() };
            tree.AddIndividual(individual);
            xrefs.Add(individual.Xref);
        }

        Assert.InRange(clock.ElapsedMilliseconds, 0, 3000);
        Assert.Equal(Count, xrefs.Count);
    }

    private sealed class CustomRecord : GedcomRecord;
}
