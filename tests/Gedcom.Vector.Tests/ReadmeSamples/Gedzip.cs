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

        // 2. Unpack the photos and documents that the document names into a folder
        GedzipAdapter.ExtractMedia(gdzInput, document, "family_tree");

        // 3. Write a GEDZIP archive with them. Its gedcom.ged is always GEDCOM 7.0; a 5.5.1 document is converted.
        using var gdzOutput = File.Create("exported_tree.gdz");
        GedzipWriteResult result = GedzipAdapter.CreateGedzipWithMedia(
            document, new GedcomExportWriter(), gdzOutput, GedzipMediaOptions.FromFolder("family_tree"));
        foreach (GedzipMediaItem item in result.Media)
        {
            if (item.Status == GedzipMediaStatus.NotFound)
            {
                Console.WriteLine($"Not in the archive: {item.Path}");
            }
        }

        // 4. Or write one that holds only the GEDCOM file
        using var gedcomOnly = File.Create("gedcom_only.gdz");
        GedzipAdapter.CreateGedzip(document, new GedcomExportWriter(), gedcomOnly);
    }
}
