using Gedcom.Vector;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;

namespace ReadmeSamples;

internal static class ImportAndExport
{
    public static void Run()
    {
        // --- IMPORT (the version, 5.5.1 or 7.0, and the encoding are detected) ---
        using var input = File.OpenRead("family.ged");
        GedcomDocument document = new GedcomImportAdapter().Parse(input);

        Console.WriteLine($"Specification version: {document.SourceVersion}"); // Gedcom551 or Gedcom70
        Console.WriteLine($"Read {document.Individuals.Count} individuals and {document.Families.Count} families.");

        foreach (var diagnostic in document.Diagnostics)
        {
            Console.WriteLine(diagnostic); // problems are reported here, not thrown
        }

        // --- EXPORT in the version the document was read in ---
        var writer = new GedcomExportWriter();
        using var sameVersion = File.Create("output.ged");
        writer.Write(document, sameVersion);

        // --- EXPORT as GEDCOM 7.0, with a report of every change and loss ---
        using var output7 = File.Create("output_7_0.ged");
        GedcomWriteResult result = writer.Write(
            document, output7, new GedcomWriteOptions { TargetVersion = GedcomSpecVersion.Gedcom70 });

        foreach (var entry in result.Conversion?.Entries ?? [])
        {
            Console.WriteLine($"{entry.RecordXref} {entry.TagPath}: {entry.Action}");
        }
    }
}
