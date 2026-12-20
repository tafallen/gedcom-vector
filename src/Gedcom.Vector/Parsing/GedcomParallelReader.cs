using System.Runtime.ExceptionServices;
using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing.Mapping;

namespace Gedcom.Vector.Parsing;

/// <summary>
/// Reads a large file in parallel (2.1 Plan 3), with the result a single-threaded read gives: the same document, the same
/// diagnostics in the same order with the same truncation, and the same exception. The file is buffered; the records up to
/// and including the header are read on the calling thread, as a single-threaded read reads them; the rest is split into
/// chunks of whole level-0 records (<see cref="GedcomRecordSplitter"/>), each read and mapped on its own worker into a
/// partial document; and the partial results are joined in file order before the pointers are resolved.
/// </summary>
/// <remarks>
/// A worker shares nothing it writes. What the workers share is read only: the buffer, the options, the encoding, the
/// schema and the spaced xrefs of a first read. The static state they touch is read-only tables built by static
/// initialisers, the lazily frozen rule tables of <see cref="StructureMap{T}"/> (two threads may both build one; the
/// results are equal) and <see cref="System.Buffers.ArrayPool{T}.Shared"/>.
/// </remarks>
internal static class GedcomParallelReader
{
    // Chunks per worker: more chunks than workers evens out chunks that map more slowly than others.
    private const int ChunksPerWorker = 4;

    /// <summary>
    /// Reads <paramref name="source"/> in parallel when the gate holds, buffering its bytes into
    /// <see cref="GedcomDocumentReader.ReadSource.Buffer"/>. Returns false, having added nothing to
    /// <paramref name="diagnostics"/>, when the file must be read single-threaded; the caller then reads it, from the
    /// buffer when there is one.
    /// </summary>
    /// <param name="source">The stream, at its start, and its encoding.</param>
    /// <param name="options">The options.</param>
    /// <param name="checks">When the value checks run.</param>
    /// <param name="diagnostics">The read's diagnostics.</param>
    /// <param name="spacedXrefs">The xrefs with spaces a first read found, for the second read of a 5.5.1 file.</param>
    /// <param name="kept">The test hook for each raw structure the model keeps; called from several threads at once.</param>
    /// <param name="result">The result, when read.</param>
    /// <param name="found">The xrefs with spaces the read must be repeated with, as a single-threaded read gives them.</param>
    /// <param name="pending">The value checks the read queued.</param>
    /// <returns>True when the file was read.</returns>
    internal static bool TryRead(
        GedcomDocumentReader.ReadSource source,
        GedcomReadOptions options,
        GedcomValueChecks checks,
        DiagnosticBag diagnostics,
        HashSet<string>? spacedXrefs,
        Action<GedcomStructure>? kept,
        out GedcomReadResult result,
        out HashSet<string>? found,
        out ValueCheckQueue? pending)
    {
        result = null!;
        found = null;
        pending = null;

        var encoding = source.Encoding;
        var workers = options.MaxDegreeOfParallelism == 0 ? Environment.ProcessorCount : options.MaxDegreeOfParallelism;
        if (options.MaxDegreeOfParallelism == 1
            || workers < 2
            || options.RecordLineAccounting
            || !options.MapModel
            || encoding.Encoding is UnicodeEncoding
            || !TryBuffer(source, options.ParallelThresholdBytes))
        {
            return false;
        }

        var buffer = source.Buffer!.Value;

        // The header phase must stop where the first chunk starts, so the line that ends the header is found first.
        if (!TryFindHeaderEnd(buffer, encoding, options, spacedXrefs, out var headerTag, out var nextLine, out var recordsBefore)
            || headerTag is "SUBN" or "TRLR")
        {
            // A first record that may appear once, or a trailer, is counted by the header phase, which the splitter does not see.
            return false;
        }

        var start = LineStart(buffer, encoding.PreambleLength, nextLine);
        var split = GedcomRecordSplitter.Split(buffer, start, nextLine, recordsBefore, (int)Math.Min((long)workers * ChunksPerWorker, int.MaxValue));
        if (split.Unsplittable || split.Chunks.Count == 0)
        {
            return false;
        }

        var shared = new Shared(buffer, encoding, options, checks, spacedXrefs, kept, diagnostics);

        // The header phase: the records up to and including the header, on this thread, into the result, with diagnostics
        // of its own like a chunk's: the first line of the first chunk is raised before the header is mapped.
        var document = new GedcomDocument();
        var headerBag = shared.CreateBag();
        var nodePool = new RawNodePool { Kept = kept };
        var headerContext = new MapContext(GedcomSpecVersion.Gedcom551, headerBag, null) { NodePool = nodePool, ValueChecks = checks };
        GedcomDocumentReader.RecordLoop loop;
        Part header;
        using (var headerStream = new MemoryStream(buffer.Array!, buffer.Offset, start, writable: false))
        using (var lines = new GedcomLineReader(headerStream, encoding, GedcomLineReader.DefaultBufferSize, options.MaxLineLength))
        {
            var reader = shared.CreateReader(lines, headerStream, headerBag, nodePool);
            loop = new GedcomDocumentReader.RecordLoop(options, encoding, headerBag, document, headerContext, new GedcomModelMapper(document, headerContext), nodePool, reader);
            header = ReadRecords(reader, lines, loop, headerBag, headerContext, document, 0);
        }

        if (header.RecordCount != recordsBefore || !loop.HeaderChecked)
        {
            return false;
        }

        // The chunks, each on a worker. A worker stops at its first exception and keeps it; a chunk after the lowest one
        // that failed is not started, since its result is not wanted.
        var chunks = split.Chunks;
        var parts = new Part?[chunks.Count];
        var errors = new ExceptionDispatchInfo?[chunks.Count];
        var lowestFailed = int.MaxValue;
        var chunkEncoding = encoding with
        {
            PreambleLength = 0,
            Encoding = encoding.Encoding is UTF8Encoding ? new UTF8Encoding(false) : encoding.Encoding,
        };
        Parallel.For(0, chunks.Count, new ParallelOptions { MaxDegreeOfParallelism = workers }, i =>
        {
            if (i > Volatile.Read(ref lowestFailed))
            {
                return;
            }

            try
            {
                parts[i] = ReadChunk(shared, chunkEncoding, chunks[i], loop.Version, loop.Schema);
            }
            catch (Exception exception)
            {
                errors[i] = ExceptionDispatchInfo.Capture(exception);
                for (var lowest = Volatile.Read(ref lowestFailed); i < lowest; lowest = Volatile.Read(ref lowestFailed))
                {
                    if (Interlocked.CompareExchange(ref lowestFailed, i, lowest) == lowest)
                    {
                        break;
                    }
                }
            }
        });

        // Every worker has stopped. The lowest chunk's exception is the one a single-threaded read meets first. A chunk
        // that did not read the records the splitter counted would be a disagreement between the two about where records
        // start; the file is then read single-threaded. Nothing has been added to the read's diagnostics yet.
        var all = new List<Part>(chunks.Count + 1) { header };
        for (var i = 0; i < chunks.Count; i++)
        {
            errors[i]?.Throw();
            if (parts[i]!.RecordCount != chunks[i].RecordCount || parts[i]!.RecordCount == 0)
            {
                return false;
            }

            all.Add(parts[i]!);
        }

        // The join, in file order. The pointers of every part are resolved once, in the read's own context, which takes
        // every part's indexed records, pointers and diagnostic contexts first.
        var context = new MapContext(loop.Version, diagnostics, null) { ValueChecks = checks };
        var mapper = new GedcomModelMapper(document, context);
        var checkContexts = new int[all.Count];
        for (var p = 0; p < all.Count; p++)
        {
            checkContexts[p] = context.Append(all[p].Context);
        }

        MergeDiagnostics(diagnostics, all, checkContexts, context.PendingValueChecks);
        HashSet<string>? spaced = null;
        var undecodable = 0;
        int? undecodableLine = null;
        var trailerSeen = false;
        foreach (var part in all)
        {
            if (!ReferenceEquals(part, header))
            {
                AppendDocument(document, part.Document);
            }

            if (part.Reader.FoundSpacedXrefs is { } partSpaced)
            {
                (spaced ??= new HashSet<string>(StringComparer.Ordinal)).UnionWith(partSpaced);
            }

            undecodable += part.Undecodable(encoding);
            undecodableLine = Min(undecodableLine, part.UndecodableLine(encoding));
            trailerSeen |= part.TrailerSeen;
        }

        loop.TrailerSeen = trailerSeen;
        found = spacedXrefs is null && !options.PointersByForm && loop.Version == GedcomSpecVersion.Gedcom551 ? spaced : null;
        GedcomDocumentReader.Finish(diagnostics, undecodable, undecodableLine, mapper, loop);
        document.SourceVersion = loop.Version;
        pending = context.PendingValueChecks;
        result = new GedcomReadResult(document, null, null) { ReadInParallel = true };
        return true;
    }

    // Buffers the stream from its start when it is large enough, unless a first read already did. A memory stream that
    // exposes its buffer is read from that buffer, not copied. Any other stream must give exactly its length; one that
    // gives less or more is read single-threaded, from its start, as it always was.
    private static bool TryBuffer(GedcomDocumentReader.ReadSource source, int thresholdBytes)
    {
        if (source.Buffer is { } buffered)
        {
            return buffered.Count - source.Encoding.PreambleLength >= thresholdBytes;
        }

        var stream = source.Stream;
        var position = stream.Position;
        var length = stream.Length - position;
        if (length - source.Encoding.PreambleLength < thresholdBytes || length > Array.MaxLength)
        {
            return false;
        }

        if (stream is MemoryStream memory && memory.TryGetBuffer(out var exposed))
        {
            source.Buffer = exposed.Slice((int)position, (int)length);
            return true;
        }

        var bytes = new byte[length];
        var read = stream.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
        Span<byte> probe = stackalloc byte[1];
        if (read != bytes.Length || stream.Read(probe) != 0)
        {
            stream.Position = position;
            return false;
        }

        source.Buffer = bytes;
        return true;
    }

    // Finds the header slot (the first record with a tag) as the structure reader does, with its own diagnostics, which
    // are dropped: its tag, the line that starts the record after it, and the number of records up to and including it.
    // False when there is no header slot or no record after it.
    private static bool TryFindHeaderEnd(
        ArraySegment<byte> buffer,
        GedcomEncodingResult encoding,
        GedcomReadOptions options,
        HashSet<string>? spacedXrefs,
        out string? headerTag,
        out int nextLine,
        out int recordsBefore)
    {
        headerTag = null;
        nextLine = 0;
        recordsBefore = 0;
        using var stream = new MemoryStream(buffer.Array!, buffer.Offset, buffer.Count, writable: false);
        using var lines = new GedcomLineReader(stream, encoding, GedcomLineReader.DefaultBufferSize, options.MaxLineLength);
        var reader = new GedcomStructureReader(lines, new GedcomStringPool(), new DiagnosticBag(1), null)
        {
            IsAnsel = encoding.IsAnsel,
            SpacedXrefs = spacedXrefs,
            PointersByForm = options.PointersByForm,
        };
        while (reader.ReadRecord() is { } record)
        {
            recordsBefore++;
            if (record.Tag.Length > 0)
            {
                headerTag = record.Tag;
                nextLine = reader.LineNumber;
                return reader.HasOpenRecord;
            }
        }

        return false;
    }

    // The offset of the start of line `line` (1-based), counting lines from `start` with the line reader's terminators:
    // CR, LF and CRLF. The bytes of the terminators are those of an encoding with one byte per ASCII character.
    private static int LineStart(ReadOnlySpan<byte> bytes, int start, int line)
    {
        var position = start;
        for (var current = 1; current < line; current++)
        {
            var index = bytes[position..].IndexOfAny((byte)'\r', (byte)'\n');
            if (index < 0)
            {
                throw new InvalidOperationException("The line that ends the header is past the end of the file.");
            }

            position += index;
            position += bytes[position] == (byte)'\r' && position + 1 < bytes.Length && bytes[position + 1] == (byte)'\n' ? 2 : 1;
        }

        return position;
    }

    private static Part ReadChunk(Shared shared, GedcomEncodingResult chunkEncoding, RecordChunk chunk, GedcomSpecVersion version, Dictionary<string, string>? schema)
    {
        var diagnostics = shared.CreateBag();
        var document = new GedcomDocument();
        var nodePool = new RawNodePool { Kept = shared.Kept };
        var context = new MapContext(version, diagnostics, null) { NodePool = nodePool, ValueChecks = shared.Checks };
        var mapper = new GedcomModelMapper(document, context);
        using var stream = new MemoryStream(shared.Buffer.Array!, shared.Buffer.Offset + chunk.Offset, chunk.Length, writable: false);
        using var lines = new GedcomLineReader(stream, chunkEncoding, GedcomLineReader.DefaultBufferSize, shared.Options.MaxLineLength)
        {
            FirstLineNumber = chunk.FirstLine,
        };
        var reader = shared.CreateReader(lines, stream, diagnostics, nodePool);
        reader.UseVersion(version);
        var loop = new GedcomDocumentReader.RecordLoop(shared.Options, chunkEncoding, diagnostics, document, context, mapper, nodePool, reader)
        {
            Version = version,
            Schema = schema,
            HeaderChecked = true,
        };

        return ReadRecords(reader, lines, loop, diagnostics, context, document, chunk.FirstRecordIndex);
    }

    // Reads and processes every record of a part, noting where the diagnostics and the queued checks stood before its
    // last record was processed: a single-threaded read raises the next part's first line before that.
    private static Part ReadRecords(
        GedcomStructureReader reader,
        GedcomLineReader lines,
        GedcomDocumentReader.RecordLoop loop,
        DiagnosticBag diagnostics,
        MapContext context,
        GedcomDocument document,
        int firstRecordIndex)
    {
        var count = 0;
        var tailStart = -1;
        var tailPending = -1;
        for (; reader.ReadRecord() is { } record; count++)
        {
            tailStart = diagnostics.Position;
            tailPending = context.PendingValueChecks.Count;
            loop.Process(record, firstRecordIndex + count);
        }

        var firstLineEnd = Math.Max(reader.FirstLineDiagnosticsEnd, 0);
        if (count == 0)
        {
            tailStart = diagnostics.Position;
            tailPending = context.PendingValueChecks.Count;
        }

        return new Part(document, diagnostics, context, reader, lines.UndecodableCount, lines.FirstUndecodableLine, loop.TrailerSeen, count)
        {
            FirstLineEnd = Math.Min(firstLineEnd, tailStart),
            TailStart = tailStart,
            TailPending = tailPending,
        };
    }

    // Adds the records of a chunk's partial document after those already in the result. A list the chunk never created
    // is not created here either.
    private static void AppendDocument(GedcomDocument document, GedcomDocument part)
    {
        if (part.IndividualsOrNull is { } individuals) document.Individuals.AddRange(individuals);
        if (part.FamiliesOrNull is { } families) document.Families.AddRange(families);
        if (part.SourcesOrNull is { } sources) document.Sources.AddRange(sources);
        if (part.RepositoriesOrNull is { } repositories) document.Repositories.AddRange(repositories);
        if (part.SharedNotesOrNull is { } sharedNotes) document.SharedNotes.AddRange(sharedNotes);
        if (part.MultimediaOrNull is { } multimedia) document.Multimedia.AddRange(multimedia);
        if (part.SubmittersOrNull is { } submitters) document.Submitters.AddRange(submitters);
        if (part.ExtensionRecordsOrNull is { } extensionRecords) document.ExtensionRecords.AddRange(extensionRecords);
        if (part.Submission is { } submission) document.Submission = submission;
    }

    // Adds the parts' diagnostics to the read's in the order a single-threaded read raises them, applying the cap again.
    // That read raises the first line of a part (the level-0 line of its first record) before it processes the last
    // record of the part before, so each part is added as: its first line, the rest up to its last record (its middle),
    // the next part's first line, then what its last record raised (its tail). A part's queued value checks go where they
    // map to: those queued before its last record by the middle's marks, the others by the tail's (mark[i] is where the
    // checks queued before the part's i-th diagnostic go), their context ids moved by the part's checkContexts offset (the
    // read's context has already taken the parts' contexts). A note the structure reader raises once per read, which an
    // earlier part already raised, is dropped, stored or suppressed.
    private static void MergeDiagnostics(DiagnosticBag main, List<Part> parts, int[] checkContexts, ValueCheckQueue mainPending)
    {
        var once = new OncePerRead(parts[0].Reader);
        var drops = new (GedcomDiagnostic? Blank, GedcomDiagnostic? Leading, int Suppressed)[parts.Count];
        drops[0] = (null, null, parts[0].Diagnostics.SuppressedCount);
        for (var p = 1; p < parts.Count; p++)
        {
            var bag = parts[p].Diagnostics;
            var suppressed = bag.SuppressedCount;
            var blank = once.Repeat(parts[p].Reader.BlankLinesDiagnostic, GedcomDiagnosticCode.BlankLinesIgnored, bag, ref suppressed);
            var leading = once.Repeat(parts[p].Reader.LeadingWhitespaceDiagnostic, GedcomDiagnosticCode.LeadingWhitespace, bag, ref suppressed);
            drops[p] = (blank, leading, suppressed);
        }

        AddSegment(main, parts[0], drops[0], 0, parts[0].FirstLineEnd);
        for (var p = 0; p < parts.Count; p++)
        {
            var part = parts[p];
            var middle = AddSegment(main, part, drops[p], part.FirstLineEnd, part.TailStart);
            if (p + 1 < parts.Count)
            {
                AddSegment(main, parts[p + 1], drops[p + 1], 0, parts[p + 1].FirstLineEnd);
            }

            var count = part.Diagnostics.Position;
            var tail = AddSegment(main, part, drops[p], part.TailStart, count);
            main.AddSuppressed(drops[p].Suppressed);

            var pending = part.Context.PendingValueChecks;
            for (var i = 0; i < pending.Count; i++)
            {
                ref readonly var check = ref pending.ItemAt(i);
                var position = i < part.TailPending
                    ? middle[Math.Clamp(check.Position, part.FirstLineEnd, part.TailStart) - part.FirstLineEnd]
                    : tail[Math.Clamp(check.Position, part.TailStart, count) - part.TailStart];
                mainPending.Add(check with { Position = position, Context = check.Context + checkContexts[p] });
            }
        }
    }

    // Adds the part's diagnostics from..to (exclusive), but the repeated notes it drops, and returns the marks: where the
    // read's diagnostics stood before each of them, and after the last.
    private static int[] AddSegment(DiagnosticBag main, Part part, (GedcomDiagnostic? Blank, GedcomDiagnostic? Leading, int Suppressed) drop, int from, int to)
    {
        var marks = new int[to - from + 1];
        for (var i = from; i < to; i++)
        {
            marks[i - from] = main.Position;
            var item = part.Diagnostics.StoredAt(i);
            if (!ReferenceEquals(item, drop.Blank) && !ReferenceEquals(item, drop.Leading))
            {
                main.AddExisting(item);
            }
        }

        marks[to - from] = main.Position;
        return marks;
    }

    private static int? Min(int? a, int? b) => a is { } x && b is { } y ? Math.Min(x, y) : a ?? b;

    // What every worker reads and none writes.
    private sealed record Shared(
        ArraySegment<byte> Buffer,
        GedcomEncodingResult Encoding,
        GedcomReadOptions Options,
        GedcomValueChecks Checks,
        HashSet<string>? SpacedXrefs,
        Action<GedcomStructure>? Kept,
        DiagnosticBag Diagnostics)
    {
        // A bag like the read's: its cap, its left-out codes and the codes it always keeps.
        public DiagnosticBag CreateBag() => new(Diagnostics.Max, Diagnostics.LeftOut) { AlwaysKeep = Diagnostics.AlwaysKeep };

        public GedcomStructureReader CreateReader(GedcomLineReader lines, Stream stream, DiagnosticBag diagnostics, RawNodePool nodePool) =>
            new(lines, new GedcomStringPool(GedcomDocumentReader.XrefPoolCapacity(stream, GedcomDocumentReader.BytesPerPooledXrefInChunk)), diagnostics, null)
            {
                IsAnsel = Encoding.IsAnsel,
                SpacedXrefs = SpacedXrefs,
                PointersByForm = Options.PointersByForm,
                NodePool = nodePool,

                // A parallel read is always a typed one; each worker has its own pool.
                ValuePool = GedcomStructureReader.CreateValuePool(),
            };
    }

    // What one part of the read (the header phase or a chunk) gives the join.
    private sealed record Part(
        GedcomDocument Document,
        DiagnosticBag Diagnostics,
        MapContext Context,
        GedcomStructureReader Reader,
        int LineUndecodable,
        int? LineFirstUndecodable,
        bool TrailerSeen,
        int RecordCount)
    {
        /// <summary>Gets how many of the part's diagnostics its first line raised.</summary>
        public int FirstLineEnd { get; init; }

        /// <summary>Gets how many of the part's diagnostics were stored before its last record was processed.</summary>
        public int TailStart { get; init; }

        /// <summary>Gets how many value checks the part had queued before its last record was processed.</summary>
        public int TailPending { get; init; }

        // ANSEL is decoded after the line reader, which counts nothing for it.
        public int Undecodable(GedcomEncodingResult encoding) => encoding.IsAnsel ? Reader.UndefinedAnselCount : LineUndecodable;

        public int? UndecodableLine(GedcomEncodingResult encoding) => encoding.IsAnsel ? Reader.FirstUndefinedAnselLine : LineFirstUndecodable;
    }

    // The notes the structure reader raises once per read (BlankLinesIgnored, LeadingWhitespace), and whether a part
    // before the one being joined raised each.
    private sealed class OncePerRead(GedcomStructureReader header)
    {
        private bool _blankSeen = header.BlankLinesDiagnostic is not null;
        private bool _leadingSeen = header.LeadingWhitespaceDiagnostic is not null;

        // A chunk's own note when an earlier part raised it already: returns it to drop when the chunk stored it, and takes
        // it off the suppressed count when the chunk suppressed it (a left-out code was never counted).
        public GedcomDiagnostic? Repeat(GedcomDiagnostic? raised, GedcomDiagnosticCode code, DiagnosticBag bag, ref int suppressed)
        {
            if (raised is null)
            {
                return null;
            }

            var blank = code == GedcomDiagnosticCode.BlankLinesIgnored;
            var repeat = blank ? _blankSeen : _leadingSeen;
            if (blank)
            {
                _blankSeen = true;
            }
            else
            {
                _leadingSeen = true;
            }

            if (!repeat)
            {
                return null;
            }

            if (raised.Code == code)
            {
                return raised;
            }

            if (Array.IndexOf(bag.LeftOut, code) < 0)
            {
                suppressed--;
            }

            return null;
        }
    }
}
