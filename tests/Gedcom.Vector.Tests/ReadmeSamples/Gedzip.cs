using Gedcom.Vector;
using Gedcom.Vector.Gedzip;
using Gedcom.Vector.Model;

namespace ReadmeSamples;

internal static class Gedzip
{
    public static void Run()
    {
        // 1. Read the GEDCOM file inside a GEDZIP archive
        using var gdzInput = File.OpenRead("family_tree.gdz");
        GedcomDocument document = GedzipAdapter.ParseGedzip(gdzInput, new GedcomImportAdapter());

        // 2. Write a GEDZIP archive. Its gedcom.ged is always GEDCOM 7.0; a 5.5.1 document is converted.
        using var gdzOutput = File.Create("exported_tree.gdz");
        GedzipAdapter.CreateGedzip(document, new GedcomExportWriter(), gdzOutput);
    }
}
