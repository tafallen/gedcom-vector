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
        var alice = new Individual { Xref = tree.NewXref<Individual>(), Names = { new PersonalName { Value = "Alice /Doe/" } } };
        tree.AddIndividual(alice);
        if (tree.GetFamily("@F1@") is { } family)
        {
            tree.AddChild(family, alice); // also links Alice back to the family
        }

        var photo = new MultimediaRecord { Xref = tree.NewXref<MultimediaRecord>() };
        photo.Files.Add(new MultimediaFile { Path = "alice.jpg", Format = "image/jpeg" }); // "jpg" in a 5.5.1 document
        tree.AddMultimedia(photo);
        alice.Media.Add(new MultimediaLink { MultimediaXref = photo.Xref });

        var register = new SourceRecord { Xref = tree.NewXref<SourceRecord>(), Title = "Parish register" };
        tree.AddSource(register);
        alice.Citations.Add(new SourceCitation { SourceXref = register.Xref, Page = "12" });

        tree.DeleteIndividual("@I1@"); // the family stays, without its husband

        // 3. The edited document, ready to write
        Console.WriteLine(new GedcomExportWriter().WriteToString(tree.Document));
    }
}
