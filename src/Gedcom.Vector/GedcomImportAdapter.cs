using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Gedcom.Vector;

/// <inheritdoc />
public partial class GedcomImportAdapter : IGedcomImportAdapter
{
    private readonly ILogger<GedcomImportAdapter> _logger;
    private readonly GedcomImportOptions _options;
    private readonly GedcomReadOptions _readOptions;

    /// <summary>
    /// Initializes a new instance of the <see cref="GedcomImportAdapter"/> class with default settings.
    /// </summary>
    public GedcomImportAdapter()
        : this(NullLogger<GedcomImportAdapter>.Instance, Microsoft.Extensions.Options.Options.Create(new GedcomImportOptions()))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="GedcomImportAdapter"/> class.
    /// </summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="options">The configuration options.</param>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="GedcomImportOptions.MaxDiagnostics"/> is below 1.</exception>
    public GedcomImportAdapter(ILogger<GedcomImportAdapter> logger, IOptions<GedcomImportOptions> options)
    {
        _logger = logger ?? NullLogger<GedcomImportAdapter>.Instance;
        _options = options?.Value ?? new GedcomImportOptions();
        if (_options.MaxDiagnostics < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "GedcomImportOptions.MaxDiagnostics must be a positive number.");
        }

        _readOptions = new GedcomReadOptions { MaxDiagnostics = _options.MaxDiagnostics };
    }

    /// <inheritdoc />
    public GedcomDocument Parse(Stream gedcomFile)
    {
        ThrowIfNotSeekable(gedcomFile);
        return IsTooLarge(gedcomFile) ? TooLargeDocument() : Read(gedcomFile);
    }

    /// <inheritdoc />
    public async Task<GedcomDocument> ParseAsync(Stream gedcomFile, CancellationToken cancellationToken = default)
    {
        ThrowIfNotSeekable(gedcomFile);
        cancellationToken.ThrowIfCancellationRequested();
        if (IsTooLarge(gedcomFile))
        {
            return TooLargeDocument();
        }

        var length = gedcomFile.Length;
        if (length > Array.MaxLength)
        {
            return Read(gedcomFile);
        }

        using var buffer = new MemoryStream((int)length);
        gedcomFile.Position = 0;
        await gedcomFile.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return Read(buffer);
    }

    /// <inheritdoc />
    public async Task<GedcomDocument[]> ParseParallelAsync(IEnumerable<Stream> gedcomFiles, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(gedcomFiles);
        var streams = gedcomFiles.ToList();
        var documents = new GedcomDocument[streams.Count];

        // The body ignores the loop's token, which a failing stream cancels: a started read runs to its end, ForAsync
        // waits for it, and awaiting gives the failing stream's exception, not a cancellation.
        await Parallel.ForAsync(0, streams.Count, cancellationToken, (i, _) =>
        {
            documents[i] = Parse(streams[i]);
            return ValueTask.CompletedTask;
        }).ConfigureAwait(false);

        return documents;
    }

    private static void ThrowIfNotSeekable(Stream gedcomFile)
    {
        ArgumentNullException.ThrowIfNull(gedcomFile);
        if (!gedcomFile.CanSeek)
        {
            throw new ArgumentException(GedcomDocumentReader.NonSeekableMessage, nameof(gedcomFile));
        }
    }

    private bool IsTooLarge(Stream gedcomFile) => gedcomFile.Length > _options.MaxFileSizeBytes;

    private static GedcomDocument TooLargeDocument()
    {
        var document = new GedcomDocument();
        document.Diagnostics.Add(new DiagnosticBag(1).Add(GedcomDiagnosticCode.FileTooLarge));
        return document;
    }

    private GedcomDocument Read(Stream stream)
    {
        // The encoding is detected from the current position, so it must be the start.
        stream.Position = 0;
        var document = GedcomDocumentReader.Read(stream, _readOptions).Document;
        LogParsed(document.Individuals.Count, document.Families.Count, document.Diagnostics.Count);
        return document;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Parsed GEDCOM input: {IndividualCount} individuals, {FamilyCount} families, {DiagnosticCount} diagnostics")]
    private partial void LogParsed(int individualCount, int familyCount, int diagnosticCount);
}
