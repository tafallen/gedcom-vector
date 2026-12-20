using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing.Mapping;

namespace Gedcom.Vector.Parsing;

/// <summary>The outcome of <see cref="GedcomDocumentReader.Read"/>.</summary>
/// <param name="Document">The document read, with its diagnostics in the order raised.</param>
/// <param name="Accounting">The disposition of every input line, when <see cref="GedcomReadOptions.RecordLineAccounting"/> was set.</param>
/// <param name="ModelAccounting">
/// What the model mapper did with every structure, when <see cref="GedcomReadOptions.RecordLineAccounting"/> and
/// <see cref="GedcomReadOptions.MapModel"/> were both set.
/// </param>
internal sealed record GedcomReadResult(GedcomDocument Document, LineAccounting? Accounting, MappingAccounting? ModelAccounting)
{
    /// <summary>Gets a value indicating whether the records after the header were read in parallel (a test check).</summary>
    public bool ReadInParallel { get; init; }
}

/// <summary>
/// Reads a whole GEDCOM stream into a <see cref="GedcomDocument"/>: detects the encoding and the version, decodes
/// every value (escapes and pointer flags per line in the structure reader, then ANSEL on the folded value), for
/// GEDCOM 7.0 resolves <c>HEAD.SCHMA</c> extension URIs, and then hands each record to the
/// <see cref="GedcomModelMapper"/> (or, with <see cref="GedcomReadOptions.MapModel"/> off, keeps it as an
/// <see cref="ExtensionRecord"/>), record by record as each is read, starting with HEAD itself. Version, encoding and
/// SCHMA come from the first record with a tag, which must be HEAD; placeholder records for stray text before it are
/// skipped for that purpose and kept as extension records.
/// <para>
/// A 5.5.1 file in which a record has an xref with spaces (<c>0 @Note 1@ NOTE</c>) is read twice. A value with spaces, such
/// as <c>1 NOTE @Note 1@</c>, is a pointer only when a record has that xref, which may follow it, and the answer decides
/// how the lines after the value fold and whether it is ANSEL text. So the first read takes every such value as text and
/// collects the xrefs, and the second, which starts from nothing, uses them. Any other file is read once.
/// </para>
/// </summary>
internal static class GedcomDocumentReader
{
    internal const string NonSeekableMessage =
        "The provided stream must be seekable. For network or compressed streams, please buffer the content into a MemoryStream first.";

    // The input bytes per distinct xref or pointer target a whole-file read pools: the largest ratio that never sizes the
    // pool below a real file's need. The public corpus's real exports have 240 to 1,303 bytes per distinct xref (median
    // 283); the benchmark file has 121, and 160 still leaves its pool (a prime at least the request) unresized at scale 1
    // and 10. Sizing the pool up front avoids growing it, which on a large file allocates large-object-heap arrays.
    private const int BytesPerPooledXref = 160;

    // The same for one chunk of a parallel read, whose pool also holds the targets of pointers to records in other
    // chunks, so it is denser: on the large benchmark file 128 or more grows 75 of the 132 chunk pools, 96 grows 16.
    internal const int BytesPerPooledXrefInChunk = 96;

    private const int MaxInitialXrefPool = 131_101;

    // The initial capacity of the xref pool of a reader of what remains of stream, at bytesPerXref input bytes per pooled
    // string, clamped to [256, 131_101].
    internal static int XrefPoolCapacity(Stream stream, int bytesPerXref = BytesPerPooledXref)
    {
        var remaining = Math.Max(0, stream.Length - stream.Position);
        return (int)Math.Clamp(remaining / bytesPerXref, 256, MaxInitialXrefPool);
    }

    /// <summary>
    /// Reads <paramref name="stream"/>, which must be seekable, from its start. The diagnostics go to
    /// <paramref name="collector"/> when given, and otherwise to the document, up to
    /// <see cref="GedcomReadOptions.MaxDiagnostics"/>. A large file may be read in parallel
    /// (<see cref="GedcomParallelReader"/>), which gives the same result.
    /// </summary>
    /// <param name="stream">The stream.</param>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <param name="collector">Where the diagnostics go, or null for the document.</param>
    /// <param name="kept">Called with each raw structure the model keeps, as it is kept (a test hook); only a read with a node pool calls it, and a read in parallel calls it from several threads at once.</param>
    /// <exception cref="ArgumentException">The stream is not seekable.</exception>
    public static GedcomReadResult Read(Stream stream, GedcomReadOptions? options = null, DiagnosticBag? collector = null, Action<GedcomStructure>? kept = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanSeek)
        {
            throw new ArgumentException(NonSeekableMessage, nameof(stream));
        }

        options ??= new GedcomReadOptions();
        var encoding = GedcomEncodingDetector.Detect(stream);
        var diagnostics = collector ?? new DiagnosticBag(options.MaxDiagnostics);
        var before = diagnostics.Save();

        // A read with a collector is the converter's, which checks every value as it reads (Ruling 4), on one thread.
        var checks = collector is null ? options.ValueChecks : GedcomValueChecks.Full;
        var source = new ReadSource(stream, encoding, AllowParallel: collector is null);
        var result = ReadOnce(source, options, checks, diagnostics, spacedXrefs: null, kept, out var found, out var pending);
        if (found is not null)
        {
            // The second read starts from nothing: the first read's diagnostics go, and its queued checks with its context.
            diagnostics.Restore(before);
            stream.Position = 0;
            result = ReadOnce(source, options, checks, diagnostics, found, kept, out _, out pending);
        }

        if (collector is null)
        {
            if (pending is { Count: > 0 })
            {
                result.Document.DeferDiagnostics(new DeferredValueChecks(diagnostics, pending));
            }
            else
            {
                result.Document.Diagnostics.AddRange(diagnostics.Items);
            }
        }

        return result;
    }

    // One read of the whole stream, from its start. found is what the read must be repeated with: the xrefs with spaces of
    // a 5.5.1 file when spacedXrefs is null and it has any, else null. pending is the value checks this read queued
    // (GedcomValueChecks.OnAccess), null when the model is not mapped.
    private static GedcomReadResult ReadOnce(
        ReadSource source,
        GedcomReadOptions options,
        GedcomValueChecks checks,
        DiagnosticBag diagnostics,
        HashSet<string>? spacedXrefs,
        Action<GedcomStructure>? kept,
        out HashSet<string>? found,
        out ValueCheckQueue? pending)
    {
        if (source.AllowParallel && GedcomParallelReader.TryRead(source, options, checks, diagnostics, spacedXrefs, kept, out var parallel, out found, out pending))
        {
            return parallel;
        }

        // A file buffered for a parallel read that could not be one is read from the buffer rather than again.
        using var buffered = source.Buffer is { Array: { } buffer } segment ? new MemoryStream(buffer, segment.Offset, segment.Count, writable: false) : null;
        var stream = buffered ?? source.Stream;
        var encoding = source.Encoding;
        var accounting = options.RecordLineAccounting ? new LineAccounting() : null;
        var modelAccounting = options.RecordLineAccounting && options.MapModel ? new MappingAccounting() : null;
        var document = new GedcomDocument();

        // Each record's raw tree is taken back once it is mapped, except what the model keeps. Not when every record is
        // kept raw, nor with accounting, which holds every structure.
        var nodePool = options.MapModel && !options.RecordLineAccounting ? new RawNodePool { Kept = kept } : null;
        var context = options.MapModel ? new MapContext(GedcomSpecVersion.Gedcom551, diagnostics, modelAccounting) { NodePool = nodePool, ValueChecks = checks } : null;
        var mapper = context is null ? null : new GedcomModelMapper(document, context);
        RecordLoop loop;

        // Each record's index among all level-0 records: its source order, whether it is modelled or kept.
        var index = 0;
        using (var lines = new GedcomLineReader(stream, encoding, GedcomLineReader.DefaultBufferSize, options.MaxLineLength))
        {
            var reader = new GedcomStructureReader(lines, new GedcomStringPool(XrefPoolCapacity(stream)), diagnostics, accounting)
            {
                IsAnsel = encoding.IsAnsel,
                SpacedXrefs = spacedXrefs,
                PointersByForm = options.PointersByForm,
                NodePool = nodePool,
                ValuePool = options.MapModel ? GedcomStructureReader.CreateValuePool() : null,
            };
            loop = new RecordLoop(options, encoding, diagnostics, document, context, mapper, nodePool, reader);
            for (; reader.ReadRecord() is { } record; index++)
            {
                loop.Process(record, index);
            }

            found = spacedXrefs is null && !options.PointersByForm && loop.Version == GedcomSpecVersion.Gedcom551 ? reader.FoundSpacedXrefs : null;
            var undecodable = encoding.IsAnsel ? reader.UndefinedAnselCount : lines.UndecodableCount;
            var line = encoding.IsAnsel ? reader.FirstUndefinedAnselLine : lines.FirstUndecodableLine;
            Finish(diagnostics, undecodable, line, mapper, loop);
        }

        document.SourceVersion = loop.Version;
        pending = context?.PendingValueChecks;
        return new GedcomReadResult(document, accounting, modelAccounting);
    }

    /// <summary>
    /// Ends a read once every record is processed: <see cref="GedcomDiagnosticCode.UndecodableText"/> (raised at the end
    /// because the message gives the final count), pointer resolution, and the missing header and trailer.
    /// </summary>
    internal static void Finish(DiagnosticBag diagnostics, int undecodable, int? undecodableLine, GedcomModelMapper? mapper, RecordLoop loop)
    {
        if (undecodable > 0)
        {
            diagnostics.Add(GedcomDiagnosticCode.UndecodableText, undecodableLine, tag: DiagnosticArguments.Count(undecodable));
        }

        mapper?.Complete();

        if (!loop.HeaderChecked)
        {
            diagnostics.Add(GedcomDiagnosticCode.MissingHeader);
        }

        if (!loop.TrailerSeen)
        {
            diagnostics.Add(GedcomDiagnosticCode.MissingTrailer);
        }
    }

    /// <summary>
    /// What one read reads: the stream, its encoding, whether it may be read in parallel, and its bytes once a parallel
    /// read has buffered them (kept for the second read of a file with spaced xrefs, and for a single-threaded read when
    /// the parallel one cannot be).
    /// </summary>
    internal sealed record ReadSource(Stream Stream, GedcomEncodingResult Encoding, bool AllowParallel)
    {
        /// <summary>
        /// Gets or sets the stream's bytes, from its start, or null when they were not buffered: a copy, or the buffer of a
        /// <see cref="MemoryStream"/> that exposes it.
        /// </summary>
        public ArraySegment<byte>? Buffer { get; set; }
    }

    /// <summary>
    /// What a read does with each level-0 record as the structure reader returns it: finds the header (the first record
    /// with a tag) and the version, decodes ANSEL, applies the 7.0 schema, notes the trailer and a record after it, and
    /// maps or keeps the record. A single-threaded read runs every record through one; a parallel read runs the records
    /// up to the header through one, and each chunk of the rest through its own.
    /// </summary>
    internal sealed class RecordLoop
    {
        private readonly GedcomReadOptions _options;
        private readonly GedcomEncodingResult _encoding;
        private readonly DiagnosticBag _diagnostics;
        private readonly GedcomDocument _document;
        private readonly MapContext? _context;
        private readonly GedcomModelMapper? _mapper;
        private readonly RawNodePool? _nodePool;
        private readonly GedcomStructureReader _reader;
        private readonly List<GedcomStructure> _work = [];
        private bool _recordAfterTrailerReported;

        public RecordLoop(
            GedcomReadOptions options,
            GedcomEncodingResult encoding,
            DiagnosticBag diagnostics,
            GedcomDocument document,
            MapContext? context,
            GedcomModelMapper? mapper,
            RawNodePool? nodePool,
            GedcomStructureReader reader)
        {
            _options = options;
            _encoding = encoding;
            _diagnostics = diagnostics;
            _document = document;
            _context = context;
            _mapper = mapper;
            _nodePool = nodePool;
            _reader = reader;
        }

        /// <summary>Gets or sets the version of the file: 5.5.1 until the header says otherwise.</summary>
        public GedcomSpecVersion Version { get; set; } = GedcomSpecVersion.Gedcom551;

        /// <summary>Gets or sets the 7.0 <c>HEAD.SCHMA</c> tag URIs, read from the header; null when there are none.</summary>
        public Dictionary<string, string>? Schema { get; set; }

        /// <summary>Gets or sets a value indicating whether the header slot, the first record with a tag, has been met.</summary>
        public bool HeaderChecked { get; set; }

        /// <summary>Gets or sets a value indicating whether a <c>TRLR</c> record has been met (by this loop, or by a parallel read's chunks).</summary>
        public bool TrailerSeen { get; set; }

        /// <summary>Gets the tag of the header slot, once met.</summary>
        public string? HeaderTag { get; private set; }

        /// <summary>Processes the <paramref name="index"/>th level-0 record of the file.</summary>
        public void Process(GedcomStructure record, int index)
        {
            // The header is the first record with a tag: placeholder records made from stray text before it do
            // not take its place. They are decoded with the default version, which decodes like any other.
            var isHeaderSlot = !HeaderChecked && record.Tag.Length > 0;
            var beforeHeader = !HeaderChecked && !isHeaderSlot;
            if (isHeaderSlot)
            {
                HeaderChecked = true;
                HeaderTag = record.Tag;
                Version = DetectVersion(record, _encoding, _diagnostics);
                _reader.UseVersion(Version);
                if (_context is not null)
                {
                    _context.Version = Version;
                }
            }

            if (_encoding.IsAnsel)
            {
                DecodeAnsel(record, _work);
            }

            if (isHeaderSlot && Version == GedcomSpecVersion.Gedcom70 && _options.ResolveExtensionUris && record.Tag == "HEAD")
            {
                Schema = ReadSchema(record);
            }

            if (Schema is { Count: > 0 } schema)
            {
                ApplySchema(record, schema, _work);
            }

            if (TrailerSeen && !_recordAfterTrailerReported)
            {
                _diagnostics.Add(GedcomDiagnosticCode.RecordAfterTrailer, record.SourceLine, DiagnosticArguments.SafeXref(record.Xref));
                _recordAfterTrailerReported = true;
            }

            if (record.Tag == "TRLR")
            {
                TrailerSeen = true;
            }

            if (_mapper is null)
            {
                _document.ExtensionRecords.Add(new ExtensionRecord { Structure = record, SourceOrder = index });
            }
            else if (beforeHeader)
            {
                _mapper.KeepRecord(record, index);
            }
            else
            {
                _mapper.MapRecord(record, index);
            }

            _nodePool?.ReturnTree(record);
        }
    }

    // Reads HEAD.GEDC.VERS from the raw first record. The VERS value is ASCII, so it needs no decoding first.
    private static GedcomSpecVersion DetectVersion(GedcomStructure first, GedcomEncodingResult encoding, DiagnosticBag diagnostics)
    {
        if (first.Tag != "HEAD")
        {
            diagnostics.Add(GedcomDiagnosticCode.MissingHeader, first.SourceLine, DiagnosticArguments.SafeXref(first.Xref));
            return GedcomSpecVersion.Gedcom551;
        }

        var vers = FindChild(FindChild(first, "GEDC"), "VERS");
        var value = (vers?.Value ?? "").AsSpan().Trim();
        if (value.StartsWith("7.", StringComparison.Ordinal))
        {
            if (encoding.IsAnsel || encoding.DeclaredNonUtf8 || encoding.Encoding is not UTF8Encoding)
            {
                diagnostics.Add(GedcomDiagnosticCode.NonUtf8Encoding, vers!.SourceLine, null, "HEAD.GEDC.VERS");
            }

            return GedcomSpecVersion.Gedcom70;
        }

        if (!value.StartsWith("5.", StringComparison.Ordinal))
        {
            diagnostics.Add(
                GedcomDiagnosticCode.UnknownVersion,
                vers?.SourceLine ?? first.SourceLine,
                null,
                vers is null ? "HEAD" : "HEAD.GEDC.VERS");
        }

        return GedcomSpecVersion.Gedcom551;
    }

    private static GedcomStructure? FindChild(GedcomStructure? parent, string tag)
    {
        if (parent is null)
        {
            return null;
        }

        foreach (var child in parent.ChildSpan)
        {
            if (child.Tag == tag)
            {
                return child;
            }
        }

        return null;
    }

    // ANSEL values are converted after CONC folding, so a diacritic split across lines composes. A pointer stays as it
    // is, like the xref it names, so the two still match. Escapes and pointer flags are not handled here: the
    // structure reader already did both, line by line, on the raw text.
    private static void DecodeAnsel(GedcomStructure record, List<GedcomStructure> work)
    {
        work.Clear();
        work.Add(record);
        while (work.Count > 0)
        {
            var structure = work[^1];
            work.RemoveAt(work.Count - 1);
            if (!structure.ValueIsPointer && structure.Value is { } value)
            {
                structure.Value = AnselDecoder.Decode(value);
            }

            work.AddRange(structure.ChildSpan);
        }
    }

    // HEAD.SCHMA.TAG values "_TAG uri", split at the first space; entries without a space, without a URI, or whose
    // tag does not start with "_" are ignored. The first mapping of a tag wins.
    private static Dictionary<string, string> ReadSchema(GedcomStructure head)
    {
        var schema = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var schma in head.ChildSpan)
        {
            if (schma.Tag != "SCHMA")
            {
                continue;
            }

            foreach (var entry in schma.ChildSpan)
            {
                // The first definition of a tag wins here; Header.Schema keeps every well-formed one.
                if (entry.Tag == "TAG" && SchemaTagParser.TryParse(entry.Value, out var tag, out var uri))
                {
                    schema.TryAdd(tag, uri);
                }
            }
        }

        return schema;
    }

    // Applied to each record as it is completed (HEAD included, once its SCHMA is read), so no second pass is needed.
    private static void ApplySchema(GedcomStructure record, Dictionary<string, string> schema, List<GedcomStructure> work)
    {
        work.Clear();
        work.Add(record);
        while (work.Count > 0)
        {
            var structure = work[^1];
            work.RemoveAt(work.Count - 1);
            if (structure.Tag.StartsWith('_') && schema.TryGetValue(structure.Tag, out var uri))
            {
                structure.ExtensionUri = uri;
            }

            work.AddRange(structure.ChildSpan);
        }
    }
}
