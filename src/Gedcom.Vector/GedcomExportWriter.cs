using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gedcom.Vector;

/// <inheritdoc />
/// <remarks>The class is sealed: to replace or wrap it, implement <see cref="IGedcomExportWriter"/>.</remarks>
public sealed partial class GedcomExportWriter : IGedcomExportWriter
{
    private readonly ILogger<GedcomExportWriter> _logger;

    /// <summary>Gets the most bytes <see cref="WriteAsync"/> keeps in one memory buffer before it starts another. Only tests change it.</summary>
    internal int MaxBufferLength { get; init; } = SegmentedWriteBuffer.DefaultSegmentLength;

    /// <summary>
    /// Initializes a new instance of the <see cref="GedcomExportWriter"/> class that does not log.
    /// </summary>
    public GedcomExportWriter()
        : this(NullLogger<GedcomExportWriter>.Instance)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="GedcomExportWriter"/> class.
    /// </summary>
    /// <param name="logger">The logger; each completed write logs one summary of counts to it.</param>
    public GedcomExportWriter(ILogger<GedcomExportWriter> logger)
    {
        _logger = logger ?? NullLogger<GedcomExportWriter>.Instance;
    }

    /// <inheritdoc />
    public GedcomWriteResult Write(GedcomDocument document, Stream output, GedcomWriteOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(output);
        return Written(document, GedcomDocumentWriter.Write(document, output, options));
    }

    /// <inheritdoc />
    public async Task<GedcomWriteResult> WriteAsync(GedcomDocument document, Stream output, GedcomWriteOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(output);
        cancellationToken.ThrowIfCancellationRequested();

        using var buffer = new SegmentedWriteBuffer(MaxBufferLength);
        var result = GedcomDocumentWriter.Write(document, buffer, options);

        // Checks the token before it copies anything.
        await buffer.WriteToAsync(output, cancellationToken).ConfigureAwait(false);
        return Written(document, result);
    }

    /// <inheritdoc />
    public string WriteToString(GedcomDocument document) => WriteToString(document, null, out _);

    /// <inheritdoc />
    public string WriteToString(GedcomDocument document, GedcomWriteOptions? options) => WriteToString(document, options, out _);

    /// <inheritdoc />
    public string WriteToString(GedcomDocument document, GedcomWriteOptions? options, out GedcomWriteResult result)
    {
        ArgumentNullException.ThrowIfNull(document);
        var text = GedcomDocumentWriter.WriteToString(document, options, out result);
        Written(document, result);
        return text;
    }

    private GedcomWriteResult Written(GedcomDocument document, GedcomWriteResult result)
    {
        LogWritten(
            document.IndividualsOrNull?.Count ?? 0,
            document.FamiliesOrNull?.Count ?? 0,
            result.Diagnostics.Count,
            result.Conversion?.Entries.Count ?? 0);
        return result;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Wrote GEDCOM output: {IndividualCount} individuals, {FamilyCount} families, {DiagnosticCount} diagnostics, {ConversionEntryCount} conversion entries")]
    private partial void LogWritten(int individualCount, int familyCount, int diagnosticCount, int conversionEntryCount);
}
