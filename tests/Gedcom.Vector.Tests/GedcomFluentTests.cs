using Gedcom.Vector.Model;
using Xunit;

namespace Gedcom.Vector.Tests;

public class GedcomFluentTests
{
    [Fact]
    public void TreeContextQueriesRelationshipsCorrectly()
    {
        var document = TreeDocuments.Create(["@I1@", "@I2@", "@I3@"], TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@", "@I3@"));
        document.Multimedia.Add(new MultimediaRecord { Xref = "@M1@" });
        document.Individuals[0].Media.Add(new MultimediaLink { MultimediaXref = "@M1@" });

        var tree = document.ToContext();

        Assert.Same(document, tree.Document);
        var john = tree.GetIndividual("@I1@");
        var jane = tree.GetIndividual("@I2@");
        var bobby = tree.GetIndividual("@I3@");
        Assert.Same(document.Individuals[0], john);
        Assert.Same(document.Individuals[1], jane);
        Assert.Same(document.Individuals[2], bobby);
        Assert.Same(document.Families[0], tree.GetFamily("@F1@"));
        Assert.Same(document.Multimedia[0], tree.GetMultimedia("@M1@"));

        Assert.Same(jane, Assert.Single(tree.SpousesOf(john!)));
        Assert.Same(john, Assert.Single(tree.SpousesOf(jane!)));
        Assert.Same(bobby, Assert.Single(tree.ChildrenOf(john!)));
        Assert.Equal([john!, jane!], tree.ParentsOf(bobby!));
        Assert.Same(document.Multimedia[0], Assert.Single(tree.MediaFor("@I1@")));
    }
}
