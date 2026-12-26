using System.IO.Compression;
using System.Text;
using Gedcom.Vector.Conversion;
using Gedcom.Vector.Gedzip;
using Gedcom.Vector.Model;
using Gedcom.Vector.Tests.Writing;
using Gedcom.Vector.Writing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Gedcom.Vector.Tests;

/// <summary><see cref="GedcomImportOptions.EncodingName"/>, from the options to the document.</summary>
public class EncodingNameOptionTests
{
    private const string ValidationMessage =
        "GedcomImport:EncodingName must be ANSEL, UTF-8 or the .NET name of an encoding with one byte per character, such as windows-1250.";

    private static readonly byte[] Bytes = Windows1250(
        "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR ANSI\n0 @I1@ INDI\n1 NAME Živa /Černič Šuštar/\n0 TRLR\n");

    [Fact]
    public void EncodingNameDefaultsToNull() => Assert.Null(new GedcomImportOptions().EncodingName);

    [Fact]
    public void ParseUsesTheName() => AssertRightName(Adapter("windows-1250").Parse(new MemoryStream(Bytes)));

    [Theory]
    [InlineData(int.MaxValue)]
    [InlineData(1)] // too small for the file, which is then read from the stream directly
    public async Task ParseAsyncUsesTheName(int maxBufferLength)
    {
        var adapter = new GedcomImportAdapter(NullLogger<GedcomImportAdapter>.Instance, Named("windows-1250")) { MaxBufferLength = maxBufferLength };

        AssertRightName(await adapter.ParseAsync(new MemoryStream(Bytes)));
    }

    [Fact]
    public async Task ParseParallelAsyncUsesTheNameForEveryFile()
    {
        var documents = await Adapter("windows-1250").ParseParallelAsync(Enumerable.Range(0, 16).Select(_ => new MemoryStream(Bytes)));

        Assert.Equal(16, documents.Length);
        Assert.All(documents, AssertRightName);
    }

    [Fact]
    public void ParseGedzipUsesTheName()
    {
        using var archive = new MemoryStream();
        using (var zip = new ZipArchive(archive, ZipArchiveMode.Create, leaveOpen: true))
        using (var entry = zip.CreateEntry("gedcom.ged").Open())
        {
            entry.Write(Bytes);
        }

        archive.Position = 0;
        AssertRightName(GedzipAdapter.ParseGedzip(archive, Adapter("windows-1250")));
    }

    [Theory]
    [InlineData("shift_jis")]
    [InlineData("cp1250")]
    public void TheAdapterRefusesAName(string name)
    {
        var exception = Assert.Throws<ArgumentException>(() => Adapter(name));

        Assert.Equal("options", exception.ParamName);
        Assert.StartsWith(
            "GedcomImportOptions.EncodingName '" + name + "' is not an encoding this library reads. Use ANSEL, UTF-8 or the .NET name of an encoding with one byte per character, such as windows-1250.",
            exception.Message,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StartupRefusesAName(bool fromConfiguration)
    {
        var services = new ServiceCollection();
        if (fromConfiguration)
        {
            services.AddGedcomImport(Configuration("cp1250"));
        }
        else
        {
            services.AddGedcomImport(o => o.EncodingName = "cp1250");
        }

        using var provider = services.BuildServiceProvider();

        var exception = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IStartupValidator>().Validate());
        Assert.Contains(ValidationMessage, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheNameBindsFromConfiguration()
    {
        var services = new ServiceCollection();
        services.AddGedcomImport(Configuration("windows-1250"));
        using var provider = services.BuildServiceProvider();

        AssertRightName(provider.GetRequiredService<IGedcomImportAdapter>().Parse(new MemoryStream(Bytes)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void ABlankNameIsNotSet(string? name)
    {
        var services = new ServiceCollection();
        services.AddGedcomImport(Configuration(name));
        using var provider = services.BuildServiceProvider();

        var document = provider.GetRequiredService<IGedcomImportAdapter>().Parse(new MemoryStream(Bytes));

        Assert.Equal("Èerniè Šuštar", document.Individuals[0].Names[0].Surname);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("nonsense")]
    public void LaterChangesToTheOptionsHaveNoEffect(string? later)
    {
        var options = Named("windows-1250");
        var adapter = new GedcomImportAdapter(NullLogger<GedcomImportAdapter>.Instance, options);

        options.Value.EncodingName = later;

        AssertRightName(adapter.Parse(new MemoryStream(Bytes)));
    }

    [Fact]
    public void SavingRepairsTheFile()
    {
        var document = Adapter("windows-1250").Parse(new MemoryStream(Bytes));

        using var saved = new MemoryStream();
        new GedcomExportWriter().Write(document, saved);

        Assert.Contains("1 CHAR UTF-8", Encoding.UTF8.GetString(saved.ToArray()), StringComparison.Ordinal);
        saved.Position = 0;
        AssertRightName(new GedcomImportAdapter().Parse(saved));
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    public void ConversionKeepsTheText(GedcomSpecVersion target)
    {
        var document = Adapter("windows-1250").Parse(new MemoryStream(Bytes));

        AssertRightName(GedcomVersionConverter.Convert(document, target, default).Document);
        AssertRightName(WriterTestHelper.Read(GedcomDocumentWriter.WriteToString(document, new GedcomWriteOptions { TargetVersion = target }, out _)));
    }

    // The test makes Windows-1250 bytes before the library, which registers this too, is used.
    private static byte[] Windows1250(string text)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(1250).GetBytes(text);
    }

    private static IOptions<GedcomImportOptions> Named(string? name) => Options.Create(new GedcomImportOptions { EncodingName = name });

    private static GedcomImportAdapter Adapter(string? name) => new(NullLogger<GedcomImportAdapter>.Instance, Named(name));

    private static IConfiguration Configuration(string? name) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["GedcomImport:EncodingName"] = name }).Build();

    private static void AssertRightName(GedcomDocument document)
    {
        var name = Assert.Single(Assert.Single(document.Individuals).Names);
        Assert.Equal(("Živa", "Černič Šuštar"), (name.GivenName, name.Surname));
    }
}
