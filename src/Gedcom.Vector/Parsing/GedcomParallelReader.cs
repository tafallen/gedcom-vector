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
        out ChunkedList<PendingValueCheck>? pending)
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

        var bytes = source.Buffer!;

        // The header phase must stop where the first chunk starts, so the line that ends the header is found first.
        if (!TryFindHeaderEnd(bytes, encoding, options, spacedXrefs, out var headerTag, out var nextLine, out var recordsBefore)
            || headerTag is "SUBN" or "TRLR")
        {
            // A first record that may appear once, or a trailer, is counted by the header phase, which the splitter does not see.
            return false;
        }

        var start = LineStart(bytes, encoding.PreambleLength, nextLine);
        var split = GedcomRecordSplitter.Split(bytes, start, nextLine, recordsBefore, (int)Math.Min((long)workers * ChunksPerWorker, int.MaxValue));
        if (split.Unsplittable || split.Chunks.Count == 0)
        {
            return false;
        }

        var saved = diagnostics.Save();
        var shared = new Shared(bytes, encoding, options, checks, spacedXrefs, kept, diagnostics);

        // The header phase: the records up to and including the header, on this thread, into the result.
        var document = new GedcomDocument();
        var nodePool = new RawNodePool { Kept = kept };
        var context = new MapContext(GedcomSpecVersion.Gedcom551, diagnostics, null) { NodePool = nodePool, ValueChecks = checks };
        var mapper = new GedcomModelMapper(document, context);
        GedcomDocumentReader.RecordLoop loop;
        Part header;
        using (var headerStream = new MemoryStream(bytes, 0, start, writable: false))
        using (var lines = new GedcomLineReader(headerStream, encoding, GedcomLineReader.DefaultBufferSize, options.MaxLineLength))
        {
            var reader = shared.CreateReader(lines, headerStream, diagnostics, nodePool);
            loop = new GedcomDocumentReader.RecordLoop(options, encoding, diagnostics, document, context, mapper, nodePool, reader);
            var index = 0;
            for (; reader.ReadRecord() is { } record; index++)
            {
                loop.Process(record, index);
            }

            if (index != recordsBefore || !loop.HeaderChecked)
            {
                diagnostics.Restore(saved);
                return false;
            }

            header = new Part(document, diagnostics, context, reader, lines.UndecodableCount, lines.FirstUndecodableLine, loop.TrailerSeen, index);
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
        // start; the file is then read single-threaded.
        for (var i = 0; i < chunks.Count; i++)
        {
            errors[i]?.Throw();
            if (parts[i]!.RecordCount != chunks[i].RecordCount)
            {
                diagnostics.Restore(saved);
                return false;
            }
        }

        // The join, in file order.
        var once = new OncePerRead(header.Reader);
        var spaced = header.Reader.FoundSpacedXrefs is { } headerSpaced ? new HashSet<string>(headerSpaced, StringComparer.Ordinal) : null;
        var undecodable = header.Undecodable(encoding);
        var undecodableLine = header.UndecodableLine(encoding);
        var trailerSeen = header.TrailerSeen;
        foreach (var part in parts)
        {
            AppendDocument(document, part!.Document);
            MergeDiagnostics(diagnostics, part, once, context.PendingValueChecks);
            context.Append(part.Context);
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

    // Buffers the stream from its start when it is large enough, unless a first read already did. The stream must give
    // exactly its length; one that gives less or more is read single-threaded, from its start, as it always was.
    private static bool TryBuffer(GedcomDocumentReader.ReadSource source, int thresholdBytes)
    {
        if (source.Buffer is { } buffered)
        {
            return buffered.Length - source.Encoding.PreambleLength >= thresholdBytes;
        }

        var stream = source.Stream;
        var length = stream.Length - stream.Position;
        if (length - source.Encoding.PreambleLength < thresholdBytes || length > Array.MaxLength)
        {
            return false;
        }

        var start = stream.Position;
        var bytes = new byte[length];
        var read = stream.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
        Span<byte> probe = stackalloc byte[1];
        if (read != bytes.Length || stream.Read(probe) != 0)
        {
            stream.Position = start;
            return false;
        }

        source.Buffer = bytes;
        return true;
    }

    // Finds the header slot (the first record with a tag) as the structure reader does, with its own diagnostics, which
    // are dropped: its tag, the line that starts the record after it, and the number of records up to and including it.
    // False when there is no header slot or no record after it.
    private static bool TryFindHeaderEnd(
        byte[] bytes,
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
        using var stream = new MemoryStream(bytes, writable: false);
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
    private static int LineStart(byte[] bytes, int start, int line)
    {
        var position = start;
        for (var current = 1; current < line; current++)
        {
            var index = bytes.AsSpan(position).IndexOfAny((byte)'\r', (byte)'\n');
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
        var main = shared.Diagnostics;
        var diagnostics = new DiagnosticBag(main.Max, main.LeftOut) { AlwaysKeep = main.AlwaysKeep };
        var document = new GedcomDocument();
        var nodePool = new RawNodePool { Kept = shared.Kept };
        var context = new MapContext(version, diagnostics, null) { NodePool = nodePool, ValueChecks = shared.Checks };
        var mapper = new GedcomModelMapper(document, context);
        using var stream = new MemoryStream(shared.Bytes, chunk.Offset, chunk.Length, writable: false);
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

        var count = 0;
        for (; reader.ReadRecord() is { } record; count++)
        {
            loop.Process(record, chunk.FirstRecordIndex + count);
        }

        return new Part(document, diagnostics, context, reader, lines.UndecodableCount, lines.FirstUndecodableLine, loop.TrailerSeen, count);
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

    // Adds a chunk's diagnostics after those already in the result, applying the cap again, and its queued value checks
    // at the positions they map to (mark[p] is where the checks queued before the chunk's p-th diagnostic go). A note the
    // structure reader raises once per read, which an earlier part already raised, is dropped, stored or suppressed.
    private static void MergeDiagnostics(DiagnosticBag main, Part part, OncePerRead once, ChunkedList<PendingValueCheck> mainPending)
    {
        var bag = part.Diagnostics;
        var count = bag.Position;
        var suppressed = bag.SuppressedCount;
        var dropBlank = once.Repeat(part.Reader.BlankLinesDiagnostic, GedcomDiagnosticCode.BlankLinesIgnored, bag, ref suppressed);
        var dropLeading = once.Repeat(part.Reader.LeadingWhitespaceDiagnostic, GedcomDiagnosticCode.LeadingWhitespace, bag, ref suppressed);

        var mark = new int[count + 1];
        for (var i = 0; i < count; i++)
        {
            mark[i] = main.Position;
            var item = bag.StoredAt(i);
            if (!ReferenceEquals(item, dropBlank) && !ReferenceEquals(item, dropLeading))
            {
                main.AddExisting(item);
            }
        }

        mark[count] = main.Position;
        main.AddSuppressed(suppressed);

        var pending = part.Context.PendingValueChecks;
        for (var i = 0; i < pending.Count; i++)
        {
            ref readonly var check = ref pending.ItemAt(i);
            mainPending.Add(check with { Position = mark[check.Position] });
        }
    }

    private static int? Min(int? a, int? b) => a is { } x && b is { } y ? Math.Min(x, y) : a ?? b;

    // What every worker reads and none writes.
    private sealed record Shared(
        byte[] Bytes,
        GedcomEncodingResult Encoding,
        GedcomReadOptions Options,
        GedcomValueChecks Checks,
        HashSet<string>? SpacedXrefs,
        Action<GedcomStructure>? Kept,
        DiagnosticBag Diagnostics)
    {
        public GedcomStructureReader CreateReader(GedcomLineReader lines, Stream stream, DiagnosticBag diagnostics, RawNodePool nodePool) =>
            new(lines, new GedcomStringPool(GedcomDocumentReader.XrefPoolCapacity(stream)), diagnostics, null)
            {
                IsAnsel = Encoding.IsAnsel,
                SpacedXrefs = SpacedXrefs,
                PointersByForm = Options.PointersByForm,
                NodePool = nodePool,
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
