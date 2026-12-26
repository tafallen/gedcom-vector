using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Gedcom.Vector;

/// <summary>
/// Extension methods for registering GEDCOM parsing and exporting services with Dependency Injection.
/// </summary>
public static class GedcomServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IGedcomImportAdapter"/> and <see cref="IGedcomExportWriter"/> with the service collection.
    /// </summary>
    /// <param name="services">The service collection to register the services in.</param>
    /// <param name="configuration">The application configuration to bind configuration settings from.</param>
    /// <returns>The updated service collection.</returns>
    public static IServiceCollection AddGedcomImport(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var builder = services.AddOptions<GedcomImportOptions>()
            .Bind(configuration.GetSection(GedcomImportOptions.SectionName));
        return Register(services, builder);
    }

    /// <summary>
    /// Registers <see cref="IGedcomImportAdapter"/> and <see cref="IGedcomExportWriter"/> with the service collection,
    /// configuring <see cref="GedcomImportOptions"/> in code.
    /// </summary>
    /// <param name="services">The service collection to register the services in.</param>
    /// <param name="configure">The delegate that configures the import options.</param>
    /// <returns>The updated service collection.</returns>
    public static IServiceCollection AddGedcomImport(this IServiceCollection services, Action<GedcomImportOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var builder = services.AddOptions<GedcomImportOptions>()
            .Configure(configure);
        return Register(services, builder);
    }

    private static IServiceCollection Register(IServiceCollection services, OptionsBuilder<GedcomImportOptions> builder)
    {
        builder
            .Validate(o => o.MaxFileSizeBytes > 0, "GedcomImport:MaxFileSizeBytes must be a positive number of bytes.")
            .Validate(o => o.MaxDiagnostics > 0, "GedcomImport:MaxDiagnostics must be a positive number.")
            .Validate(o => o.MaxDegreeOfParallelism >= 0, "GedcomImport:MaxDegreeOfParallelism must be zero or a positive number.")
            .Validate(o => GedcomEncodingDetector.TryResolve(o.EncodingName, out _), "GedcomImport:EncodingName must be " + GedcomEncodingDetector.AcceptedNames)
            .ValidateOnStart();

        // Built here, not by the container: without logging it would pick the parameterless constructor and ignore the options.
        services.AddSingleton<IGedcomImportAdapter>(provider => new GedcomImportAdapter(
            provider.GetService<ILogger<GedcomImportAdapter>>() ?? NullLogger<GedcomImportAdapter>.Instance,
            provider.GetRequiredService<IOptions<GedcomImportOptions>>()));
        services.AddSingleton<IGedcomExportWriter, GedcomExportWriter>();
        return services;
    }
}
