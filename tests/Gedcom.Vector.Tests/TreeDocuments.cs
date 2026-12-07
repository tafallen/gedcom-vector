using System.Linq;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Tests;

/// <summary>Builds small documents by hand for the tree context tests, with the links set in both directions.</summary>
internal static class TreeDocuments
{
    public static Family NewFamily(string xref, string? husband, string? wife, params string[] children)
    {
        var family = new Family
        {
            Xref = xref,
            Husband = husband is null ? null : new IndividualReference { Xref = husband },
            Wife = wife is null ? null : new IndividualReference { Xref = wife },
        };
        family.Children.AddRange(children.Select(child => new IndividualReference { Xref = child }));
        return family;
    }

    public static GedcomDocument Create(string[] individuals, params Family[] families)
    {
        var document = new GedcomDocument();
        document.Families.AddRange(families);
        foreach (var xref in individuals)
        {
            var individual = new Individual { Xref = xref };
            individual.SpouseOfFamilies.AddRange(families
                .Where(f => f.Husband?.Xref == xref || f.Wife?.Xref == xref)
                .Select(f => new SpouseFamilyLink { FamilyXref = f.Xref }));
            individual.ChildOfFamilies.AddRange(families
                .Where(f => f.Children.Any(c => c.Xref == xref))
                .Select(f => new ChildFamilyLink { FamilyXref = f.Xref }));
            document.Individuals.Add(individual);
        }

        return document;
    }
}
