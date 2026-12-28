using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Xunit;

namespace Gedcom.Vector.Tests;

public class GedcomBranchCoverageTests
{
    [Fact]
    public void AnselDecoderPendingMarksOverflowBranchCoverage()
    {
        // Add 5 combining diacritics to test PendingMarks overflow list
        byte[] anselBytes = new byte[]
        {
            0xE1, 0xE2, 0xE3, 0xE4, 0xE5, (byte)'a'
        };

        string decoded = AnselDecoder.Decode(System.Text.Encoding.Latin1.GetString(anselBytes));
        Assert.NotNull(decoded);

        // Test trailing combining marks without base char
        byte[] trailingMarks = new byte[] { (byte)'a', 0xE1, 0xE2 };
        string decodedTrailing = AnselDecoder.Decode(System.Text.Encoding.Latin1.GetString(trailingMarks));
        Assert.NotNull(decodedTrailing);
    }

    [Fact]
    public void GedcomTreeContextDeletionAndUnlinkingBranchCoverage()
    {
        var document = TreeDocuments.Create(["@I1@", "@I2@", "@I3@"], TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@", "@I3@"));
        var tree = document.ToContext();
        var mother = tree.GetIndividual("@I2@")!;
        var child = tree.GetIndividual("@I3@")!;

        Assert.True(tree.DeleteIndividual("@I1@"));
        Assert.Same(mother, Assert.Single(tree.ParentsOf(child)));

        Assert.True(tree.DeleteIndividual("@I2@"));
        Assert.Empty(tree.ParentsOf(child));

        Assert.True(tree.DeleteFamily("@F1@"));
        Assert.Null(tree.GetFamily("@F1@"));
        Assert.Same(child, Assert.Single(document.Individuals));
    }

    [Fact]
    public void GedcomTreeContextUnlinkedQueriesBranchCoverage()
    {
        var tree = TreeDocuments.Create(["@I1@", "@I2@"], TreeDocuments.NewFamily("@F1@", null, null)).ToContext();

        foreach (var individual in new[] { tree.GetIndividual("@I1@")!, new Individual { Xref = "@I99@" }, new Individual() })
        {
            Assert.Empty(tree.ChildrenOf(individual));
            Assert.Empty(tree.SpousesOf(individual));
            Assert.Empty(tree.ParentsOf(individual));
            Assert.Empty(tree.MediaFor(individual.Xref));
        }
    }
}
