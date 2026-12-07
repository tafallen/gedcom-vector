using Gedcom.Vector;
using Microsoft.Extensions.DependencyInjection;

namespace ReadmeSamples;

internal static class DependencyInjection
{
    public static void Run()
    {
        var services = new ServiceCollection();
        services.AddGedcomImport(options => options.MaxFileSizeBytes = 20_000_000);

        using var provider = services.BuildServiceProvider();
        var importer = provider.GetRequiredService<IGedcomImportAdapter>();
        var exporter = provider.GetRequiredService<IGedcomExportWriter>();

        using var upload = File.OpenRead("family.ged");
        Console.WriteLine(exporter.WriteToString(importer.Parse(upload)));
    }
}
