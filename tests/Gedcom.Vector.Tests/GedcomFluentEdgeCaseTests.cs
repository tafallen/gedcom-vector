using System;
using System.Collections.Generic;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Xunit;

namespace Gedcom.Vector.Tests;

public class GedcomFluentEdgeCaseTests
{
    [Fact]
    public void AnselDecoderMultipleCombiningMarksCoverage()
    {
        // Decode string with multiple ANSEL combining marks
        string latin1String = "\xE1\xE2\xE8a"; // 3 combining marks before 'a'
        string decoded = AnselDecoder.Decode(latin1String);
        Assert.NotNull(decoded);
    }

    [Fact]
    public void GedcomTreeContextThrowsOnNullArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new GedcomTreeContext(null!));
        Assert.Throws<ArgumentNullException>(() => ((GedcomDocument)null!).ToContext());

        var tree = new GedcomDocument().ToContext();

        Assert.Throws<ArgumentNullException>(() => tree.GetIndividual(null!));
        Assert.Throws<ArgumentNullException>(() => tree.GetFamily(null!));
        Assert.Throws<ArgumentNullException>(() => tree.GetMultimedia(null!));
        Assert.Throws<ArgumentNullException>(() => tree.ChildrenOf(null!));
        Assert.Throws<ArgumentNullException>(() => tree.SpousesOf(null!));
        Assert.Throws<ArgumentNullException>(() => tree.ParentsOf(null!));
        Assert.Throws<ArgumentNullException>(() => tree.MediaFor(null!));
        Assert.Throws<ArgumentNullException>(() => tree.AddIndividual(null!));
        Assert.Throws<ArgumentNullException>(() => tree.UpdateIndividual(null!));
        Assert.Throws<ArgumentNullException>(() => tree.DeleteIndividual(null!));
        Assert.Throws<ArgumentNullException>(() => tree.AddFamily(null!));
        Assert.Throws<ArgumentNullException>(() => tree.UpdateFamily(null!));
        Assert.Throws<ArgumentNullException>(() => tree.DeleteFamily(null!));
    }

    [Fact]
    public void GedcomTreeContextHandlesUnknownXrefs()
    {
        var tree = new GedcomDocument().ToContext();

        Assert.Null(tree.GetIndividual("@UNKNOWN@"));
        Assert.Null(tree.GetFamily("@UNKNOWN@"));
        Assert.Null(tree.GetMultimedia("@UNKNOWN@"));
        Assert.Empty(tree.MediaFor("@UNKNOWN@"));
        Assert.False(tree.DeleteIndividual("@UNKNOWN@"));
        Assert.False(tree.DeleteFamily("@UNKNOWN@"));
        Assert.Throws<KeyNotFoundException>(() => tree.UpdateIndividual(new Individual { Xref = "@NO@" }));
        Assert.Throws<KeyNotFoundException>(() => tree.UpdateIndividual(new Individual()));
        Assert.Throws<KeyNotFoundException>(() => tree.UpdateFamily(new Family { Xref = "@NO@" }));
        Assert.Throws<KeyNotFoundException>(() => tree.UpdateFamily(new Family()));
    }

    [Fact]
    public void GedcomTreeContextFullMutationAndLookupCoverage()
    {
        var document = TreeDocuments.Create(["@I1@", "@I2@", "@I3@"], TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@", "@I3@"));
        var tree = document.ToContext();
        var father = tree.GetIndividual("@I1@")!;
        var mother = tree.GetIndividual("@I2@")!;
        var child = tree.GetIndividual("@I3@")!;

        Assert.Same(mother, Assert.Single(tree.SpousesOf(father)));
        Assert.Same(father, Assert.Single(tree.SpousesOf(mother)));
        Assert.Equal([father, mother], tree.ParentsOf(child));

        Assert.True(tree.DeleteFamily("@F1@"));
        Assert.Empty(tree.ParentsOf(child));
        Assert.Empty(tree.ChildrenOf(father));

        var partner = new Individual { Xref = "@I4@" };
        tree.AddIndividual(partner);
        tree.AddFamily(TreeDocuments.NewFamily("@F2@", "@I1@", "@I4@", "@I3@"));

        Assert.NotNull(tree.GetFamily("@F2@"));
        Assert.Same(partner, Assert.Single(tree.SpousesOf(father)));
        Assert.Equal([father, partner], tree.ParentsOf(child));
    }
}
