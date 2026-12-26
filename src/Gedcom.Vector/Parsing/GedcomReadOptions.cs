namespace Gedcom.Vector.Parsing;

/// <summary>Options for <see cref="GedcomDocumentReader"/>.</summary>
internal sealed class GedcomReadOptions
{
    /// <summary>Gets the maximum number of Info and Warning diagnostics kept; Errors and <see cref="Diagnostics.GedcomDiagnosticCode.UndecodableText"/> are never suppressed, and one truncation entry ends the list when anything was suppressed.</summary>
    public int MaxDiagnostics { get; init; } = 10_000;

    /// <summary>
    /// Gets a value indicating whether the disposition of every input line is recorded, and, when
    /// <see cref="MapModel"/> is set, what the model mapper did with every structure.
    /// </summary>
    public bool RecordLineAccounting { get; init; }

    /// <summary>
    /// Gets a value indicating whether records are mapped into the typed model (the default). When false every level-0
    /// record is kept verbatim as an extension record, as Plan 2's reader did.
    /// </summary>
    public bool MapModel { get; init; } = true;

    /// <summary>
    /// Gets a value indicating whether an extension gets the URI that a 7.0 <c>HEAD.SCHMA</c> declares for its tag (the
    /// default). The converter turns it off for a conversion to 5.5.1, which has no <c>SCHMA</c>.
    /// </summary>
    public bool ResolveExtensionUris { get; init; } = true;

    /// <summary>
    /// Gets a value indicating whether the form of a 5.5.1 value with spaces, such as <c>@Note 1@</c>, makes it a pointer
    /// (<see cref="GedcomStructureReader.PointersByForm"/>). Off by default: a record must have that xref. The converter
    /// turns it on for the text it has written itself, in which text of that form starts with <c>@@</c>.
    /// </summary>
    public bool PointersByForm { get; init; }

    /// <summary>
    /// Gets the longest line kept whole, terminator excluded; a longer line is cut to it with
    /// <see cref="Diagnostics.GedcomDiagnosticCode.LineTooLong"/>. <see cref="GedcomLineReader.DefaultMaxLineLength"/> by
    /// default. It is a limit only: the line buffer grows to it as lines need, and is not allocated at this size. It
    /// must be above <see cref="GedcomLineReader.DefaultBufferSize"/> and below <see cref="Array.MaxLength"/>, or the read
    /// throws <see cref="ArgumentOutOfRangeException"/>.
    /// </summary>
    public int MaxLineLength { get; init; } = GedcomLineReader.DefaultMaxLineLength;

    /// <summary>
    /// Gets when the date, time and age values are checked; <see cref="GedcomValueChecks.OnAccess"/> by default. A read
    /// with a collector (the converter's) always uses <see cref="GedcomValueChecks.Full"/>.
    /// </summary>
    public GedcomValueChecks ValueChecks { get; init; } = GedcomValueChecks.OnAccess;

    /// <summary>
    /// Gets the encoding the caller named (<see cref="GedcomEncodingDetector.TryResolve"/>), which wins over the header's
    /// <c>CHAR</c>, or null (the default) to detect it.
    /// </summary>
    public GedcomEncodingResult? NamedEncoding { get; init; }

    /// <summary>Gets how many threads read one file: 1 (the default) is single-threaded, 0 is the processor count for a file of at least <see cref="ParallelThresholdBytes"/>, n is at most n workers for such a file; a smaller file is single-threaded either way.</summary>
    public int MaxDegreeOfParallelism { get; init; } = 1;

    /// <summary>Gets the size in bytes from which a file is read in parallel; 3,000,000 by default. Smaller files are read on one thread, which is faster for them. It matters only when <see cref="MaxDegreeOfParallelism"/> is not 1.</summary>
    public int ParallelThresholdBytes { get; init; } = GedcomRecordSplitter.DefaultThresholdBytes;
}
