using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Xunit;

namespace Gedcom.Vector.Tests;

public class GedcomMutableContextTests
{
    private static GedcomDocument OneFamily() =>
        TreeDocuments.Create(["@I1@", "@I2@", "@I3@"], TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@", "@I3@"));

    private static Individual Person(string xref) => new() { Xref = xref };

    private static IEnumerable<string> Xrefs(IEnumerable<GedcomRecord> records) => records.Select(r => r.Xref);

    private static IEnumerable<string?> SpouseLinks(GedcomTreeContext tree, string xref) =>
        tree.GetIndividual(xref)!.SpouseOfFamilies.Select(l => l.FamilyXref);

    private static IEnumerable<string?> ChildLinks(GedcomTreeContext tree, string xref) =>
        tree.GetIndividual(xref)!.ChildOfFamilies.Select(l => l.FamilyXref);

    private static GedcomDocument Read(string content)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(content));
        return GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = true }).Document;
    }

    // Everything the queries say, as text.
    private static string Describe(GedcomTreeContext tree, IEnumerable<string> xrefs)
    {
        var text = new StringBuilder();
        foreach (var xref in xrefs)
        {
            var person = Person(xref);
            text.Append(CultureInfo.InvariantCulture, $"{xref} {tree.GetIndividual(xref) is not null}")
                .Append(" C ").AppendJoin(',', Xrefs(tree.ChildrenOf(person)))
                .Append(" S ").AppendJoin(',', Xrefs(tree.SpousesOf(person)))
                .Append(" P ").AppendJoin(',', Xrefs(tree.ParentsOf(person)))
                .Append('\n');
        }

        return text.ToString();
    }

    // Every family member has exactly one link back, and every link has its member. Only the first of several records with
    // one xref counts for families; a later individual must have no links at all.
    private static void AssertLinksConsistent(GedcomDocument document)
    {
        var fromFamilies = document.Families.DistinctBy(f => f.Xref).SelectMany(f =>
            new[] { f.Husband?.Xref, f.Wife?.Xref }.OfType<string>().Distinct().Select(x => $"S {x} {f.Xref}")
                .Concat(f.Children.Select(c => $"C {c.Xref} {f.Xref}").Distinct()));
        var known = Xrefs(document.Individuals).ToHashSet();
        var fromIndividuals = document.Individuals.SelectMany(i =>
            i.SpouseOfFamilies.Select(l => $"S {i.Xref} {l.FamilyXref}")
                .Concat(i.ChildOfFamilies.Select(l => $"C {i.Xref} {l.FamilyXref}")));
        Assert.Equal(
            fromFamilies.Where(x => known.Contains(x.Split(' ')[1])).Order(StringComparer.Ordinal),
            fromIndividuals.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void AddIndividualAddsToIndexAndDocument()
    {
        var document = new GedcomDocument();
        var tree = document.ToContext();
        var person = Person("@I1@");

        tree.AddIndividual(person);

        Assert.Same(person, Assert.Single(document.Individuals));
        Assert.Same(person, tree.GetIndividual("@I1@"));
    }

    [Fact]
    public void AddIndividualBecomesVisibleToFamiliesThatNameIt()
    {
        var tree = TreeDocuments.Create(["@I1@"], TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@", "@I4@", "@I3@")).ToContext();
        var father = tree.GetIndividual("@I1@")!;
        Assert.Empty(tree.ChildrenOf(father));

        var mother = Person("@I2@");
        var child = Person("@I3@");
        var elder = Person("@I4@");
        tree.AddIndividual(mother);
        tree.AddIndividual(child);
        tree.AddIndividual(elder);

        Assert.Equal([mother], tree.SpousesOf(father));
        Assert.Equal([elder, child], tree.ChildrenOf(father));
        Assert.Equal([father, mother], tree.ParentsOf(child));
        Assert.Equal(["@I4@", "@I3@"], tree.GetFamily("@F1@")!.Children.Select(c => c.Xref));
        AssertLinksConsistent(tree.Document);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IndividualsAndFamiliesAddedInEitherOrderAreLinkedBothWays(bool familiesFirst)
    {
        var document = new GedcomDocument();
        var tree = document.ToContext();
        Individual[] people = [Person("@I1@"), Person("@I2@"), Person("@I3@")];
        Family[] families =
        [
            TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@", "@I3@", "@I3@"),
            TreeDocuments.NewFamily("@F2@", "@I3@", "@I3@"),
            TreeDocuments.NewFamily("@F3@", "@I1@", null, "@I3@"),
        ];

        if (familiesFirst)
        {
            Array.ForEach(families, tree.AddFamily);
        }

        Array.ForEach(people, tree.AddIndividual);
        if (!familiesFirst)
        {
            Array.ForEach(families, tree.AddFamily);
        }

        AssertLinksConsistent(document);
        var reread = Read(new GedcomExportWriter().WriteToString(document));
        AssertLinksConsistent(reread);
        Assert.Equal(["@F1@", "@F3@"], SpouseLinks(reread.ToContext(), "@I1@"));
        Assert.Equal(["@F1@"], SpouseLinks(reread.ToContext(), "@I2@"));
        Assert.Equal(["@F2@"], SpouseLinks(reread.ToContext(), "@I3@"));
        Assert.Equal(["@F1@", "@F3@"], ChildLinks(reread.ToContext(), "@I3@"));
    }

    [Fact]
    public void AddIndividualAddsTheMissingLinksOnly()
    {
        var tree = new GedcomDocument().ToContext();
        tree.AddFamily(TreeDocuments.NewFamily("@F1@", "@I1@", null, "@I2@"));
        tree.AddFamily(TreeDocuments.NewFamily("@F2@", "@I1@", null, "@I1@"));
        var person = Person("@I1@");
        var spouse = new SpouseFamilyLink { FamilyXref = "@F2@" };
        var child = new ChildFamilyLink { FamilyXref = "@F2@", PedigreePhrase = "kept" };
        var other = new ChildFamilyLink { FamilyXref = "@F9@" };
        person.SpouseOfFamilies.Add(spouse);
        person.ChildOfFamilies.AddRange([child, other]);

        tree.AddIndividual(person);

        Assert.Equal(["@F2@", "@F1@"], SpouseLinks(tree, "@I1@"));
        Assert.Same(spouse, person.SpouseOfFamilies[0]);
        Assert.Equal([child, other], person.ChildOfFamilies);
    }

    [Fact]
    public void AnIndividualAddedInPlaceOfARemovedOneIsLinkedToTheFirstFamilyOfAnXref()
    {
        // The second F1 is ignored, as in the queries.
        var document = OneFamily();
        document.Families.Add(TreeDocuments.NewFamily("@F1@", null, "@I3@"));
        document.Individuals.RemoveAt(2);
        var tree = document.ToContext();

        tree.AddIndividual(Person("@I3@"));

        Assert.Equal(["@F1@"], ChildLinks(tree, "@I3@"));
        Assert.Empty(SpouseLinks(tree, "@I3@"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("@VOID@")]
    [InlineData("@I1@")]
    [InlineData("@F1@")]
    [InlineData("@M1@")]
    [InlineData("@S1@")]
    [InlineData("@X1@")]
    public void AddsRejectAnUnusableOrTakenXrefAndChangeNothing(string xref)
    {
        var document = OneFamily();
        document.Multimedia.Add(new MultimediaRecord { Xref = "@M1@" });
        document.Sources.Add(new SourceRecord { Xref = "@S1@" });
        document.ExtensionRecords.Add(new ExtensionRecord { Structure = new GedcomStructure { Tag = "_X", Xref = "@X1@" } });
        var tree = document.ToContext();
        var before = Describe(tree, ["@I1@", "@I2@", "@I3@"]);
        var person = Person(xref);
        person.Names.Add(new PersonalName { Value = "Secret /Name/" });

        var individualError = Assert.Throws<ArgumentException>(() => tree.AddIndividual(person));
        Assert.Throws<ArgumentException>(() => tree.AddFamily(TreeDocuments.NewFamily(xref, "@I3@", null, "@I1@")));

        Assert.DoesNotContain("Secret", individualError.Message, StringComparison.Ordinal);
        Assert.Equal(3, document.Individuals.Count);
        Assert.Single(document.Families);
        Assert.Equal(before, Describe(tree, ["@I1@", "@I2@", "@I3@"]));
        AssertLinksConsistent(document);
    }

    [Fact]
    public void UpdateIndividualReplacesTheRecordEverywhere()
    {
        var document = TreeDocuments.Create(
            ["@I1@", "@I2@", "@I3@"],
            TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@", "@I3@"),
            TreeDocuments.NewFamily("@F2@", "@I1@", null, "@I3@"));
        var tree = document.ToContext();
        var mother = Person("@I2@");
        var child = Person("@I3@");
        var oldChildren = tree.ChildrenOf(mother);

        tree.UpdateIndividual(mother);
        tree.UpdateIndividual(child);

        Assert.Same(mother, document.Individuals[1]);
        Assert.Same(child, document.Individuals[2]);
        Assert.Same(child, tree.GetIndividual("@I3@"));
        Assert.Same(child, Assert.Single(tree.ChildrenOf(mother)));
        Assert.Same(child, Assert.Single(tree.ChildrenOf(document.Individuals[0])));
        Assert.Same(mother, Assert.Single(tree.SpousesOf(document.Individuals[0])));
        Assert.Contains(mother, tree.ParentsOf(child));
        Assert.NotSame(child, Assert.Single(oldChildren));
        Assert.Empty(child.ChildOfFamilies);
        Assert.Equal("@I3@", Assert.Single(document.Families[0].Children).Xref);
    }

    [Fact]
    public void DeleteIndividualKeepsLinksConsistent()
    {
        var document = TreeDocuments.Create(
            ["@I1@", "@I2@", "@I3@"],
            TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@", "@I3@"),
            TreeDocuments.NewFamily("@F2@", "@I2@", "@I1@"),
            TreeDocuments.NewFamily("@F3@", null, null, "@I1@", "@I2@", "@I1@"));
        document.Families.Add(TreeDocuments.NewFamily("", "@I1@", null, "@I1@"));
        document.Individuals[1].Associations.Add(new Association { IndividualXref = "@I1@" });
        var tree = document.ToContext();

        Assert.True(tree.DeleteIndividual("@I1@"));
        Assert.False(tree.DeleteIndividual("@I1@"));

        Assert.Null(tree.GetIndividual("@I1@"));
        Assert.Equal(["@I2@", "@I3@"], Xrefs(document.Individuals));
        Assert.Equal(4, document.Families.Count);
        Assert.All(document.Families, f =>
        {
            Assert.NotEqual("@I1@", f.Husband?.Xref);
            Assert.NotEqual("@I1@", f.Wife?.Xref);
            Assert.DoesNotContain(f.Children, c => c.Xref == "@I1@");
        });
        Assert.Equal("@I2@", document.Families[0].Wife?.Xref);
        Assert.Equal("@I1@", document.Individuals[0].Associations[0].IndividualXref);
        Assert.Empty(tree.SpousesOf(tree.GetIndividual("@I2@")!));
        Assert.Equal(["@I2@"], Xrefs(tree.ParentsOf(tree.GetIndividual("@I3@")!)));
        AssertLinksConsistent(document);

        // The xref is free again, and the new individual does not inherit the old relationships.
        tree.AddIndividual(Person("@I1@"));
        AssertLinksConsistent(document);
        Assert.Empty(tree.ChildrenOf(Person("@I1@")));
        Assert.Empty(tree.ParentsOf(Person("@I1@")));
    }

    [Fact]
    public void AReaddedIndividualHasNoOldLinks()
    {
        var document = TreeDocuments.Create(
            ["@I1@", "@I2@", "@I3@"],
            TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@", "@I3@"),
            TreeDocuments.NewFamily("@F2@", "@I2@", null, "@I1@"));
        var deleted = document.Individuals[0];

        // Links to a family that is not in the document, and to one that does not name the individual.
        deleted.SpouseOfFamilies.Add(new SpouseFamilyLink { FamilyXref = "@F9@" });
        deleted.ChildOfFamilies.Add(new ChildFamilyLink { FamilyXref = "@F8@" });
        document.Families.Add(TreeDocuments.NewFamily("@F3@", "@I2@", null));
        deleted.ChildOfFamilies.Add(new ChildFamilyLink { FamilyXref = "@F3@" });
        var tree = document.ToContext();

        Assert.True(tree.DeleteIndividual("@I1@"));

        Assert.Equal(["@F9@"], deleted.SpouseOfFamilies.Select(l => l.FamilyXref));
        Assert.Equal(["@F8@", "@F3@"], deleted.ChildOfFamilies.Select(l => l.FamilyXref));

        tree.AddIndividual(deleted);

        Assert.Equal(["@F9@"], SpouseLinks(tree, "@I1@"));
        Assert.Equal(["@F8@", "@F3@"], ChildLinks(tree, "@I1@"));
        Assert.Empty(tree.SpousesOf(deleted));
        Assert.Empty(tree.ParentsOf(deleted));
        Assert.Empty(tree.ChildrenOf(deleted));
        Assert.Equal(["@F1@", "@F2@"], SpouseLinks(tree, "@I2@"));
        Assert.Equal(["@F1@"], ChildLinks(tree, "@I3@"));
    }

    [Fact]
    public void AReaddedFamilyLinksItsMembersAgain()
    {
        var document = TreeDocuments.Create(["@I1@", "@I2@", "@I3@"], TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@", "@I3@"));
        var family = document.Families[0];
        var tree = document.ToContext();

        Assert.True(tree.DeleteFamily("@F1@"));
        Assert.Empty(SpouseLinks(tree, "@I1@"));
        Assert.Empty(ChildLinks(tree, "@I3@"));

        // The family still names its members, so adding it again gives them back their links, once each.
        tree.AddFamily(family);

        Assert.Equal(["@F1@"], SpouseLinks(tree, "@I1@"));
        Assert.Equal(["@F1@"], SpouseLinks(tree, "@I2@"));
        Assert.Equal(["@F1@"], ChildLinks(tree, "@I3@"));
        Assert.Equal(["@I3@"], Xrefs(tree.ChildrenOf(document.Individuals[0])));
        Assert.Equal(["@I1@", "@I2@"], Xrefs(tree.ParentsOf(document.Individuals[2])));
        AssertLinksConsistent(document);
    }

    [Fact]
    public void AddFamilyAddsTheMissingLinksOnly()
    {
        var document = TreeDocuments.Create(["@I1@", "@I2@", "@I3@"]);
        var pedigree = new ChildFamilyLink { FamilyXref = "@F1@", PedigreePhrase = "kept" };
        document.Individuals[2].ChildOfFamilies.Add(pedigree);
        var tree = document.ToContext();
        var family = TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@", "@I3@", "@VOID@", "@I3@", "@GONE@");

        tree.AddFamily(family);

        Assert.Same(family, Assert.Single(document.Families));
        Assert.Same(family, tree.GetFamily("@F1@"));
        Assert.Equal(["@F1@"], SpouseLinks(tree, "@I1@"));
        Assert.Equal(["@F1@"], SpouseLinks(tree, "@I2@"));
        Assert.Same(pedigree, Assert.Single(document.Individuals[2].ChildOfFamilies));
        Assert.Equal(["@I3@"], Xrefs(tree.ChildrenOf(document.Individuals[0])));
        Assert.Equal(["@I1@", "@I2@"], Xrefs(tree.ParentsOf(document.Individuals[2])));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UpdateFamilyKeepsLinksConsistentInBothDirections(bool inPlace)
    {
        var document = TreeDocuments.Create(
            ["@I1@", "@I2@", "@I3@", "@I4@", "@I5@"],
            TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@", "@I3@", "@I4@"));
        var kept = document.Individuals[2].ChildOfFamilies[0];
        kept.PedigreePhrase = "kept";
        var tree = document.ToContext();
        var family = inPlace ? document.Families[0] : new Family { Xref = "@F1@" };

        // I2 leaves, I5 comes in as wife, I3 stays, and I4 goes from child to husband in place of I1.
        family.Husband = new IndividualReference { Xref = "@I4@" };
        family.Wife = new IndividualReference { Xref = "@I5@" };
        family.Children.Clear();
        family.Children.Add(new IndividualReference { Xref = "@I3@" });
        tree.UpdateFamily(family);
        tree.UpdateFamily(family);

        Assert.Same(family, Assert.Single(document.Families));
        Assert.Same(family, tree.GetFamily("@F1@"));
        Assert.Same(kept, Assert.Single(document.Individuals[2].ChildOfFamilies));
        AssertLinksConsistent(document);
        Assert.Equal(["@F1@"], SpouseLinks(tree, "@I4@"));
        Assert.Empty(ChildLinks(tree, "@I4@"));
        Assert.Equal(["@I4@", "@I5@"], Xrefs(tree.ParentsOf(Person("@I3@"))));
        Assert.Empty(tree.ChildrenOf(Person("@I1@")));
        Assert.Empty(tree.SpousesOf(Person("@I2@")));
    }

    [Fact]
    public void UpdateFamilyRemovesLinksOfMembersItNeverIndexed()
    {
        var document = TreeDocuments.Create(
            ["@I1@", "@I2@", "@I3@", "@I4@", "@I5@"],
            TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@", "@I3@"));
        var tree = document.ToContext();
        var family = document.Families[0];

        // Edited in place and then indexed again by Refresh, so the context never saw I1 and I3 leave.
        family.Husband = new IndividualReference { Xref = "@I4@" };
        family.Children.Clear();
        family.Children.Add(new IndividualReference { Xref = "@I5@" });
        tree.Refresh();
        tree.UpdateFamily(family);

        Assert.Empty(SpouseLinks(tree, "@I1@"));
        Assert.Empty(ChildLinks(tree, "@I3@"));
        Assert.Equal(["@F1@"], SpouseLinks(tree, "@I4@"));
        Assert.Equal(["@F1@"], ChildLinks(tree, "@I5@"));
        AssertLinksConsistent(document);
    }

    [Fact]
    public void UpdateFamilyKeepsDocumentOrderForANewMember()
    {
        var document = TreeDocuments.Create(
            ["@I1@", "@I2@", "@I3@", "@I4@"],
            TreeDocuments.NewFamily("@F1@", null, null, "@I2@"),
            TreeDocuments.NewFamily("@F2@", null, null, "@I3@"),
            TreeDocuments.NewFamily("@F3@", "@I1@", null, "@I4@"));
        var tree = document.ToContext();

        tree.UpdateFamily(TreeDocuments.NewFamily("@F2@", "@I1@", null, "@I3@"));
        tree.UpdateFamily(TreeDocuments.NewFamily("@F1@", "@I1@", null, "@I2@"));

        Assert.Equal(["@I2@", "@I3@", "@I4@"], Xrefs(tree.ChildrenOf(Person("@I1@"))));
    }

    [Fact]
    public void DeleteFamilyRemovesEveryLinkToIt()
    {
        var document = OneFamily();
        document.Individuals.Add(Person("@I4@"));
        // A link the family does not return.
        document.Individuals[3].SpouseOfFamilies.Add(new SpouseFamilyLink { FamilyXref = "@F1@" });
        document.Individuals[3].ChildOfFamilies.Add(new ChildFamilyLink { FamilyXref = "@F2@" });
        var tree = document.ToContext();

        Assert.True(tree.DeleteFamily("@F1@"));
        Assert.False(tree.DeleteFamily("@F1@"));

        Assert.Null(tree.GetFamily("@F1@"));
        Assert.Empty(document.Families);
        Assert.Equal(4, document.Individuals.Count);
        Assert.All(document.Individuals, i => Assert.Empty(i.SpouseOfFamilies));
        Assert.Equal("@F2@", Assert.Single(document.Individuals.SelectMany(i => i.ChildOfFamilies)).FamilyXref);
        Assert.Empty(tree.SpousesOf(Person("@I1@")));
        Assert.Empty(tree.ChildrenOf(Person("@I1@")));
        Assert.Empty(tree.ParentsOf(Person("@I3@")));
    }

    [Fact]
    public void ParentsOfCoversEveryFamilyOfAnAdoptedChild()
    {
        var tree = TreeDocuments.Create(
            ["@I1@", "@I2@", "@I3@", "@I4@"],
            TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@", "@I4@"),
            TreeDocuments.NewFamily("@F2@", "@I3@", "@I2@", "@I4@")).ToContext();

        Assert.Equal(["@I1@", "@I2@", "@I3@"], Xrefs(tree.ParentsOf(Person("@I4@"))));
    }

    [Fact]
    public void ChildrenOfIsDistinctAcrossFamilies()
    {
        var many = Enumerable.Range(10, 40).Select(i => string.Create(CultureInfo.InvariantCulture, $"@I{i}@")).ToArray();
        var tree = TreeDocuments.Create(
            ["@I1@", "@I2@", "@I3@", .. many],
            TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@", many),
            TreeDocuments.NewFamily("@F2@", "@I1@", "@I2@", [many[39], "@I3@", many[0]])).ToContext();

        Assert.Equal([.. many, "@I3@"], Xrefs(tree.ChildrenOf(Person("@I1@"))));
        Assert.Equal(["@I2@"], Xrefs(tree.SpousesOf(Person("@I1@"))));
    }

    [Fact]
    public void ChildrenOfIsDistinctWithinAFamily()
    {
        var tree = TreeDocuments.Create(
            ["@I1@", "@I2@", "@I3@"],
            TreeDocuments.NewFamily("@F1@", "@I1@", "@I1@", "@I2@", "@I3@", "@I2@")).ToContext();

        Assert.Equal(["@I2@", "@I3@"], Xrefs(tree.ChildrenOf(Person("@I1@"))));
        Assert.Empty(tree.SpousesOf(Person("@I1@")));
    }

    [Fact]
    public void ADanglingSpouseIsSkipped()
    {
        var tree = TreeDocuments.Create(
            ["@I2@", "@I3@"],
            TreeDocuments.NewFamily("@F1@", "@GONE@", "@I2@", "@I3@", "@LOST@")).ToContext();

        Assert.Empty(tree.SpousesOf(Person("@I2@")));
        Assert.Equal(["@I2@"], Xrefs(tree.ParentsOf(Person("@I3@"))));
        Assert.Equal(["@I3@"], Xrefs(tree.ChildrenOf(Person("@I2@"))));
        Assert.Null(tree.GetIndividual("@GONE@"));
    }

    [Fact]
    public void QueriesAreStaleButDoNotThrowAfterDirectEdits()
    {
        var document = OneFamily();
        var tree = document.ToContext();
        var before = Describe(tree, ["@I1@", "@I2@", "@I3@", "@I4@"]);

        document.Individuals.RemoveAt(0);
        document.Individuals.Add(Person("@I4@"));
        document.Families[0].Husband = null;
        document.Families[0].Children.Clear();
        document.Families[0].Children.Add(new IndividualReference { Xref = "@I4@" });

        Assert.Equal(before, Describe(tree, ["@I1@", "@I2@", "@I3@", "@I4@"]));
    }

    [Fact]
    public void RefreshSeesDirectListEdits()
    {
        var document = OneFamily();
        var tree = document.ToContext();

        document.Individuals.RemoveAt(0);
        document.Individuals.Add(Person("@I4@"));
        document.Families.Add(TreeDocuments.NewFamily("@F2@", "@I2@", null, "@I4@"));
        document.Multimedia.Add(new MultimediaRecord { Xref = "@M1@" });
        Assert.Null(tree.GetFamily("@F2@"));
        Assert.Null(tree.GetMultimedia("@M1@"));
        tree.Refresh();

        Assert.Null(tree.GetIndividual("@I1@"));
        Assert.Same(document.Families[1], tree.GetFamily("@F2@"));
        Assert.Same(document.Multimedia[0], tree.GetMultimedia("@M1@"));
        Assert.Equal(["@I3@", "@I4@"], Xrefs(tree.ChildrenOf(Person("@I2@"))));
        Assert.Equal(["@I2@"], Xrefs(tree.ParentsOf(Person("@I3@"))));
    }

    [Fact]
    public void UpdatesThrowWhenTheRecordWasRemovedDirectly()
    {
        var document = OneFamily();
        var tree = document.ToContext();
        document.Individuals.RemoveAt(0);
        document.Families.Clear();

        Assert.Throws<KeyNotFoundException>(() => tree.UpdateIndividual(Person("@I1@")));
        Assert.Throws<KeyNotFoundException>(() => tree.UpdateFamily(TreeDocuments.NewFamily("@F1@", "@I3@", null)));

        Assert.Equal(["@I2@"], Xrefs(tree.SpousesOf(Person("@I1@"))));
        Assert.Empty(document.Individuals[1].SpouseOfFamilies);
    }

    [Fact]
    public void ContextQueriesAllocateNothingOnASingleFamily()
    {
        var document = OneFamily();
        var tree = document.ToContext();
        var other = document.ToContext();
        var father = document.Individuals[0];
        _ = other.ChildrenOf(father);

        // The list is ready when the context is: the first query on it allocates nothing either.
        var before = GC.GetAllocatedBytesForCurrentThread();
        var children = tree.ChildrenOf(father);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
        Assert.Same(children, tree.ChildrenOf(father));
        Assert.Same(children, tree.ChildrenOf(document.Individuals[1]));
    }

    [Fact]
    public void AQueryResultCannotBeUsedToChangeTheContext()
    {
        var document = TreeDocuments.Create(
            ["@I1@", "@I2@", "@I3@", "@I4@"],
            TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@", "@I3@", "@GONE@", "@I4@"));
        var tree = document.ToContext();
        var before = Describe(tree, ["@I1@", "@I2@", "@I3@", "@I4@"]);

        // The list of children is kept for later calls; every other query makes a new one.
        var children = tree.ChildrenOf(document.Individuals[0]);
        Assert.Same(children, tree.ChildrenOf(document.Individuals[0]));
        Assert.Equal(["@I3@", "@I4@"], Xrefs(children));
        Assert.False(children is List<Individual> or Individual[]);
        var asList = Assert.IsAssignableFrom<IList<Individual>>(children);
        Assert.True(asList.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => asList[0] = document.Individuals[0]);
        Assert.Throws<NotSupportedException>(asList.Clear);

        Assert.NotSame(tree.SpousesOf(document.Individuals[0]), tree.SpousesOf(document.Individuals[0]));
        Assert.NotSame(tree.ParentsOf(document.Individuals[2]), tree.ParentsOf(document.Individuals[2]));
        Assert.Equal(before, Describe(tree, ["@I1@", "@I2@", "@I3@", "@I4@"]));
    }

    [Fact]
    public void DeletingInsideAForeachOverAQueryWorks()
    {
        var document = TreeDocuments.Create(
            ["@I1@", "@I2@", "@I3@", "@I4@"],
            TreeDocuments.NewFamily("@F1@", "@I1@", null, "@I2@", "@I3@", "@I4@"));
        var tree = document.ToContext();
        var children = tree.ChildrenOf(document.Individuals[0]);

        foreach (var child in children)
        {
            Assert.True(tree.DeleteIndividual(child.Xref));
        }

        Assert.Equal(["@I2@", "@I3@", "@I4@"], Xrefs(children));
        Assert.Empty(tree.ChildrenOf(document.Individuals[0]));
        Assert.Empty(document.Families[0].Children);
    }

    [Fact]
    public void MediaForCoversEveryRecordTypeWithMediaLinks()
    {
        var document = OneFamily();
        document.Sources.Add(new SourceRecord { Xref = "@S1@" });
        document.Submitters.Add(new SubmitterRecord { Xref = "@U1@" });
        document.Multimedia.AddRange([new MultimediaRecord { Xref = "@M1@" }, new MultimediaRecord { Xref = "@M2@" }]);
        var tree = document.ToContext();
        var owners = new (string Xref, List<MultimediaLink> Media)[]
        {
            ("@I1@", document.Individuals[0].Media),
            ("@F1@", document.Families[0].Media),
            ("@S1@", document.Sources[0].Media),
            ("@U1@", document.Submitters[0].Media),
        };
        var birth = new IndividualEvent();
        birth.Detail.Media.Add(new MultimediaLink { MultimediaXref = "@M1@" });
        document.Individuals[1].Events.Add(birth);

        foreach (var (xref, media) in owners)
        {
            Assert.Empty(tree.MediaFor(xref));

            // The links are read at each call, so no Refresh is needed.
            foreach (var target in new[] { "@M2@", null, "@VOID@", "@GONE@", "@M1@", "@M2@" })
            {
                media.Add(new MultimediaLink { MultimediaXref = target });
            }

            Assert.Equal(["@M2@", "@M1@"], Xrefs(tree.MediaFor(xref)));
        }

        Assert.Empty(tree.MediaFor("@I2@"));
        Assert.Empty(tree.MediaFor("@M1@"));
    }

    [Fact]
    public void MediaForIsEmptyAfterDeleteIndividualAndDeleteFamily()
    {
        var document = TreeDocuments.Create(["@I1@", "@I2@"], TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@"));
        document.Multimedia.Add(new MultimediaRecord { Xref = "@M1@" });
        document.Individuals[0].Media.Add(new MultimediaLink { MultimediaXref = "@M1@" });
        document.Families[0].Media.Add(new MultimediaLink { MultimediaXref = "@M1@" });
        var tree = document.ToContext();

        Assert.Single(tree.MediaFor("@I1@"));
        tree.DeleteIndividual("@I1@");
        Assert.Empty(tree.MediaFor("@I1@"));
        Assert.Single(tree.MediaFor("@F1@"));

        tree.DeleteFamily("@F1@");
        Assert.Empty(tree.MediaFor("@F1@"));
        Assert.Same(document.Multimedia[0], tree.GetMultimedia("@M1@"));
    }

    [Fact]
    public void TheFirstOfTwoRecordsWithOneXrefIsUsed()
    {
        var document = Read(
            "0 HEAD\n1 GEDC\n2 VERS 7.0\n" +
            "0 @I1@ INDI\n1 NAME First\n0 @I1@ INDI\n1 NAME Second\n0 INDI\n1 NAME None\n0 @I2@ INDI\n" +
            "0 @F1@ FAM\n1 HUSB @I1@\n1 CHIL @I2@\n0 @F1@ FAM\n1 HUSB @I2@\n0 FAM\n1 HUSB @I2@\n1 CHIL @I1@\n" +
            "0 @X1@ FAM\n1 OBJE @M1@\n0 @X1@ INDI\n1 OBJE @M2@\n" +
            "0 @M1@ OBJE\n0 @M2@ OBJE\n0 TRLR\n");
        var tree = document.ToContext();

        Assert.Same(document.Individuals[0], tree.GetIndividual("@I1@"));
        Assert.Same(document.Families[0], tree.GetFamily("@F1@"));
        Assert.Null(tree.GetIndividual(""));
        Assert.Equal([document.Individuals[0]], tree.ParentsOf(Person("@I2@")));
        Assert.Empty(tree.ParentsOf(Person("@I1@")));
        Assert.Empty(tree.ChildrenOf(Person("@I2@")));
        Assert.Equal(["@M1@"], Xrefs(tree.MediaFor("@X1@")));
    }

    [Fact]
    public void ADuplicateTakesTheDeletedRecordsPlace()
    {
        var document = OneFamily();
        var secondPerson = Person("@I3@");
        var secondFamily = TreeDocuments.NewFamily("@F1@", "@I2@", null);
        document.Individuals.Add(secondPerson);
        document.Families.Add(secondFamily);
        var tree = document.ToContext();

        Assert.True(tree.DeleteIndividual("@I3@"));
        Assert.Same(secondPerson, tree.GetIndividual("@I3@"));
        Assert.Empty(tree.ParentsOf(secondPerson));

        Assert.True(tree.DeleteFamily("@F1@"));
        Assert.Same(secondFamily, tree.GetFamily("@F1@"));
        Assert.Equal([secondFamily], document.Families);
        AssertLinksConsistent(document);
    }

    // F2 stands between the first F1, which is empty, and two later ones.
    private static GedcomDocument FamilyBetweenDuplicates()
    {
        var document = TreeDocuments.Create(["@I1@", "@I2@", "@I3@", "@I4@", "@I5@"]);
        document.Families.AddRange([
            TreeDocuments.NewFamily("@F1@", null, null),
            TreeDocuments.NewFamily("@F2@", "@I1@", "@I4@", "@I2@"),
            TreeDocuments.NewFamily("@F1@", "@I1@", "@I5@", "@I3@", "@I2@"),
            TreeDocuments.NewFamily("@F1@", "@I1@", null)]);
        return document;
    }

    [Fact]
    public void ChildrenOfKeepsDocumentOrderWhenADuplicateFamilyIsPromoted()
    {
        var document = FamilyBetweenDuplicates();
        var tree = document.ToContext();

        Assert.True(tree.DeleteFamily("@F1@"));

        Assert.Equal(Xrefs(document.ToContext().ChildrenOf(Person("@I1@"))), Xrefs(tree.ChildrenOf(Person("@I1@"))));
        Assert.Equal(["@I3@", "@I2@"], Xrefs(tree.ChildrenOf(Person("@I1@"))));
    }

    [Fact]
    public void SpousesOfKeepsDocumentOrderWhenADuplicateFamilyIsPromoted()
    {
        var document = FamilyBetweenDuplicates();
        var tree = document.ToContext();

        Assert.True(tree.DeleteFamily("@F1@"));

        Assert.Equal(Xrefs(document.ToContext().SpousesOf(Person("@I1@"))), Xrefs(tree.SpousesOf(Person("@I1@"))));
        Assert.Equal(["@I5@", "@I4@"], Xrefs(tree.SpousesOf(Person("@I1@"))));
    }

    [Fact]
    public void ParentsOfKeepsDocumentOrderWhenADuplicateFamilyIsPromoted()
    {
        var document = FamilyBetweenDuplicates();
        var tree = document.ToContext();

        Assert.True(tree.DeleteFamily("@F1@"));

        Assert.Equal(Xrefs(document.ToContext().ParentsOf(Person("@I2@"))), Xrefs(tree.ParentsOf(Person("@I2@"))));
        Assert.Equal(["@I1@", "@I5@", "@I4@"], Xrefs(tree.ParentsOf(Person("@I2@"))));
    }

    [Fact]
    public void DuplicateFamiliesArePromotedInDocumentOrderIntoTheDeletedPlace()
    {
        var document = FamilyBetweenDuplicates();
        var (between, second, third) = (document.Families[1], document.Families[2], document.Families[3]);
        var tree = document.ToContext();

        Assert.True(tree.DeleteFamily("@F1@"));
        Assert.Same(second, tree.GetFamily("@F1@"));
        Assert.Equal([second, between, third], document.Families);

        Assert.True(tree.DeleteFamily("@F1@"));
        Assert.Same(third, tree.GetFamily("@F1@"));
        Assert.Equal([third, between], document.Families);
    }

    [Fact]
    public void UpdatingWithADuplicateAlreadyInTheDocumentDoesNotListItTwice()
    {
        var document = OneFamily();
        var second = Person("@I1@");
        document.Individuals.Add(second);
        var tree = document.ToContext();

        tree.UpdateIndividual(second);

        Assert.Equal(["@I1@", "@I2@", "@I3@"], Xrefs(document.Individuals));
        Assert.Same(second, document.Individuals[0]);
        Assert.Same(second, tree.GetIndividual("@I1@"));
    }

    [Fact]
    public void AddingRecordsOneByOneDoesNotReindexTheDocument()
    {
        const int Count = 20_000;
        string[] xrefs = [.. Enumerable.Range(0, Count).Select(i => string.Create(CultureInfo.InvariantCulture, $"@I{i}@"))];
        Family[] families = [.. Enumerable.Range(0, Count).Select(i => TreeDocuments.NewFamily(string.Create(CultureInfo.InvariantCulture, $"@F{i}@"), xrefs[i], null))];
        var tree = new GedcomDocument().ToContext();

        // One family names every individual as a child before any of them is added. Work per add that grew with the
        // document would allocate gigabytes here.
        tree.AddFamily(TreeDocuments.NewFamily("@P@", "@I0@", null, xrefs));
        var before = GC.GetAllocatedBytesForCurrentThread();
        foreach (var xref in xrefs)
        {
            tree.AddIndividual(Person(xref));
        }

        foreach (var family in families)
        {
            tree.AddFamily(family);
        }

        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, Count * 2000L);
        Assert.Equal(Count, tree.ChildrenOf(Person("@I0@")).Count);
    }

    [Fact]
    public void AddingManyFamiliesToOnePersonStaysLinear()
    {
        // A scan of the person's links per add takes about 14 seconds here; a lookup in a set takes well under one.
        const int Count = 60_000;
        Family[] families = [.. Enumerable.Range(0, Count).Select(i => TreeDocuments.NewFamily(string.Create(CultureInfo.InvariantCulture, $"@F{i}@"), "@I0@", null, "@C@"))];
        var tree = TreeDocuments.Create(["@I0@", "@C@"]).ToContext();

        var clock = System.Diagnostics.Stopwatch.StartNew();
        foreach (var family in families)
        {
            tree.AddFamily(family);
        }

        Assert.InRange(clock.ElapsedMilliseconds, 0, 3000);
        Assert.Equal(Count, tree.GetIndividual("@I0@")!.SpouseOfFamilies.Count);
        Assert.Equal(Count, tree.GetIndividual("@C@")!.ChildOfFamilies.Count);
    }

    [Fact]
    public void LinksOfAPersonWithManyFamiliesStayConsistentThroughEdits()
    {
        const int Count = 40;
        var document = TreeDocuments.Create(
            ["@I0@", "@I1@", "@C@"],
            [.. Enumerable.Range(0, Count).Select(i => TreeDocuments.NewFamily(string.Create(CultureInfo.InvariantCulture, $"@F{i}@"), "@I0@", null, "@C@"))]);
        var tree = document.ToContext();
        tree.AddFamily(TreeDocuments.NewFamily("@F40@", "@I0@", null, "@C@"));

        Assert.True(tree.DeleteFamily("@F3@"));
        tree.UpdateFamily(TreeDocuments.NewFamily("@F5@", "@I1@", null));
        tree.AddFamily(TreeDocuments.NewFamily("@F3@", "@I0@", null, "@C@"));
        tree.UpdateFamily(TreeDocuments.NewFamily("@F5@", "@I0@", null, "@C@"));

        Assert.Equal(Count + 1, SpouseLinks(tree, "@I0@").Count());
        Assert.Equal(Count + 1, ChildLinks(tree, "@C@").Count());
        Assert.Empty(SpouseLinks(tree, "@I1@"));
        AssertLinksConsistent(document);
    }

    [Fact]
    public void ADirectLinkEditFollowedByUpdateIndividualIsSeen()
    {
        const int Count = 40;
        var document = TreeDocuments.Create(
            ["@I0@"],
            [.. Enumerable.Range(0, Count).Select(i => TreeDocuments.NewFamily(string.Create(CultureInfo.InvariantCulture, $"@F{i}@"), "@I0@", null))]);
        var tree = document.ToContext();
        var person = tree.GetIndividual("@I0@")!;
        tree.AddFamily(TreeDocuments.NewFamily("@F40@", "@I0@", null));

        person.SpouseOfFamilies.RemoveAll(link => link.FamilyXref == "@F1@");
        tree.UpdateIndividual(person);
        tree.UpdateFamily(TreeDocuments.NewFamily("@F1@", "@I0@", null));

        Assert.Single(SpouseLinks(tree, "@I0@"), "@F1@");
        AssertLinksConsistent(document);
    }

    [Fact]
    public void AnyRowOfEditsLeavesTheContextEqualToAFreshOne()
    {
        // A fixed sequence, so a failure repeats.
        uint state = 12345;
        int Next(int limit)
        {
            state = (state * 1103515245u) + 12345u;
            return (int)((state >> 16) % (uint)limit);
        }

        string Xref(char kind, int count) => string.Create(CultureInfo.InvariantCulture, $"@{kind}{Next(count)}@");
        var all = Enumerable.Range(0, 12).Select(i => string.Create(CultureInfo.InvariantCulture, $"@I{i}@")).ToArray();
        Family RandomFamily(string xref) => TreeDocuments.NewFamily(
            xref,
            Next(4) == 0 ? null : Xref('I', 12),
            Next(4) == 0 ? null : Xref('I', 12),
            [.. Enumerable.Range(0, Next(4)).Select(_ => Xref('I', 12))]);

        var document = new GedcomDocument();
        var tree = document.ToContext();
        for (var step = 0; step < 3000; step++)
        {
            var person = Xref('I', 12);
            var family = Xref('F', 8);
            switch (Next(9))
            {
                case 0 when tree.GetIndividual(person) is null:
                    tree.AddIndividual(Person(person));
                    break;
                case 1 when tree.GetIndividual(person) is null:
                    // The new individual brings the links of the families that already name it.
                    tree.AddIndividual(TreeDocuments.Create([person], [.. document.Families.DistinctBy(f => f.Xref)]).Individuals[0]);
                    break;
                case 2:
                    Assert.Equal(tree.GetIndividual(person) is not null, tree.DeleteIndividual(person));
                    break;
                case 3 when tree.GetFamily(family) is null:
                    tree.AddFamily(RandomFamily(family));
                    break;
                case 4 when tree.GetFamily(family) is { } existing:
                    var changed = RandomFamily(family);
                    if (Next(2) == 0)
                    {
                        existing.Husband = changed.Husband;
                        existing.Wife = changed.Wife;
                        existing.Children.Clear();
                        existing.Children.AddRange(changed.Children);
                        changed = existing;
                    }

                    tree.UpdateFamily(changed);
                    break;
                case 5 when Next(3) == 0:
                    Assert.Equal(tree.GetFamily(family) is not null, tree.DeleteFamily(family));
                    break;
                case 6 when Next(3) == 0:
                    // A direct edit the context need not see: a later record with a taken xref is ignored until the
                    // earlier one is deleted.
                    if (tree.GetIndividual(person) is not null)
                    {
                        document.Individuals.Add(Person(person));
                    }

                    if (tree.GetFamily(family) is not null)
                    {
                        document.Families.Add(RandomFamily(family));
                    }

                    break;
                case 7 when tree.GetIndividual(person) is { } old:
                    // The old record, a new one, or a later one with the same xref that is already in the document.
                    var replacement = Next(3) switch
                    {
                        0 => old,
                        1 => Person(person),
                        _ => document.Individuals.Last(i => i.Xref == person),
                    };
                    if (replacement != old)
                    {
                        replacement.SpouseOfFamilies.AddRange(old.SpouseOfFamilies);
                        replacement.ChildOfFamilies.AddRange(old.ChildOfFamilies);
                    }

                    tree.UpdateIndividual(replacement);
                    break;
                case 8:
                    tree.Refresh();
                    break;
                default:
                    break;
            }

            var fresh = document.ToContext();
            Assert.Equal(Describe(fresh, all), Describe(tree, all));
            Assert.All(all, xref =>
            {
                Assert.Same(fresh.GetIndividual(xref), tree.GetIndividual(xref));
                Assert.Equal(fresh.ChildrenOf(Person(xref)), tree.ChildrenOf(Person(xref)));
                Assert.Equal(fresh.SpousesOf(Person(xref)), tree.SpousesOf(Person(xref)));
                Assert.Equal(fresh.ParentsOf(Person(xref)), tree.ParentsOf(Person(xref)));
            });
            AssertLinksConsistent(document);
        }
    }
}
