using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Writing;
using Xunit;

namespace Gedcom.Vector.Tests;

public class GedcomAddChildTests
{
    // A couple @I1@ and @I2@ with the family @F1@ and no children, and @I3@ to @I5@ with no family.
    private static GedcomTreeContext Couple() =>
        TreeDocuments.Create(["@I1@", "@I2@", "@I3@", "@I4@", "@I5@"], TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@")).ToContext();

    private static Individual Person(string xref) => new() { Xref = xref };

    private static IEnumerable<string> Xrefs(IEnumerable<GedcomRecord> records) => records.Select(r => r.Xref);

    private static IEnumerable<string?> References(GedcomTreeContext tree, string family = "@F1@") =>
        tree.GetFamily(family)!.Children.Select(c => c.Xref);

    private static string Text(GedcomTreeContext tree) => GedcomDocumentWriter.WriteToString(tree.Document, null, out _);

    [Fact]
    public void AddChildLinksBothWays()
    {
        var tree = Couple();
        var link = tree.AddChild(tree.GetFamily("@F1@")!, tree.GetIndividual("@I3@")!);

        Assert.Equal(["@I3@"], References(tree));
        Assert.Same(link, Assert.Single(tree.GetIndividual("@I3@")!.ChildOfFamilies));
        Assert.Equal("@F1@", link.FamilyXref);
        Assert.Equal(["@I3@"], Xrefs(tree.ChildrenOf(Person("@I1@"))));
        Assert.Equal(["@I3@"], Xrefs(tree.ChildrenOf(Person("@I2@"))));
        Assert.Equal(["@I1@", "@I2@"], Xrefs(tree.ParentsOf(Person("@I3@"))));
    }

    [Fact]
    public void AddChildKeepsTheOrderOfTheChildren()
    {
        var tree = Couple();
        foreach (var xref in new[] { "@I5@", "@I3@", "@I4@" })
        {
            tree.AddChild(tree.GetFamily("@F1@")!, Person(xref));
        }

        Assert.Equal(["@I5@", "@I3@", "@I4@"], References(tree));
        Assert.Equal(["@I5@", "@I3@", "@I4@"], Xrefs(tree.ChildrenOf(Person("@I1@"))));
    }

    [Fact]
    public void AddChildTwiceAddsNothing()
    {
        var tree = Couple();
        var family = tree.GetFamily("@F1@")!;
        var link = tree.AddChild(family, Person("@I3@"));
        Assert.Same(link, tree.AddChild(family, Person("@I3@")));
        Assert.Equal(["@I3@"], References(tree));
        Assert.Single(tree.GetIndividual("@I3@")!.ChildOfFamilies);
        Assert.Single(tree.ChildrenOf(Person("@I1@")));
    }

    [Fact]
    public void AddChildKeepsAnExistingLink()
    {
        var tree = Couple();
        var link = new ChildFamilyLink { FamilyXref = "@F1@", Pedigree = GedcomEnumValue.Parse<Pedigree>("ADOPTED") };
        tree.GetIndividual("@I3@")!.ChildOfFamilies.Add(link);
        tree.UpdateIndividual(tree.GetIndividual("@I3@")!);

        Assert.Same(link, tree.AddChild(tree.GetFamily("@F1@")!, Person("@I3@")));
        Assert.Single(tree.GetIndividual("@I3@")!.ChildOfFamilies);
        Assert.Equal(["@I3@"], References(tree));
    }

    [Fact]
    public void AddChildDoesNotRepeatAReferenceAddedDirectly()
    {
        var tree = Couple();
        tree.GetFamily("@F1@")!.Children.Add(new IndividualReference { Xref = "@I3@" });
        tree.AddChild(tree.GetFamily("@F1@")!, Person("@I3@"));
        Assert.Equal(["@I3@"], References(tree));
        Assert.Equal(["@I3@"], Xrefs(tree.ChildrenOf(Person("@I1@"))));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(40)] // enough links for the context to keep a set of them
    public void AddChildRestoresAMissingLink(int families)
    {
        var tree = Couple();
        for (var i = 2; i <= families; i++)
        {
            tree.AddFamily(TreeDocuments.NewFamily(string.Create(CultureInfo.InvariantCulture, $"@F{i}@"), null, null, "@I3@"));
        }

        var child = tree.GetIndividual("@I3@")!;
        var old = tree.AddChild(tree.GetFamily("@F1@")!, child);
        child.ChildOfFamilies.Remove(old);

        // Without UpdateIndividual: the links are read from the record.
        var link = tree.AddChild(tree.GetFamily("@F1@")!, child);
        Assert.NotSame(old, link);
        Assert.Contains(link, child.ChildOfFamilies);
        Assert.Equal(families, child.ChildOfFamilies.Count);
        Assert.Equal(["@I3@"], References(tree));
    }

    [Fact]
    public void AddChildToASecondFamily()
    {
        var tree = TreeDocuments.Create(
            ["@I1@", "@I2@", "@I3@", "@I4@", "@I5@"],
            TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@"),
            TreeDocuments.NewFamily("@F2@", "@I3@", "@I4@")).ToContext();
        tree.AddChild(tree.GetFamily("@F2@")!, Person("@I5@"));
        tree.AddChild(tree.GetFamily("@F1@")!, Person("@I5@"));
        Assert.Equal(["@I1@", "@I2@", "@I3@", "@I4@"], Xrefs(tree.ParentsOf(Person("@I5@"))));
    }

    [Fact]
    public void AddChildUsesTheRecordsInTheDocument()
    {
        var tree = Couple();
        var family = new Family { Xref = "@F1@" };
        var child = Person("@I3@");
        var link = tree.AddChild(family, child);
        Assert.Empty(family.Children);
        Assert.Empty(child.ChildOfFamilies);
        Assert.Equal(["@I3@"], References(tree));
        Assert.Same(link, Assert.Single(tree.GetIndividual("@I3@")!.ChildOfFamilies));
    }

    [Fact]
    public void AddChildWorksForAPersonWithManyFamilies()
    {
        var tree = Couple();
        for (var i = 2; i <= 41; i++)
        {
            var family = new Family { Xref = string.Create(CultureInfo.InvariantCulture, $"@F{i}@") };
            tree.AddFamily(family);
            tree.AddChild(family, Person("@I3@"));
            tree.AddChild(family, Person("@I3@"));
        }

        // A later edit through the context sees the links that AddChild made.
        tree.UpdateFamily(tree.GetFamily("@F41@")!);
        var links = tree.GetIndividual("@I3@")!.ChildOfFamilies.Select(l => l.FamilyXref).ToList();
        Assert.Equal(40, links.Count);
        Assert.Equal(40, links.Distinct().Count());
    }

    [Fact]
    public void AListReturnedBeforeAddChildDoesNotChange()
    {
        var tree = Couple();
        tree.AddChild(tree.GetFamily("@F1@")!, Person("@I3@"));
        var before = tree.ChildrenOf(Person("@I1@"));
        tree.AddChild(tree.GetFamily("@F1@")!, Person("@I4@"));
        Assert.Single(before);
        Assert.Equal(2, tree.ChildrenOf(Person("@I1@")).Count);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    public void AddChildRoundTrips(GedcomSpecVersion version)
    {
        var tree = Couple();
        tree.AddChild(tree.GetFamily("@F1@")!, Person("@I3@")).Pedigree = GedcomEnumValue.Parse<Pedigree>("ADOPTED");
        var text = GedcomDocumentWriter.WriteToString(tree.Document, new GedcomWriteOptions { TargetVersion = version }, out _);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var reopened = GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = true }).Document.ToContext();

        Assert.Equal(["@I3@"], References(reopened));
        var link = Assert.Single(reopened.GetIndividual("@I3@")!.ChildOfFamilies);
        Assert.Equal("@F1@", link.FamilyXref);
        Assert.Equal(Pedigree.Adopted, link.Pedigree?.Known);
    }

    [Fact]
    public void AddChildThrowsWhenAFamilyOrPersonIsMissing()
    {
        var tree = Couple();
        tree.AddFamily(TreeDocuments.NewFamily("@F2@", null, null, "@I9@"));
        var before = Text(tree);
        Assert.Throws<KeyNotFoundException>(() => tree.AddChild(new Family { Xref = "@F7@" }, Person("@I3@")));
        Assert.Throws<KeyNotFoundException>(() => tree.AddChild(new Family(), Person("@I3@")));
        Assert.Throws<KeyNotFoundException>(() => tree.AddChild(tree.GetFamily("@F1@")!, Person("@I7@")));
        Assert.Throws<KeyNotFoundException>(() => tree.AddChild(tree.GetFamily("@F1@")!, Person("@I9@"))); // only @F2@ names it
        Assert.Equal(before, Text(tree));
        Assert.Empty(tree.ChildrenOf(Person("@I1@")));
    }

    [Fact]
    public void AddChildThrowsForASpouseOfTheFamily()
    {
        var tree = Couple();
        var family = tree.GetFamily("@F1@")!;
        var before = Text(tree);
        Assert.Equal("child", Assert.Throws<ArgumentException>(() => tree.AddChild(family, Person("@I1@"))).ParamName);
        Assert.Throws<ArgumentException>(() => tree.AddChild(family, Person("@I2@")));
        Assert.Equal(before, Text(tree));

        family.Husband = new IndividualReference { Xref = "@I3@" }; // without UpdateFamily
        before = Text(tree);
        Assert.Throws<ArgumentException>(() => tree.AddChild(family, Person("@I3@")));
        Assert.Equal(before, Text(tree));
    }

    [Fact]
    public void AddChildThrowsForNull()
    {
        var tree = Couple();
        Assert.Equal("family", Assert.Throws<ArgumentNullException>(() => tree.AddChild(null!, Person("@I3@"))).ParamName);
        Assert.Equal("child", Assert.Throws<ArgumentNullException>(() => tree.AddChild(tree.GetFamily("@F1@")!, null!)).ParamName);
    }
}
