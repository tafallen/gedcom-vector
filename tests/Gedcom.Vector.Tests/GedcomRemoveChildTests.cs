using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;
using Xunit;

namespace Gedcom.Vector.Tests;

public class GedcomRemoveChildTests
{
    // A couple @I1@ and @I2@ with the family @F1@ and no children, and @I3@ to @I5@ with no family.
    private static GedcomTreeContext Couple() =>
        TreeDocuments.Create(["@I1@", "@I2@", "@I3@", "@I4@", "@I5@"], TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@")).ToContext();

    private static Individual Person(string xref) => new() { Xref = xref };

    private static Family Family(GedcomTreeContext tree) => tree.GetFamily("@F1@")!;

    private static IEnumerable<string> Xrefs(IEnumerable<GedcomRecord> records) => records.Select(r => r.Xref);

    private static string Text(GedcomTreeContext tree, GedcomSpecVersion version = GedcomSpecVersion.Gedcom70) =>
        GedcomDocumentWriter.WriteToString(tree.Document, new GedcomWriteOptions { TargetVersion = version }, out _);

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    public void RemoveChildUndoesAddChild(GedcomSpecVersion version)
    {
        var tree = Couple();
        tree.AddChild(Family(tree), Person("@I4@"));
        var before = Text(tree, version);
        tree.AddChild(Family(tree), Person("@I3@"));
        Assert.NotEqual(before, Text(tree, version));

        Assert.True(tree.RemoveChild(Family(tree), Person("@I3@")));
        Assert.Equal(before, Text(tree, version));
    }

    [Fact]
    public void RemoveChildIsSeenAtOnce()
    {
        var tree = Couple();
        foreach (var xref in new[] { "@I5@", "@I3@", "@I4@" })
        {
            tree.AddChild(Family(tree), Person(xref));
        }

        Assert.Equal(3, tree.ChildrenOf(Person("@I1@")).Count);
        tree.RemoveChild(Family(tree), Person("@I3@"));
        Check();
        tree.Refresh();
        Check();

        void Check()
        {
            Assert.Equal(["@I5@", "@I4@"], Xrefs(tree.ChildrenOf(Person("@I1@"))));
            Assert.Equal(["@I5@", "@I4@"], Xrefs(tree.ChildrenOf(Person("@I2@"))));
            Assert.Empty(tree.ParentsOf(Person("@I3@")));
            Assert.Equal(["@I1@", "@I2@"], Xrefs(tree.ParentsOf(Person("@I4@"))));
        }
    }

    [Fact]
    public void RemoveChildTwiceReturnsFalse()
    {
        var tree = Couple();
        tree.AddChild(Family(tree), Person("@I3@"));
        Assert.True(tree.RemoveChild(Family(tree), Person("@I3@")));
        var before = Text(tree);
        Assert.False(tree.RemoveChild(Family(tree), Person("@I3@")));
        Assert.Equal(before, Text(tree));
    }

    [Fact]
    public void RemoveChildOfAStrangerCreatesNoList()
    {
        var document = new GedcomDocument { Individuals = { Person("@I1@") }, Families = { new Family { Xref = "@F1@" } } };
        var tree = document.ToContext();
        Assert.False(tree.RemoveChild(Family(tree), Person("@I1@")));
        Assert.Null(document.Families[0].ChildrenOrNull);
        Assert.Null(document.Individuals[0].ChildOfFamiliesOrNull);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RemoveChildRemovesAOneSidedLink(bool reference)
    {
        var document = Couple().Document;
        if (reference)
        {
            document.Families[0].Children.Add(new IndividualReference { Xref = "@I3@" });
        }
        else
        {
            document.Individuals[2].ChildOfFamilies.Add(new ChildFamilyLink { FamilyXref = "@F1@" });
        }

        var tree = document.ToContext();
        Assert.True(tree.RemoveChild(Family(tree), Person("@I3@")));
        Assert.Empty(document.Families[0].Children);
        Assert.Empty(document.Individuals[2].ChildOfFamilies);
        Assert.Empty(tree.ChildrenOf(Person("@I1@")));
    }

    [Fact]
    public void RemoveChildRemovesEveryRepeat()
    {
        var tree = Couple();
        var children = Family(tree).Children;
        var links = tree.GetIndividual("@I3@")!.ChildOfFamilies;
        for (var i = 0; i < 2; i++)
        {
            children.AddRange([new IndividualReference { Xref = "@I3@" }, null!]);
            links.AddRange([new ChildFamilyLink { FamilyXref = "@F1@" }, null!]);
        }

        Assert.True(tree.RemoveChild(Family(tree), Person("@I3@")));
        Assert.Equal([null!, null!], children);
        Assert.Equal([null!, null!], links);
    }

    [Fact]
    public void RemoveChildTakesWhatIsOnTheLinks()
    {
        var tree = Couple();
        tree.Document.SourceVersion = GedcomSpecVersion.Gedcom70; // 5.5.1 has no phrases
        var link = tree.AddChild(Family(tree), Person("@I3@"));
        link.Pedigree = GedcomEnumValue.Parse<Pedigree>("ADOPTED");
        link.Status = GedcomEnumValue.Parse<ChildLinkStatus>("PROVEN");
        link.Notes.Add(new NoteStructure { Text = "on the link" });
        Family(tree).Children[0].Phrase = "on the reference";
        Assert.Contains("on the reference", Text(tree), StringComparison.Ordinal);

        tree.RemoveChild(Family(tree), Person("@I3@"));
        var text = Text(tree);
        foreach (var gone in new[] { "ADOPTED", "PROVEN", "on the link", "on the reference" })
        {
            Assert.DoesNotContain(gone, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void RemoveChildFindsAReferenceAddedDirectly()
    {
        var tree = Couple();
        Family(tree).Children.Add(new IndividualReference { Xref = "@I3@" }); // without UpdateFamily
        Assert.True(tree.RemoveChild(Family(tree), Person("@I3@")));
        Assert.Empty(Family(tree).Children);
    }

    [Fact]
    public void RemoveChildFindsALinkAddedDirectly()
    {
        var tree = WithFamilies(20);
        var child = tree.GetIndividual("@I3@")!;
        tree.UpdateFamily(tree.GetFamily("@F2@")!); // the context now keeps a set of the links
        child.ChildOfFamilies.Add(new ChildFamilyLink { FamilyXref = "@F1@" });

        Assert.True(tree.RemoveChild(Family(tree), child));
        Assert.DoesNotContain(child.ChildOfFamilies, link => link.FamilyXref == "@F1@");
        Assert.Equal(20, child.ChildOfFamilies.Count);
    }

    [Fact]
    public void ALaterUpdateFamilyLinksARemovedChildAgain()
    {
        var tree = WithFamilies(20);
        var child = tree.GetIndividual("@I3@")!;
        tree.AddChild(Family(tree), child);
        tree.UpdateFamily(Family(tree)); // the context now keeps a set of the links
        tree.RemoveChild(Family(tree), child);

        Family(tree).Children.Add(new IndividualReference { Xref = "@I3@" });
        tree.UpdateFamily(Family(tree));
        Assert.Single(child.ChildOfFamilies, link => link.FamilyXref == "@F1@");
    }

    [Fact]
    public void RemoveChildClearsAStaleIndex()
    {
        var tree = Couple();
        tree.AddChild(Family(tree), Person("@I3@"));
        Family(tree).Children.Clear();
        tree.GetIndividual("@I3@")!.ChildOfFamilies.Clear();

        Assert.True(tree.RemoveChild(Family(tree), Person("@I3@")));
        Assert.Empty(tree.ChildrenOf(Person("@I1@")));
        Assert.Empty(tree.ParentsOf(Person("@I3@")));
        Assert.False(tree.RemoveChild(Family(tree), Person("@I3@")));
    }

    [Fact]
    public void RemoveChildKeepsTheOtherFamilies()
    {
        var tree = WithFamilies(40);
        var child = tree.GetIndividual("@I3@")!;
        var middle = tree.GetFamily("@F20@")!;
        var expected = child.ChildOfFamilies.Select(link => link.FamilyXref).Where(xref => xref != "@F20@").ToList();

        Assert.True(tree.RemoveChild(middle, child));
        Assert.Equal(39, expected.Count);
        Assert.Equal(expected, child.ChildOfFamilies.Select(link => link.FamilyXref));
        Assert.Equal(expected.Select(xref => xref!.Replace('F', 'P')), Xrefs(tree.ParentsOf(child)));

        tree.AddChild(middle, child);
        tree.UpdateFamily(middle); // reads the set of links, when there is one
        Assert.Single(child.ChildOfFamilies, link => link.FamilyXref == "@F20@");
        Assert.Equal(40, tree.ParentsOf(child).Count);
    }

    [Fact]
    public void RemoveChildLeavesOtherPointers()
    {
        var tree = Couple();
        var child = tree.GetIndividual("@I3@")!;
        child.Events.Add(new IndividualEvent { Kind = IndividualEventKind.Birth, FamilyXref = "@F1@" });
        child.Events.Add(new IndividualEvent { Kind = IndividualEventKind.Adoption, FamilyXref = "@F1@" });
        child.LdsOrdinances.Add(new LdsOrdinance { Kind = LdsOrdinanceKind.Slgc, FamilyXref = "@F1@" });
        child.SpouseOfFamilies.Add(new SpouseFamilyLink { FamilyXref = "@F1@" });
        var before = Text(tree);
        tree.AddChild(Family(tree), child);

        tree.RemoveChild(Family(tree), child);
        Assert.Equal(before, Text(tree));
        Assert.All(child.Events, individualEvent => Assert.Equal("@F1@", individualEvent.FamilyXref));
        Assert.Equal("@F1@", child.LdsOrdinances[0].FamilyXref);
        Assert.Single(child.SpouseOfFamilies);
    }

    [Fact]
    public void RemoveChildUsesTheRecordsInTheDocument()
    {
        var tree = Couple();
        tree.AddChild(Family(tree), Person("@I3@"));
        var family = TreeDocuments.NewFamily("@F1@", null, null, "@I3@");
        Assert.True(tree.RemoveChild(family, Person("@I3@")));
        Assert.Single(family.Children);
        Assert.Empty(Family(tree).Children);
        Assert.Empty(tree.GetIndividual("@I3@")!.ChildOfFamilies);
    }

    [Fact]
    public void AListReturnedBeforeRemoveChildDoesNotChange()
    {
        var tree = Couple();
        tree.AddChild(Family(tree), Person("@I3@"));
        var before = tree.ChildrenOf(Person("@I1@"));
        tree.RemoveChild(Family(tree), Person("@I3@"));
        Assert.Equal(["@I3@"], Xrefs(before));
        Assert.Empty(tree.ChildrenOf(Person("@I1@")));
    }

    [Fact]
    public void RemoveChildThrowsWhenAFamilyOrPersonIsMissing()
    {
        var tree = Couple();
        tree.AddChild(Family(tree), Person("@I3@"));
        tree.AddFamily(TreeDocuments.NewFamily("@F2@", null, null, "@I9@"));
        var before = Text(tree);
        Assert.Throws<KeyNotFoundException>(() => tree.RemoveChild(new Family { Xref = "@F7@" }, Person("@I3@")));
        Assert.Throws<KeyNotFoundException>(() => tree.RemoveChild(new Family(), Person("@I3@")));
        Assert.Throws<KeyNotFoundException>(() => tree.RemoveChild(Family(tree), Person("@I7@")));
        Assert.Throws<KeyNotFoundException>(() => tree.RemoveChild(Family(tree), new Individual()));
        Assert.Throws<KeyNotFoundException>(() => tree.RemoveChild(tree.GetFamily("@F2@")!, Person("@I9@"))); // only @F2@ names it
        Assert.Equal(before, Text(tree));
        Assert.Single(tree.ChildrenOf(Person("@I1@")));
    }

    [Fact]
    public void RemoveChildThrowsForNull()
    {
        var tree = Couple();
        Assert.Equal("family", Assert.Throws<ArgumentNullException>(() => tree.RemoveChild(null!, Person("@I3@"))).ParamName);
        Assert.Equal("child", Assert.Throws<ArgumentNullException>(() => tree.RemoveChild(Family(tree), null!)).ParamName);
    }

    // The couple of @F1@, and @I3@ as the child of the families @F2@ and on, each with the father @P2@ and on.
    private static GedcomTreeContext WithFamilies(int count)
    {
        var numbers = Enumerable.Range(2, count).Select(i => i.ToString(CultureInfo.InvariantCulture)).ToList();
        return TreeDocuments.Create(
            ["@I1@", "@I2@", "@I3@", .. numbers.Select(i => $"@P{i}@")],
            [TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@"), .. numbers.Select(i => TreeDocuments.NewFamily($"@F{i}@", $"@P{i}@", null, "@I3@"))]).ToContext();
    }
}
