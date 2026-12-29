using System.Collections;
using System.Linq;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;
using Xunit;

namespace Gedcom.Vector.Tests;

/// <summary>
/// A null in a list of records, in a document built in code: the context skips it and leaves it where it is. A save names
/// it (<see cref="Writing.NullEntryTests"/>).
/// </summary>
public class GedcomTreeContextNullRecordTests
{
    private static readonly Dictionary<string, Action<GedcomTreeContext>> Edits = new()
    {
        [nameof(GedcomTreeContext.Refresh)] = tree => tree.Refresh(),
        [nameof(GedcomTreeContext.NewXref)] = tree => Assert.Equal("@I4@", tree.NewXref<Individual>()),
        [nameof(GedcomTreeContext.CountLinksTo)] = tree => Assert.Equal(1, tree.CountLinksTo("@I3@")),
        [nameof(GedcomTreeContext.AddIndividual)] = tree => tree.AddIndividual(new Individual { Xref = "@I9@" }),
        [nameof(GedcomTreeContext.UpdateIndividual)] = tree => tree.UpdateIndividual(new Individual { Xref = "@I3@" }),
        [nameof(GedcomTreeContext.DeleteIndividual)] = tree => Assert.True(tree.DeleteIndividual("@I3@")),
        [nameof(GedcomTreeContext.AddFamily)] = tree => tree.AddFamily(TreeDocuments.NewFamily("@F9@", "@I3@", null)),
        [nameof(GedcomTreeContext.UpdateFamily)] = tree => tree.UpdateFamily(TreeDocuments.NewFamily("@F1@", "@I1@", null, "@I3@")),
        [nameof(GedcomTreeContext.DeleteFamily)] = tree => Assert.True(tree.DeleteFamily("@F1@")),
        [nameof(GedcomTreeContext.AddChild)] = tree => tree.AddChild(tree.GetFamily("@F2@")!, tree.GetIndividual("@I3@")!),
        [nameof(GedcomTreeContext.RemoveChild)] = tree => Assert.True(tree.RemoveChild(tree.GetFamily("@F1@")!, tree.GetIndividual("@I3@")!)),
    };

    public static TheoryData<string> EditNames() => [.. Edits.Keys];

    [Fact]
    public void AContextSkipsNullRecords()
    {
        var document = Document();
        AddNulls(document);

        var tree = document.ToContext();

        Assert.Equal(["@I3@"], tree.ChildrenOf(tree.GetIndividual("@I1@")!).Select(child => child.Xref));
        Assert.NotNull(tree.GetFamily("@F2@"));
        Assert.NotNull(tree.GetMultimedia("@O1@"));
        Assert.NotNull(tree.GetSource("@S1@"));
        Assert.NotNull(tree.GetRepository("@R1@"));
        Assert.NotNull(tree.GetSharedNote("@N1@"));
        Assert.NotNull(tree.GetSubmitter("@U1@"));
        Assert.All(RecordLists(document), list => Assert.Equal(2, list.Cast<object?>().Count(record => record is null)));
    }

    /// <summary>The nulls come after the context is made, so that each call meets them itself.</summary>
    [Theory]
    [MemberData(nameof(EditNames))]
    public void AnEditSkipsNullRecords(string name)
    {
        var expected = Document();
        Edits[name](expected.ToContext());

        var document = Document();
        var tree = document.ToContext();
        AddNulls(document);
        Edits[name](tree);

        Assert.All(RecordLists(document), list => Assert.Equal(2, list.Cast<object?>().Count(record => record is null)));
        foreach (var list in RecordLists(document))
        {
            while (list.Contains(null))
            {
                list.Remove(null);
            }
        }

        Assert.Equal(Text(expected), Text(document));
    }

    [Fact]
    public void DeletingAFamilyMovesItsDuplicateIntoItsPlaceBesideNulls()
    {
        var document = Document();
        var duplicate = TreeDocuments.NewFamily("@F1@", null, null, "@I2@");
        document.Families.Add(duplicate);
        document.Families.Insert(0, null!);
        document.Families.Insert(2, null!);

        Assert.True(document.ToContext().DeleteFamily("@F1@"));

        Assert.Equal([null, "@F1@", null, "@F2@"], document.Families.Select(family => family?.Xref));
        Assert.Same(duplicate, document.Families[1]);
    }

    private static GedcomDocument Document()
    {
        var document = TreeDocuments.Create(
            ["@I1@", "@I2@", "@I3@"],
            TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@", "@I3@"),
            TreeDocuments.NewFamily("@F2@", "@I1@", null));
        document.Multimedia.Add(new MultimediaRecord { Xref = "@O1@" });
        document.Sources.Add(new SourceRecord { Xref = "@S1@" });
        document.Repositories.Add(new RepositoryRecord { Xref = "@R1@" });
        document.SharedNotes.Add(new SharedNoteRecord { Xref = "@N1@" });
        document.Submitters.Add(new SubmitterRecord { Xref = "@U1@" });
        return document;
    }

    private static void AddNulls(GedcomDocument document)
    {
        foreach (var list in RecordLists(document))
        {
            list.Insert(0, null);
            list.Add(null);
        }
    }

    // Every list of records the document has, also one that a later version adds.
    private static List<IList> RecordLists(GedcomDocument document)
    {
        var lists = typeof(GedcomDocument).GetProperties()
            .Where(property => property.PropertyType.IsGenericType
                && property.PropertyType.GetGenericTypeDefinition() == typeof(List<>)
                && typeof(GedcomElement).IsAssignableFrom(property.PropertyType.GetGenericArguments()[0]))
            .Select(property => (IList)property.GetValue(document)!)
            .ToList();
        Assert.InRange(lists.Count, 8, int.MaxValue);
        return lists;
    }

    private static string Text(GedcomDocument document) => GedcomDocumentWriter.WriteToString(document, null, out _);
}
