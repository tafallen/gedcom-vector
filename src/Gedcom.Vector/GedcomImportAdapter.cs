using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Gedcom.Vector;

/// <inheritdoc />
/// <remarks>The class is sealed: to replace or wrap it, implement <see cref="IGedcomImportAdapter"/>.</remarks>
public sealed partial class GedcomImportAdapter : IGedcomImportAdapter
{
    // The bounds of the buffer that ParseAsync copies with.
    private const int MinCopyBufferSize = 4 * 1024;
    private const int MaxCopyBufferSize = 80 * 1024;

    private readonly ILogger<GedcomImportAdapter> _logger;
    private readonly GedcomImportOptions _options;
    private readonly GedcomReadOptions _readOptions;
    private readonly GedcomReadOptions _perFileReadOptions;

    /// <summary>Gets the most bytes <see cref="ParseAsync"/> copies into memory; a longer stream is read directly. Only tests change it.</summary>
    internal int MaxBufferLength { get; init; } = Array.MaxLength;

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
    /// <exception cref="ArgumentOutOfRangeException"><see cref="GedcomImportOptions.MaxDiagnostics"/> is below 1, or <see cref="GedcomImportOptions.MaxDegreeOfParallelism"/> is negative.</exception>
    /// <exception cref="ArgumentException"><see cref="GedcomImportOptions.EncodingName"/> names no encoding this library reads.</exception>
    public GedcomImportAdapter(ILogger<GedcomImportAdapter> logger, IOptions<GedcomImportOptions> options)
    {
        _logger = logger ?? NullLogger<GedcomImportAdapter>.Instance;
        _options = options?.Value ?? new GedcomImportOptions();
        if (_options.MaxDiagnostics < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "GedcomImportOptions.MaxDiagnostics must be a positive number.");
        }

        if (_options.MaxDegreeOfParallelism < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "GedcomImportOptions.MaxDegreeOfParallelism must be zero or a positive number.");
        }

        if (!GedcomEncodingDetector.TryResolve(_options.EncodingName, out var namedEncoding))
        {
            throw new ArgumentException(
                "GedcomImportOptions.EncodingName '" + _options.EncodingName + "' is not an encoding this library reads. Use " + GedcomEncodingDetector.AcceptedNames,
                nameof(options));
        }

        _readOptions = new GedcomReadOptions
        {
            NamedEncoding = namedEncoding,
            MaxDiagnostics = _options.MaxDiagnostics,
            ValueChecks = _options.ValueChecks,
            MaxDegreeOfParallelism = _options.MaxDegreeOfParallelism,
        };
        _perFileReadOptions = new GedcomReadOptions
        {
            NamedEncoding = namedEncoding,
            MaxDiagnostics = _options.MaxDiagnostics,
            ValueChecks = _options.ValueChecks,
            MaxDegreeOfParallelism = 1,
        };
    }

    /// <summary>Gets the options of a read of one file.</summary>
    internal GedcomReadOptions ReadOptions => _readOptions;

    /// <summary>Gets the options of each read of <see cref="ParseParallelAsync"/>: the files are the parallelism, so each is read by one thread.</summary>
    internal GedcomReadOptions PerFileReadOptions => _perFileReadOptions;

    /// <inheritdoc />
    public GedcomDocument Parse(Stream gedcomFile) => Parse(gedcomFile, _readOptions);

    private GedcomDocument Parse(Stream gedcomFile, GedcomReadOptions readOptions)
    {
        ThrowIfNotSeekable(gedcomFile);
        return gedcomFile.Length > _options.MaxFileSizeBytes ? TooLargeDocument() : ReadLimited(gedcomFile, readOptions);
    }

    /// <inheritdoc />
    public async Task<GedcomDocument> ParseAsync(Stream gedcomFile, CancellationToken cancellationToken = default)
    {
        ThrowIfNotSeekable(gedcomFile);
        cancellationToken.ThrowIfCancellationRequested();

        // Read once: the length may change between two calls.
        var length = gedcomFile.Length;
        var maxFileSize = _options.MaxFileSizeBytes;
        if (length > maxFileSize)
        {
            return TooLargeDocument();
        }

        if (length <= MaxBufferLength)
        {
            using var buffer = new MemoryStream((int)length);
            using var limited = new SizeLimitedStream(gedcomFile, Math.Min(maxFileSize, MaxBufferLength));

            // The size is given, as the default follows the length: a stream that reports none would be read 16 bytes at a time.
            await limited.CopyToAsync(buffer, (int)Math.Clamp(length, MinCopyBufferSize, MaxCopyBufferSize), cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (!limited.LimitExceeded)
            {
                buffer.Position = 0;
                return Parsed(GedcomDocumentReader.Read(buffer, _readOptions).Document);
            }

            if (maxFileSize <= MaxBufferLength)
            {
                return TooLargeDocument();
            }
        }

        // Too long for the buffer, from the start or by growing during the copy, but within the configured limit so far.
        return ReadLimited(gedcomFile, _readOptions);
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
            documents[i] = Parse(streams[i], _perFileReadOptions);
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

    private static GedcomDocument TooLargeDocument()
    {
        var document = new GedcomDocument();
        document.Diagnostics.Add(new DiagnosticBag(1).Add(GedcomDiagnosticCode.FileTooLarge));
        return document;
    }

    // The file may have grown since its length was checked, so the limit also applies to the bytes read. A file cut off
    // at the limit is dropped whole.
    private GedcomDocument ReadLimited(Stream gedcomFile, GedcomReadOptions readOptions)
    {
        using var limited = new SizeLimitedStream(gedcomFile, _options.MaxFileSizeBytes);
        var document = GedcomDocumentReader.Read(limited, readOptions).Document;
        return limited.LimitExceeded ? TooLargeDocument() : Parsed(document);
    }

    // The count is read only when the line is logged: reading the diagnostics runs any deferred value checks (Ruling 5).
    private GedcomDocument Parsed(GedcomDocument document)
    {
        if (_logger.IsEnabled(LogLevel.Information))
        {
            LogParsed(document.Individuals.Count, document.Families.Count, document.Diagnostics.Count);
        }

        return document;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Parsed GEDCOM input: {IndividualCount} individuals, {FamilyCount} families, {DiagnosticCount} diagnostics")]
    private partial void LogParsed(int individualCount, int familyCount, int diagnosticCount);
}
