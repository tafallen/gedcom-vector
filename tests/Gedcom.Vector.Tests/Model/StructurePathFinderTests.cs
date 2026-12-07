using Gedcom.Vector.Model;
using Xunit;

namespace Gedcom.Vector.Tests.Model;

public class StructurePathFinderTests
{
    private static readonly string[] Expected =
        ["_R", "_R._A", "_R._A._B", "_R._A._B._C", "_R._A.?", "_R._D", "_R._A", "_R._A._E"];

    private static GedcomStructure Tree()
    {
        var root = GedcomStructure.ParseGedcomText("0 _R\n1 _A\n2 _B\n3 _C\n2 _X\n1 _D\n1 _A\n2 _E\n", GedcomSpecVersion.Gedcom551);
        root.Children[0].Children[1].Tag = "NOT/SAFE";
        return root;
    }

    private static IEnumerable<GedcomStructure> InFileOrder(GedcomStructure root) =>
        root.Children.SelectMany(InFileOrder).Prepend(root);

    [Fact]
    public void FindsEveryPathInOneWalk()
    {
        var root = Tree();
        var all = InFileOrder(root).ToList();
        var finder = new StructurePathFinder(root);

        // Each is asked for twice, as a structure with two reported lines is.
        Assert.Equal(Expected, all.Select(structure =>
        {
            var path = finder.Find(structure);
            Assert.Equal(path, finder.Find(structure));
            return path;
        }));
        Assert.Equal(all.Count, finder.Visited);
    }

    [Fact]
    public void FindsAStructureWithoutTheOnesBeforeIt()
    {
        var root = Tree();

        Assert.Equal(Expected, InFileOrder(root).Select(structure => new StructurePathFinder(root).Find(structure)));
    }
}
