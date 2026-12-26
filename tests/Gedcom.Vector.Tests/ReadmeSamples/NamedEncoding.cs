using Gedcom.Vector;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace ReadmeSamples;

internal static class NamedEncoding
{
    public static void Run()
    {
        // An adapter for this one file, not for every file
        var options = Options.Create(new GedcomImportOptions { EncodingName = "windows-1250" });
        var importer = new GedcomImportAdapter(NullLogger<GedcomImportAdapter>.Instance, options);

        using var input = File.OpenRead("central_european.ged");
        var document = importer.Parse(input);
        Console.WriteLine(document.Individuals[0].Names[0].Surname); // show some names before you save

        using var repaired = File.Create("repaired.ged"); // written in UTF-8, so any program reads it
        new GedcomExportWriter().Write(document, repaired);
    }
}
