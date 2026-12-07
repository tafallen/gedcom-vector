using Gedcom.Vector;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace Gedcom.Vector.Tests.Gedcom;

public class GedcomServiceCollectionExtensionsTests
{
    [Fact]
    public void AddGedcomImportRegistersAdapterAsSingleton()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddGedcomImport(new ConfigurationBuilder().Build());
        var provider = services.BuildServiceProvider();

        var adapter1 = provider.GetRequiredService<IGedcomImportAdapter>();
        var adapter2 = provider.GetRequiredService<IGedcomImportAdapter>();

        Assert.IsType<GedcomImportAdapter>(adapter1);
        Assert.Same(adapter1, adapter2);
    }

    [Fact]
    public void AddGedcomImportBindsMaxFileSizeBytesFromConfiguration()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["GedcomImport:MaxFileSizeBytes"] = "12345" })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.AddGedcomImport(configuration);

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<GedcomImportOptions>>().Value;

        Assert.Equal(12345, options.MaxFileSizeBytes);
    }

    [Fact]
    public void AddGedcomImportZeroOrNegativeMaxFileSizeBytesFailsValidationOnStart()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["GedcomImport:MaxFileSizeBytes"] = "0" })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.AddGedcomImport(configuration);

        using var provider = services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<GedcomImportOptions>>().Value);
    }

    [Fact]
    public void AddGedcomImportNoSectionKeepsDefaults()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddGedcomImport(new ConfigurationBuilder().Build());

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<GedcomImportOptions>>().Value;

        Assert.Equal(100L * 1024 * 1024, options.MaxFileSizeBytes);
        Assert.Equal(10_000, options.MaxDiagnostics);
    }

    [Fact]
    public void AddGedcomImportNonNumericValueThrowsOnAccess()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["GedcomImport:MaxFileSizeBytes"] = "abc" })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddGedcomImport(configuration);

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<GedcomImportOptions>>();

        Assert.Throws<InvalidOperationException>(() => options.Value);
    }

    [Fact]
    public void AddGedcomImportActionSetsOptions()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddGedcomImport(o => o.MaxFileSizeBytes = 42);

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<GedcomImportOptions>>().Value;
        var adapter1 = provider.GetRequiredService<IGedcomImportAdapter>();
        var adapter2 = provider.GetRequiredService<IGedcomImportAdapter>();

        Assert.Equal(42, options.MaxFileSizeBytes);
        Assert.Same(adapter1, adapter2);
        Assert.Same(provider.GetRequiredService<IGedcomExportWriter>(), provider.GetRequiredService<IGedcomExportWriter>());
    }

    [Fact]
    public void AddGedcomImportRegistersTheExportWriterWithItsLogger()
    {
        var logger = new CapturingLogger<GedcomExportWriter>();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ILogger<GedcomExportWriter>>(logger);
        services.AddGedcomImport(new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();

        var writer = provider.GetRequiredService<IGedcomExportWriter>();
        var text = writer.WriteToString(new GedcomDocument());

        Assert.IsType<GedcomExportWriter>(writer);
        Assert.EndsWith("0 TRLR\r\n", text, StringComparison.Ordinal);
        Assert.Single(logger.Messages);
    }

    [Fact]
    public void AddGedcomImportResolvesTheExportWriterWithoutLogging()
    {
        var services = new ServiceCollection();
        services.AddGedcomImport(new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();

        Assert.IsType<GedcomExportWriter>(provider.GetRequiredService<IGedcomExportWriter>());
    }

    [Fact]
    public void AddGedcomImportAppliesTheOptionsWithoutLogging()
    {
        var services = new ServiceCollection();
        services.AddGedcomImport(o => o.MaxFileSizeBytes = 1);
        using var provider = services.BuildServiceProvider();
        using var stream = new MemoryStream("0 HEAD\n0 TRLR\n"u8.ToArray());

        var document = provider.GetRequiredService<IGedcomImportAdapter>().Parse(stream);

        Assert.Equal(GedcomDiagnosticCode.FileTooLarge, Assert.Single(document.Diagnostics).Code);
    }

    [Fact]
    public void AddGedcomImportValidatesTheOptionsWithoutLogging()
    {
        var services = new ServiceCollection();
        services.AddGedcomImport(o => o.MaxDiagnostics = 0);
        using var provider = services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IGedcomImportAdapter>());
    }

    [Fact]
    public void AddGedcomImportRegistersTheAdapterWithItsLogger()
    {
        var logger = new CapturingLogger<GedcomImportAdapter>();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ILogger<GedcomImportAdapter>>(logger);
        services.AddGedcomImport(new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();
        using var stream = new MemoryStream("0 HEAD\n0 TRLR\n"u8.ToArray());

        provider.GetRequiredService<IGedcomImportAdapter>().Parse(stream);

        Assert.Single(logger.Messages);
    }

    [Fact]
    public void AddGedcomImportConfigurationNullServicesThrowsArgumentNullException()
    {
        IServiceCollection services = null!;

        Assert.Throws<ArgumentNullException>(() => services.AddGedcomImport(new ConfigurationBuilder().Build()));
    }

    [Fact]
    public void AddGedcomImportNullConfigurationThrowsArgumentNullException()
    {
        var services = new ServiceCollection();

        Assert.Throws<ArgumentNullException>(() => services.AddGedcomImport((IConfiguration)null!));
    }

    [Fact]
    public void AddGedcomImportActionNullServicesThrowsArgumentNullException()
    {
        IServiceCollection services = null!;

        Assert.Throws<ArgumentNullException>(() => services.AddGedcomImport(o => o.MaxFileSizeBytes = 1));
    }

    [Fact]
    public void AddGedcomImportNullConfigureThrowsArgumentNullException()
    {
        var services = new ServiceCollection();

        Assert.Throws<ArgumentNullException>(() => services.AddGedcomImport((Action<GedcomImportOptions>)null!));
    }

    [Fact]
    public void AddGedcomImportActionZeroSizeFailsValidation()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddGedcomImport(o => o.MaxFileSizeBytes = 0);

        using var provider = services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<GedcomImportOptions>>().Value);
    }

    [Fact]
    public void MaxDiagnosticsIsBoundAndValidated()
    {
        using var valid = ProviderWithMaxDiagnostics("7");
        valid.GetRequiredService<IStartupValidator>().Validate();
        Assert.Equal(7, valid.GetRequiredService<IOptions<GedcomImportOptions>>().Value.MaxDiagnostics);

        using var invalid = ProviderWithMaxDiagnostics("0");
        var exception = Assert.Throws<OptionsValidationException>(() => invalid.GetRequiredService<IStartupValidator>().Validate());
        Assert.Contains("GedcomImport:MaxDiagnostics", exception.Message, StringComparison.Ordinal);
    }

    private static ServiceProvider ProviderWithMaxDiagnostics(string value)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["GedcomImport:MaxDiagnostics"] = value })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddGedcomImport(configuration);
        return services.BuildServiceProvider();
    }
}
