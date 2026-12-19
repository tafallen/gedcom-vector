using System.Buffers;
using System.Text;

namespace Gedcom.Vector.Parsing;

/// <summary>
/// A run of whole level-0 records of a file: <see cref="Length"/> bytes from <see cref="Offset"/>, whose first line is
/// line <see cref="FirstLine"/> (1-based) and whose first record is record <see cref="FirstRecordIndex"/> among the
/// level-0 records of the file.
/// </summary>
internal readonly record struct RecordChunk(int Offset, int Length, int FirstLine, int FirstRecordIndex, int RecordCount);

/// <summary>The chunks <see cref="GedcomRecordSplitter.Split"/> found, and whether the file must be read single-threaded.</summary>
internal sealed class SplitResult
{
    public List<RecordChunk> Chunks { get; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether a record that may appear once (<c>HEAD</c>, <c>SUBN</c>, <c>TRLR</c>) appears
    /// again, or a record follows <c>TRLR</c>. The reader's handling of these depends on the whole file, so the caller
    /// reads it single-threaded.
    /// </summary>
    public bool Unsplittable { get; set; }
}

/// <summary>
/// Splits the bytes of a GEDCOM file into chunks of whole level-0 records, for reading in parallel. It looks at bytes
/// only: a record starts at a line whose first byte is <c>0</c> followed by a space. A record the reader would take
/// from a line with leading whitespace or another delimiter is not a split point, which only makes a chunk larger.
/// </summary>
internal static class GedcomRecordSplitter
{
    /// <summary>
    /// The size in bytes from which a file is read in parallel (3 MB). Set from the 2.1 Plan 3 sweep, two runs per size on 16 cores:
    /// below 2.1 MB reading in parallel was slower than reading on one thread (15% slower at 2.1 MB, more below), at 2.9 MB it was
    /// 3.3% faster and at 4.3 MB 1.8% faster. The figures are in docs/benchmarks/2026-12-16-stage-baseline.md.
    /// </summary>
    internal const int DefaultThresholdBytes = 3_000_000;

    private static ReadOnlySpan<byte> LineBreaks => "\r\n"u8;

    /// <summary>
    /// Splits <c>bytes[start..]</c>, which must begin at a line start whose line number is <paramref name="firstLine"/>, into
    /// about <paramref name="chunkCount"/> chunks of similar size. Lines end at CR, LF or CRLF, as in
    /// <see cref="GedcomLineReader"/>. Bytes before the first level-0 record are not part of a chunk. A <c>HEAD</c> after a
    /// <paramref name="start"/> above zero counts as a second header.
    /// </summary>
    /// <param name="bytes">The file's bytes.</param>
    /// <param name="start">The offset to start at.</param>
    /// <param name="firstLine">The 1-based number of the line at <paramref name="start"/>.</param>
    /// <param name="firstRecordIndex">The index among the level-0 records of the first record found.</param>
    /// <param name="chunkCount">The number of chunks wanted, at least 1.</param>
    /// <returns>The chunks and whether the file is unsplittable.</returns>
    internal static SplitResult Split(ReadOnlySpan<byte> bytes, int start, int firstLine, int firstRecordIndex, int chunkCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(chunkCount, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(start, bytes.Length);

        var result = new SplitResult();
        long target = Math.Max(1, (bytes.Length - start) / (long)chunkCount);

        int position = start;
        int line = firstLine;
        int recordIndex = firstRecordIndex;
        int headers = 0;
        int submissions = 0;
        int trailers = 0;

        int chunkOffset = -1;
        int chunkLine = 0;
        int chunkFirstRecord = 0;
        int chunkRecords = 0;

        while (position < bytes.Length)
        {
            int index = bytes[position..].IndexOfAny(LineBreaks);
            var lineBytes = index < 0 ? bytes[position..] : bytes.Slice(position, index);

            var kind = Classify(lineBytes, out bool canonical);
            if (kind != LineKind.NotLevelZero)
            {
                if (!canonical || kind == LineKind.Unreadable)
                {
                    // A form the reader accepts as a level-0 line but this scan cannot count the way it does.
                    result.Unsplittable = true;
                }
                else
                {
                    if (trailers > 0)
                    {
                        result.Unsplittable = true;
                    }

                    switch (kind)
                    {
                        case LineKind.Head: headers++; break;
                        case LineKind.Submission: submissions++; break;
                        case LineKind.Trailer: trailers++; break;
                    }

                    if (chunkOffset >= 0 && result.Chunks.Count < chunkCount - 1 && position - chunkOffset >= target)
                    {
                        result.Chunks.Add(new RecordChunk(chunkOffset, position - chunkOffset, chunkLine, chunkFirstRecord, chunkRecords));
                        chunkOffset = -1;
                    }

                    if (chunkOffset < 0)
                    {
                        chunkOffset = position;
                        chunkLine = line;
                        chunkFirstRecord = recordIndex;
                        chunkRecords = 0;
                    }

                    chunkRecords++;
                    recordIndex++;
                }
            }

            // To the start of the next line.
            if (index < 0)
            {
                position = bytes.Length;
                break;
            }

            position += index;
            position += bytes[position] == (byte)'\r' && position + 1 < bytes.Length && bytes[position + 1] == (byte)'\n' ? 2 : 1;
            line++;
        }

        if (chunkOffset >= 0)
        {
            result.Chunks.Add(new RecordChunk(chunkOffset, bytes.Length - chunkOffset, chunkLine, chunkFirstRecord, chunkRecords));
        }

        if (headers > (start == 0 ? 1 : 0) || submissions > 1 || trailers > 1)
        {
            result.Unsplittable = true;
        }

        return result;
    }

    private enum LineKind
    {
        NotLevelZero,
        Other,
        Head,
        Submission,
        Trailer,
        Unreadable,
    }

    // What the reader makes of the line, by the reader's own tokenizer: a level-0 line is looked at only when its first
    // character that is not a space or tab is a 0, which is short work for the other lines. canonical is true for
    // exactly "0 " at the start of the line, followed by a tag.
    private static LineKind Classify(ReadOnlySpan<byte> lineBytes, out bool canonical)
    {
        canonical = false;
        int first = 0;
        while (first < lineBytes.Length && lineBytes[first] is (byte)' ' or (byte)'\t')
        {
            first++;
        }

        if (first == lineBytes.Length || lineBytes[first] != (byte)'0')
        {
            return LineKind.NotLevelZero;
        }

        char[]? rented = null;
        Span<char> chars = lineBytes.Length <= 256 ? stackalloc char[256] : (rented = ArrayPool<char>.Shared.Rent(lineBytes.Length));
        try
        {
            int length = Encoding.Latin1.GetChars(lineBytes, chars);
            var tokens = GedcomLineTokenizer.Tokenize(chars[..length]);
            if (tokens.Kind == GedcomLineKind.NoLevel || tokens.Kind == GedcomLineKind.Blank || tokens.Level != 0)
            {
                return LineKind.NotLevelZero;
            }

            canonical = first == 0 && lineBytes.Length > 1 && lineBytes[1] == (byte)' ';
            if (tokens.Kind != GedcomLineKind.Structure || tokens.TagInvalid)
            {
                return LineKind.Unreadable;
            }

            var tag = tokens.Tag;
            if (tag.SequenceEqual("HEAD"))
            {
                return LineKind.Head;
            }

            if (tag.SequenceEqual("SUBN"))
            {
                return LineKind.Submission;
            }

            return tag.SequenceEqual("TRLR") ? LineKind.Trailer : LineKind.Other;
        }
        finally
        {
            if (rented is not null)
            {
                ArrayPool<char>.Shared.Return(rented);
            }
        }
    }
}
