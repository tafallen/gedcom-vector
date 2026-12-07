using Gedcom.Vector.Parsing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gedcom.Vector.Legacy;

/// <summary>The 1.x import adapter, kept until Plan 6 Task 9 removes the 1.x code.</summary>
internal sealed partial class LegacyGedcomImportAdapter
{
    private readonly ILogger<LegacyGedcomImportAdapter> _logger;
    private readonly GedcomImportOptions _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="LegacyGedcomImportAdapter"/> class with default settings.
    /// </summary>
    public LegacyGedcomImportAdapter()
        : this(Microsoft.Extensions.Logging.Abstractions.NullLogger<LegacyGedcomImportAdapter>.Instance, Microsoft.Extensions.Options.Options.Create(new GedcomImportOptions()))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LegacyGedcomImportAdapter"/> class.
    /// </summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="options">The configuration options.</param>
    public LegacyGedcomImportAdapter(ILogger<LegacyGedcomImportAdapter> logger, IOptions<GedcomImportOptions> options)
    {
        _logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<LegacyGedcomImportAdapter>.Instance;
        _options = options?.Value ?? new GedcomImportOptions();
    }

    /// <summary>Parses a seekable GEDCOM stream into a 1.x <see cref="GedcomParseResult"/>.</summary>
    public GedcomParseResult Parse(Stream gedcomFile)
    {
        ArgumentNullException.ThrowIfNull(gedcomFile);

        if (!gedcomFile.CanSeek)
        {
            throw new ArgumentException("The provided stream must be seekable. For network or compressed streams, please buffer the content into a MemoryStream first.", nameof(gedcomFile));
        }

        if (gedcomFile.Length > _options.MaxFileSizeBytes)
        {
            var errResult = new GedcomParseResult();
            errResult.Errors.Add(
                $"GEDCOM file is {gedcomFile.Length} bytes, exceeding the maximum supported size of {_options.MaxFileSizeBytes} bytes.");
            return errResult;
        }

        var encodingResult = GedcomEncodingDetector.Detect(gedcomFile);
        var result = StreamingGedcomParser.Parse(gedcomFile, encodingResult, _logger);

        if (result.Persons.Count == 0 && result.Families.Count == 0 && result.Media.Count == 0)
        {
            result.Errors.Add("No individuals or families were found. The input may not be valid GEDCOM.");
            return result;
        }

        LogParsed(result.Persons.Count, result.Families.Count, result.Events.Count, result.Media.Count);

        return result;
    }

    /// <summary>Parses several GEDCOM streams concurrently, with the results in input order.</summary>
    public async Task<GedcomParseResult[]> ParseParallelAsync(IEnumerable<Stream> gedcomFiles, System.Threading.CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(gedcomFiles);
        var streamList = System.Linq.Enumerable.ToList(gedcomFiles);
        var results = new GedcomParseResult[streamList.Count];

        await System.Threading.Tasks.Parallel.ForAsync(0, streamList.Count, cancellationToken, (i, ct) =>
        {
            results[i] = Parse(streamList[i]);
            return System.Threading.Tasks.ValueTask.CompletedTask;
        }).ConfigureAwait(false);

        return results;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Parsed GEDCOM input: {PersonCount} persons, {FamilyCount} families, {EventCount} events, {MediaCount} media")]
    private partial void LogParsed(int personCount, int familyCount, int eventCount, int mediaCount);
}
