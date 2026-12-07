using Gedcom.Vector;
using Gedcom.Vector.Model;

namespace ReadmeSamples;

internal static class TreeContext
{
    public static void Run()
    {
        using var input = File.OpenRead("family.ged");
        GedcomTreeContext tree = new GedcomImportAdapter().Parse(input).ToContext();

        // 1. O(1) relationship queries
        if (tree.GetIndividual("@I1@") is { } father)
        {
            foreach (Individual child in tree.ChildrenOf(father))
            {
                Console.WriteLine($"Child: {child.Names.FirstOrDefault()?.GivenName}");
            }

            foreach (Individual spouse in tree.SpousesOf(father))
            {
                Console.WriteLine($"Spouse: {spouse.Names.FirstOrDefault()?.GivenName}");
            }
        }

        // 2. Edits that keep the index and the document in step
        tree.AddIndividual(new Individual { Xref = "@I4@", Names = { new PersonalName { Value = "Alice /Doe/" } } });
        if (tree.GetFamily("@F1@") is { } family)
        {
            family.Children.Add(new IndividualReference { Xref = "@I4@" });
            tree.UpdateFamily(family); // also links Alice back to the family
        }

        tree.DeleteIndividual("@I1@"); // the family stays, without its husband

        // 3. The edited document, ready to write
        Console.WriteLine(new GedcomExportWriter().WriteToString(tree.Document));
    }
}
