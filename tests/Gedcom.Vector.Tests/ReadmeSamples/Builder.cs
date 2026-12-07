using Gedcom.Vector;
using Gedcom.Vector.Builder;
using Gedcom.Vector.Model;

namespace ReadmeSamples;

internal static class Builder
{
    public static void Run()
    {
        GedcomDocument document = new GedcomBuilder()
            .AddIndividual("@I1@", "John", "Doe", Sex.Male)
                .WithBirth("1 JAN 1900", "New York, USA")
                .WithDeath("1 JAN 1980", "Boston, USA")
            .AddIndividual("@I2@", "Jane", "Smith", Sex.Female)
                .WithBirth("1 JUN 1905")
            .AddFamily("@F1@", "@I1@", "@I2@")
                .WithMarriage("1 JUN 1925", "Chicago, USA")
                .WithChild("@I3@")
            .AddIndividual("@I3@", "Bobby", "Doe", Sex.Male)
            .AddMultimedia("@M1@", title: "Wedding", filePath: "wedding.jpg", format: "jpg")
                .LinkTo("@F1@")
            .Build();

        Console.WriteLine(new GedcomExportWriter().WriteToString(document));
    }
}
